using System.Globalization;
using System.Security.Principal;
using TeinteLab.Color;
using TeinteLab.Icc;
using TeinteLab.Windows.Displays;
using TeinteLab.Windows.Profiles;
using TeinteLab.Windows.Safety;

namespace TeinteLab.Probe;

internal static class Program
{
    private static int Main(string[] args)
    {
        var command = args.Length == 0 ? "list" : args[0].ToLowerInvariant();
        var rest = args.Skip(1).Where(argument => !argument.StartsWith("--", StringComparison.Ordinal)).ToArray();
        var apply = args.Contains("--apply", StringComparer.OrdinalIgnoreCase);

        try
        {
            return command switch
            {
                "list" => ListDisplays(),
                "capabilities" => ListCapabilities(),
                "generate" => GenerateProfiles(rest),
                "check" => CheckProfile(rest),
                "install" => InstallProfile(rest, apply),
                "associate" => AssociateProfile(rest, apply),
                "disassociate" => DisassociateProfile(rest, apply),
                "restore" => RestorePending(),
                "help" or "-h" or "--help" => PrintHelp(),
                _ => UnknownCommand(command),
            };
        }
        catch (Exception exception) when (exception is InvalidOperationException
            or System.ComponentModel.Win32Exception
            or IOException
            or UnauthorizedAccessException
            or ArgumentException)
        {
            Console.Error.WriteLine($"Erreur : {exception.Message}");
            return 1;
        }
    }

    private static int ListDisplays()
    {
        var displays = new DisplayService().EnumerateDisplays();
        var profiles = new ColorProfileService();

        Console.WriteLine("TeinteLab — sonde Phase 0");
        Console.WriteLine($"Windows {Environment.OSVersion.Version}, élévation : {(IsElevated() ? "oui" : "non")}");
        Console.WriteLine($"{displays.Count} écran(s) actif(s){Environment.NewLine}");

        for (var i = 0; i < displays.Count; i++)
        {
            PrintDisplay(i, displays[i], profiles);
        }

        return 0;
    }

    private static int ListCapabilities()
    {
        var displays = new DisplayService().EnumerateDisplays();
        var profiles = new ColorProfileService();

        foreach (var display in displays)
        {
            var capability = profiles.GetMhc2Capability(display.Id, profiles.GetUserScope(display.Id));
            Console.WriteLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{display.FriendlyName}: MHC2={(capability.IsSupported ? "oui" : "non")}, LUT max={capability.MaxRegammaLutEntryCount}, matrice={capability.CscXyzMatrixRows}x{capability.CscXyzMatrixColumns}"));
        }

        return 0;
    }

    private static int GenerateProfiles(string[] arguments)
    {
        var directory = arguments.Length > 0
            ? Path.GetFullPath(arguments[0])
            : Path.Combine(Environment.CurrentDirectory, "profiles");

        Directory.CreateDirectory(directory);

        const double maxNits = 250.0;
        const double minNits = 0.2;

        var neutralPath = Path.Combine(directory, "TeinteLab-Neutral.icc");
        File.WriteAllBytes(
            neutralPath,
            IccProfileBuilder.Build(new DisplayProfileSpec
            {
                Description = "TeinteLab Neutre",
                MaxLuminanceNits = maxNits,
                MinLuminanceNits = minNits,
                CreationTime = DateTimeOffset.Now,
            }));

        var settings = AdjustmentSettings.Neutral with
        {
            TemperatureKelvin = 5500.0,
            Brightness = 0.08,
            Contrast = 0.12,
            Saturation = 1.10,
        };

        var adjustedPath = Path.Combine(directory, "TeinteLab-5500K.icc");
        File.WriteAllBytes(
            adjustedPath,
            IccProfileBuilder.Build(new DisplayProfileSpec
            {
                Description = "TeinteLab 5500 K",
                MaxLuminanceNits = maxNits,
                MinLuminanceNits = minNits,
                Mhc2 = Mhc2Tag.FromAdjustments(settings, maxNits, minNits),
                CreationTime = DateTimeOffset.Now,
            }));

        Console.WriteLine($"Profils écrits dans {directory}{Environment.NewLine}");
        PrintValidation(neutralPath);
        PrintValidation(adjustedPath);

        return 0;
    }

    private static int CheckProfile(string[] arguments)
    {
        if (arguments.Length != 1)
        {
            Console.Error.WriteLine("Usage : check <fichier.icc>");
            return 2;
        }

        PrintValidation(Path.GetFullPath(arguments[0]));
        return 0;
    }

    private static int InstallProfile(string[] arguments, bool apply)
    {
        if (arguments.Length != 1)
        {
            Console.Error.WriteLine("Usage : install <fichier.icc> --apply");
            return 2;
        }

        var path = Path.GetFullPath(arguments[0]);
        var validation = ColorProfileValidator.ValidateFile(path);
        PrintValidation(path);

        if (!validation.ManagedValid || !validation.WindowsValid)
        {
            Console.Error.WriteLine("Profil invalide : installation annulée.");
            return 1;
        }

        if (!apply)
        {
            Console.WriteLine("Simulation : ajoutez --apply pour installer (administrateur requis).");
            return 0;
        }

        new ColorProfileService().InstallProfile(path);
        Console.WriteLine($"Profil installé : {Path.GetFileName(path)}");
        return 0;
    }

    private static int AssociateProfile(string[] arguments, bool apply)
    {
        if (arguments.Length != 2 || !int.TryParse(arguments[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
        {
            Console.Error.WriteLine("Usage : associate <index> <nom du profil> --apply");
            return 2;
        }

        var display = GetDisplay(index);
        var profileName = arguments[1];
        var profiles = new ColorProfileService();
        var scope = profiles.GetUserScope(display.Id);
        var previous = profiles.GetDefaultProfile(display.Id, scope);

        Console.WriteLine($"Écran    : {display}");
        Console.WriteLine($"Portée   : {scope}");
        Console.WriteLine($"Avant    : {previous ?? "(aucun)"}");
        Console.WriteLine($"Après    : {profileName}");

        if (!apply)
        {
            Console.WriteLine("Simulation : ajoutez --apply pour appliquer la modification.");
            return 0;
        }

        var safety = new SafetyService(new SafetyJournal(), profiles);
        safety.ApplyProfile(display, profileName, scope);
        Console.WriteLine("Profil associé et vérifié. Utilisez « restore » pour revenir en arrière.");
        return 0;
    }

    private static int DisassociateProfile(string[] arguments, bool apply)
    {
        if (arguments.Length != 2 || !int.TryParse(arguments[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
        {
            Console.Error.WriteLine("Usage : disassociate <index> <nom du profil> --apply");
            return 2;
        }

        var display = GetDisplay(index);
        var profileName = arguments[1];
        var profiles = new ColorProfileService();
        var scope = profiles.GetUserScope(display.Id);

        Console.WriteLine($"Écran : {display}");
        Console.WriteLine($"Profil : {profileName} ({scope})");

        if (!apply)
        {
            Console.WriteLine("Simulation : ajoutez --apply pour retirer l'association.");
            return 0;
        }

        var safety = new SafetyService(new SafetyJournal(), profiles);
        safety.RemoveProfile(display, profileName, scope);
        Console.WriteLine("Association retirée.");
        return 0;
    }

    private static int RestorePending()
    {
        var journal = new SafetyJournal();
        var pending = journal.CountPending();
        Console.WriteLine($"Entrées en attente : {pending}");

        var report = new SafetyService(journal, new ColorProfileService()).RestorePending();

        Console.WriteLine($"Restaurées : {report.RestoredCount}, échecs : {report.FailedCount}");
        foreach (var error in report.Errors)
        {
            Console.Error.WriteLine("  " + error);
        }

        return report.FailedCount == 0 ? 0 : 1;
    }

    private static int PrintHelp()
    {
        Console.WriteLine(
            """
            TeinteLab.Probe — sonde Phase 0

              list                              liste les écrans et leurs profils (défaut)
              capabilities                      capacités MHC2 de chaque écran
              generate [dossier]                écrit des profils neutre et 5500 K
              check <fichier.icc>               valide un profil (lecteur + Windows)
              install <fichier.icc> --apply     installe un profil (administrateur)
              associate <index> <profil> --apply
              disassociate <index> <profil> --apply
              restore                           rejoue le journal de sécurité

            Les commandes qui modifient le système sont en simulation sans --apply.
            """);

        return 0;
    }

    private static int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"Commande inconnue : {command}");
        PrintHelp();
        return 2;
    }

    private static DisplayInfo GetDisplay(int index)
    {
        var displays = new DisplayService().EnumerateDisplays();
        if (index < 0 || index >= displays.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                string.Create(CultureInfo.InvariantCulture, $"Index {index} hors plage (0..{displays.Count - 1})."));
        }

        return displays[index];
    }

    private static void PrintDisplay(int index, DisplayInfo display, ColorProfileService profiles)
    {
        var scope = profiles.GetUserScope(display.Id);
        var standard = profiles.GetDefaultProfile(display.Id, scope, ProfileSubtype.StandardDisplayColorMode);
        var extended = profiles.GetDefaultProfile(display.Id, scope, ProfileSubtype.ExtendedDisplayColorMode);
        var associated = profiles.GetAssociatedProfiles(display.Id, scope);
        var capability = profiles.GetMhc2Capability(display.Id, scope);

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"[{index}] {display.FriendlyName}"));
        Console.WriteLine($"    GDI         : {display.GdiDeviceName}");
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"    LUID        : {display.Id}"));
        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"    Avancé      : {(display.AdvancedColorSupported ? "oui" : "non")} ({(display.AdvancedColorEnabled ? "activé" : "désactivé")}, {display.BitsPerColorChannel} bits/canal)"));
        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"    Blanc SDR   : {display.SdrWhiteLevelNits:0.0} nits"));
        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"    MHC2        : {(capability.IsSupported ? "oui" : "non")} (LUT max {capability.MaxRegammaLutEntryCount}, matrice {capability.CscXyzMatrixRows}x{capability.CscXyzMatrixColumns})"));
        Console.WriteLine($"    Portée      : {scope}");
        Console.WriteLine($"    Défaut SDR  : {standard ?? "(aucun)"}");
        if (display.AdvancedColorEnabled)
        {
            Console.WriteLine($"    Défaut HDR  : {extended ?? "(aucun)"}");
        }

        Console.WriteLine($"    Associés    : {(associated.Count == 0 ? "(aucun)" : string.Join(", ", associated))}");
        Console.WriteLine();
    }

    private static void PrintValidation(string path)
    {
        var result = ColorProfileValidator.ValidateFile(path);

        Console.WriteLine(Path.GetFileName(path));
        Console.WriteLine($"    Lecteur TeinteLab : {(result.ManagedValid ? "valide" : "invalide")}");
        foreach (var error in result.ManagedErrors)
        {
            Console.WriteLine("        - " + error);
        }

        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"    Windows           : {(result.WindowsValid ? "valide" : $"invalide (code {result.WindowsError})")}"));
        Console.WriteLine();
    }

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
