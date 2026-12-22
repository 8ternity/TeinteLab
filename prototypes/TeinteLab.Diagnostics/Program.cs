using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TeinteLab.Color;
using TeinteLab.Icc;

namespace TeinteLab.Diagnostics;

/// <summary>
/// Temporary diagnostic harness. It measures whether Windows actually applies
/// a colour transform to a physical monitor: first through legacy gamma ramps
/// (SetDeviceGammaRamp), then through the advanced-colour (ACM/MHC2) pipeline.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintHelp();
            return 2;
        }

        try
        {
            return args[0].ToLowerInvariant() switch
            {
                "state" => PrintState(),
                "sizes" => PrintSizes(),
                "names" => DumpNames(),
                "gamma" => GammaTest(args),
                "appramp" => AppRampTest(args),
                "readramp" => ReadRamp(args),
                "acm" => SetAdvancedColor(args),
                "mkprofile" => MakeProfile(args),
                "watch" => Watch(args),
                "sample" => SampleWindow(args),
                _ => Unknown(args[0]),
            };
        }
        catch (Win32Exception ex)
        {
            Console.Error.WriteLine($"Win32 : {ex.Message} (code {ex.NativeErrorCode})");
            return 1;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
        {
            Console.Error.WriteLine($"Erreur : {ex.Message}");
            return 1;
        }
    }

    private static unsafe int DumpNames()
    {
        var path = QueryPaths()[0];
        var name = new DisplayConfigSourceDeviceName
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = GetSourceNameType,
                Size = (uint)sizeof(DisplayConfigSourceDeviceName),
                AdapterId = path.SourceInfo.AdapterId,
                Id = path.SourceInfo.Id,
            },
        };

        var hr = DisplayConfigGetDeviceInfo(ref name);
        Console.WriteLine($"hr={hr} size={name.Header.Size} adapter={name.Header.AdapterId.LowPart} id={name.Header.Id}");
        var chars = new char[20];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = name.ViewGdiDeviceName[i];
        }

        Console.WriteLine("chars=" + string.Join(",", chars.Select(c => ((int)c).ToString(CultureInfo.InvariantCulture))));
        Console.WriteLine("bytes=" + BitConverter.ToString(System.Text.Encoding.Unicode.GetBytes(new string(chars))));
        return 0;
    }

    private static unsafe int PrintSizes()
    {
        Console.WriteLine($"SourceDeviceName: marshal={Marshal.SizeOf<DisplayConfigSourceDeviceName>()} sizeof={sizeof(DisplayConfigSourceDeviceName)}");
        Console.WriteLine($"TargetDeviceName: marshal={Marshal.SizeOf<DisplayConfigTargetDeviceName>()} sizeof={sizeof(DisplayConfigTargetDeviceName)}");
        Console.WriteLine($"AdvancedColorInfo: marshal={Marshal.SizeOf<DisplayConfigAdvancedColorInfo>()} sizeof={sizeof(DisplayConfigAdvancedColorInfo)}");
        Console.WriteLine($"SetAdvancedColorState: marshal={Marshal.SizeOf<DisplayConfigSetAdvancedColorState>()} sizeof={sizeof(DisplayConfigSetAdvancedColorState)}");
        return 0;
    }

    private static int PrintState()
    {
        var paths = QueryPaths();
        foreach (var path in paths)
        {
            var gdi = GetGdiName(path.SourceInfo.AdapterId, path.SourceInfo.Id);
            var target = GetTargetName(path.TargetInfo.AdapterId, path.TargetInfo.Id);
            var advanced = GetAdvancedColor(path.TargetInfo.AdapterId, path.TargetInfo.Id);

            var supported = (advanced.Value & 0x1) != 0;
            var enabled = (advanced.Value & 0x2) != 0;
            var wideEnforced = (advanced.Value & 0x4) != 0;
            var forceDisabled = (advanced.Value & 0x8) != 0;

            Console.WriteLine(
                $"{gdi,-16} {target,-24} avancé={(supported ? "oui" : "non")} activé={(enabled ? "oui" : "non")} " +
                $"wide={wideEnforced} forcéOff={forceDisabled} bits={advanced.BitsPerColorChannel} encodage={advanced.ColorEncoding}");
        }

        return 0;
    }

    private static int GammaTest(string[] args)
    {
        var gdi = args.Length > 1 ? args[1] : "\\\\.\\DISPLAY1";
        var factor = args.Length > 2 ? double.Parse(args[2], CultureInfo.InvariantCulture) : 0.65;

        using var form = CreateTestWindow(gdi);
        form.Show();
        Pump(400);

        var (px, py) = WindowCenter(form);
        var before = Sample(px, py);
        Console.WriteLine($"pixel avant   = {before}");

        var hdc = CreateDC("DISPLAY", gdi, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateDC");
        }

        try
        {
            var current = new ushort[768];
            var gotRamp = GetDeviceGammaRamp(hdc, current);
            Console.WriteLine($"GetDeviceGammaRamp = {gotRamp} (err {Marshal.GetLastWin32Error()})");
            if (gotRamp)
            {
                Console.WriteLine($"  ramp[0]={current[0]} ramp[128]={current[128]} ramp[255]={current[255]} ramp[767]={current[767]}");
            }

            var dark = BuildRamp(factor);
            var setOk = SetDeviceGammaRamp(hdc, dark);
            Console.WriteLine($"SetDeviceGammaRamp(facteur {factor}) = {setOk} (err {Marshal.GetLastWin32Error()})");

            Pump(1200);
            var after = Sample(px, py);
            Console.WriteLine($"pixel après   = {after}");
            Console.WriteLine(after != before ? "==> LA RAMPE EST APPLIQUÉE (visible)" : "==> aucun changement visible");

            if (gotRamp)
            {
                Console.WriteLine($"restauration = {SetDeviceGammaRamp(hdc, current)}");
            }
        }
        finally
        {
            DeleteDC(hdc);
        }

        form.Close();
        return 0;
    }

    private static int ReadRamp(string[] args)
    {
        var gdi = args.Length > 1 ? args[1] : "\\\\.\\DISPLAY1";
        var hdc = CreateDC("DISPLAY", gdi, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateDC");
        }

        try
        {
            var ramp = new ushort[768];
            var ok = GetDeviceGammaRamp(hdc, ramp);
            Console.WriteLine($"{gdi} rampe={ok} R[0]={ramp[0]} R[64]={ramp[64]} R[128]={ramp[128]} R[255]={ramp[255]} V[128]={ramp[256 + 128]} B[128]={ramp[512 + 128]}");
        }
        finally
        {
            DeleteDC(hdc);
        }

        return 0;
    }

    private static int AppRampTest(string[] args)
    {
        var gdi = args.Length > 1 ? args[1] : "\\\\.\\DISPLAY1";
        var brightness = args.Length > 2 ? double.Parse(args[2], CultureInfo.InvariantCulture) : 0.5;

        var settings = AdjustmentSettings.Neutral with { Brightness = brightness };
        var ramp = GammaRampBuilder.Build(settings);
        const int entries = GammaRampBuilder.EntriesPerChannel;

        for (var channel = 0; channel < 3; channel++)
        {
            var monotonic = true;
            var maxDrop = 0;
            for (var i = 1; i < entries; i++)
            {
                var drop = ramp[(channel * entries) + i - 1] - ramp[(channel * entries) + i];
                if (drop > maxDrop)
                {
                    maxDrop = drop;
                }

                if (drop > 0)
                {
                    monotonic = false;
                }
            }

            Console.WriteLine(
                $"canal {channel}: monotone={monotonic} sautMax={maxDrop} debut={ramp[channel * entries]} milieu={ramp[(channel * entries) + (entries / 2)]} fin={ramp[(channel * entries) + entries - 1]}");
        }

        var hdc = CreateDC("DISPLAY", gdi, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateDC");
        }

        try
        {
            var preReadRamp = new ushort[768];
            var preRead = GetDeviceGammaRamp(hdc, preReadRamp);
            Console.WriteLine($"prelecture = {preRead} milieu={preReadRamp[128]}");

            var ok = SetDeviceGammaRamp(hdc, ramp);
            Console.WriteLine($"SetDeviceGammaRamp(app, luminosite {brightness}) = {ok} (err {Marshal.GetLastWin32Error()})");

            var readback = new ushort[768];
            if (GetDeviceGammaRamp(hdc, readback))
            {
                var middleMatches = readback[128] == ramp[128];
                Console.WriteLine(
                    $"relu: milieu={readback[128]} attendu={ramp[128]} identique={middleMatches}");
            }

            SetDeviceGammaRamp(hdc, GammaRampBuilder.BuildIdentity());
        }
        finally
        {
            DeleteDC(hdc);
        }

        return 0;
    }

    private static int SetAdvancedColor(string[] args)
    {        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage : acm <\\\\.\\DISPLAYn> on|off");
            return 2;
        }

        var gdi = args[1];
        var enable = string.Equals(args[2], "on", StringComparison.OrdinalIgnoreCase);

        var paths = QueryPaths();
        if (!int.TryParse(gdi, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
            || index < 0
            || index >= paths.Length)
        {
            Console.Error.WriteLine($"Index d'écran invalide : {gdi}");
            return 1;
        }

        var path = paths[index];

        var state = new DisplayConfigSetAdvancedColorState
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = SetAdvancedColorStateType,
                Size = (uint)Marshal.SizeOf<DisplayConfigSetAdvancedColorState>(),
                AdapterId = path.TargetInfo.AdapterId,
                Id = path.TargetInfo.Id,
            },
            EnableAdvancedColor = enable ? 1u : 0u,
        };

        var result = DisplayConfigSetDeviceInfo(ref state);
        Console.WriteLine($"SetAdvancedColorState({gdi}, {(enable ? "on" : "off")}) = {result}");

        Pump(1500);
        var advanced = GetAdvancedColor(path.TargetInfo.AdapterId, path.TargetInfo.Id);
        Console.WriteLine(
            $"état après : activé={((advanced.Value & 0x2) != 0 ? "oui" : "non")} wide={((advanced.Value & 0x4) != 0)} bits={advanced.BitsPerColorChannel}");
        return result == 0 ? 0 : 1;
    }

    private static int MakeProfile(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage : mkprofile <fichier.icc> <luminosité> [températureK] [saturation]");
            return 2;
        }

        var path = Path.GetFullPath(args[1]);
        var brightness = double.Parse(args[2], CultureInfo.InvariantCulture);
        var temperature = args.Length > 3 ? double.Parse(args[3], CultureInfo.InvariantCulture) : 6500.0;
        var saturation = args.Length > 4 ? double.Parse(args[4], CultureInfo.InvariantCulture) : 1.0;

        var settings = AdjustmentSettings.Neutral with
        {
            Brightness = brightness,
            TemperatureKelvin = temperature,
            Saturation = saturation,
        };

        var bytes = IccProfileBuilder.Build(new DisplayProfileSpec
        {
            Description = "TeinteLab Diagnostic",
            MaxLuminanceNits = 250.0,
            MinLuminanceNits = 0.2,
            Mhc2 = Mhc2Tag.FromAdjustments(settings, 250.0, 0.2),
            CreationTime = DateTimeOffset.Now,
        });

        File.WriteAllBytes(path, bytes);
        Console.WriteLine($"Écrit : {path} ({bytes.Length} octets)");
        return 0;
    }

    private static int SampleWindow(string[] args)
    {
        var gdi = args.Length > 1 ? args[1] : "\\\\.\\DISPLAY1";
        var delay = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 600;

        using var form = CreateTestWindow(gdi);
        form.Show();
        Pump(delay);

        var (px, py) = WindowCenter(form);
        Console.WriteLine(Colour.Sample(px, py));

        form.Close();
        return 0;
    }

    private static int Watch(string[] args)
    {        var gdi = args.Length > 1 ? args[1] : "\\\\.\\DISPLAY1";
        var seconds = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 20;

        using var form = CreateTestWindow(gdi);
        form.Show();
        Pump(400);

        var (px, py) = WindowCenter(form);
        var previous = Colour.Zero;
        for (var i = 0; i < seconds * 2; i++)
        {
            var current = Colour.Sample(px, py);
            if (i == 0 || current != previous)
            {
                Console.WriteLine($"t={i / 2.0:0.0}s pixel = {current}");
                previous = current;
            }

            Pump(500);
        }

        form.Close();
        return 0;
    }

    private static Form CreateTestWindow(string gdiDeviceName)
    {
        var screen = Screen.AllScreens.FirstOrDefault(s => string.Equals(s.DeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Écran introuvable : {gdiDeviceName}");

        var form = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            TopMost = true,
            BackColor = System.Drawing.Color.FromArgb(140, 140, 140),
            Location = new Point(screen.Bounds.X + 120, screen.Bounds.Y + 120),
            Size = new Size(360, 240),
        };

        return form;
    }

    private static (int X, int Y) WindowCenter(Form form) => (form.Left + (form.Width / 2), form.Top + (form.Height / 2));

    private static Colour Sample(int x, int y) => Colour.Sample(x, y);

    private static void Pump(int milliseconds)
    {
        var until = Environment.TickCount64 + milliseconds;
        while (Environment.TickCount64 < until)
        {
            Application.DoEvents();
            Thread.Sleep(20);
        }
    }

    private static ushort[] BuildRamp(double factor)
    {
        var ramp = new ushort[768];
        for (var channel = 0; channel < 3; channel++)
        {
            for (var i = 0; i < 256; i++)
            {
                var value = 65535.0 * (i / 255.0) * factor;
                ramp[(channel * 256) + i] = (ushort)Math.Clamp(Math.Round(value), 0, 65535);
            }
        }

        return ramp;
    }

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"Commande inconnue : {command}");
        PrintHelp();
        return 2;
    }

    private static void PrintHelp()
    {
        Console.WriteLine(
            """
            TeinteLab.Diagnostics

              state                                  état couleur avancée de chaque écran
              gamma <\\.\DISPLAYn> [facteur]          teste SetDeviceGammaRamp et mesure le pixel
              acm <\\.\DISPLAYn> on|off               active/désactive la couleur avancée
              mkprofile <fichier.icc> <lum> [K] [sat] écrit un profil de test
              watch <\\.\DISPLAYn> [secondes]         surveille un pixel d'une fenêtre de test
            """);
    }

    // ---------- CCD interop ----------

    private const uint QdcOnlyActivePaths = 0x00000002;
    private const uint GetSourceNameType = 1;
    private const uint GetTargetNameType = 2;
    private const uint GetAdvancedColorInfoType = 9;
    private const uint SetAdvancedColorStateType = 10;

    private static DisplayConfigPathInfo[] QueryPaths()
    {
        var result = GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out var pathCount, out var modeCount);
        if (result != 0)
        {
            throw new Win32Exception(result, "GetDisplayConfigBufferSizes");
        }

        var paths = new DisplayConfigPathInfo[pathCount];
        var modes = new DisplayConfigModeInfo[modeCount];
        result = QueryDisplayConfig(QdcOnlyActivePaths, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
        if (result != 0)
        {
            throw new Win32Exception(result, "QueryDisplayConfig");
        }

        return paths;
    }

    private static unsafe string GetGdiName(Luid adapterId, uint id)
    {
        var name = new DisplayConfigSourceDeviceName
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = GetSourceNameType,
                Size = (uint)Marshal.SizeOf<DisplayConfigSourceDeviceName>(),
                AdapterId = adapterId,
                Id = id,
            },
        };

        var hr = DisplayConfigGetDeviceInfo(ref name);
        if (hr != 0)
        {
            Console.WriteLine($"  GetSourceName: hr={hr}");
            return string.Empty;
        }

        return ReadFixed(name.ViewGdiDeviceName, 32);
    }

    private static unsafe string GetTargetName(Luid adapterId, uint id)
    {
        var name = new DisplayConfigTargetDeviceName
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = GetTargetNameType,
                Size = (uint)Marshal.SizeOf<DisplayConfigTargetDeviceName>(),
                AdapterId = adapterId,
                Id = id,
            },
        };

        var hr = DisplayConfigGetDeviceInfo(ref name);
        if (hr != 0)
        {
            Console.WriteLine($"  GetTargetName: hr={hr}");
            return string.Empty;
        }

        return ReadFixed(name.MonitorFriendlyDeviceName, 64);
    }

    private static DisplayConfigAdvancedColorInfo GetAdvancedColor(Luid adapterId, uint id)
    {
        var info = new DisplayConfigAdvancedColorInfo
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = GetAdvancedColorInfoType,
                Size = (uint)Marshal.SizeOf<DisplayConfigAdvancedColorInfo>(),
                AdapterId = adapterId,
                Id = id,
            },
        };

        var hr = DisplayConfigGetDeviceInfo(ref info);
        if (hr != 0)
        {
            Console.WriteLine($"  GetAdvancedColorInfo: hr={hr}");
        }

        return info;
    }

    private static unsafe string ReadFixed(char* buffer, int length)
    {
        var value = Marshal.PtrToStringUni((IntPtr)buffer, length) ?? string.Empty;
        var end = value.IndexOf('\0');
        return end < 0 ? value : value[..end];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathSourceInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigRational
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathTargetInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint OutputTechnology;
        public uint Rotation;
        public uint Scaling;
        public DisplayConfigRational RefreshRate;
        public uint ScanLineOrdering;
        public int TargetAvailable;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathInfo
    {
        public DisplayConfigPathSourceInfo SourceInfo;
        public DisplayConfigPathTargetInfo TargetInfo;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct DisplayConfigModeInfo
    {
        public uint InfoType;
        public uint Id;
        public Luid AdapterId;
        public fixed byte ModeInfo[48];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigDeviceInfoHeader
    {
        public uint Type;
        public uint Size;
        public Luid AdapterId;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct DisplayConfigSourceDeviceName
    {
        public DisplayConfigDeviceInfoHeader Header;
        public fixed char ViewGdiDeviceName[32];
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct DisplayConfigTargetDeviceName
    {
        public DisplayConfigDeviceInfoHeader Header;
        public uint Flags;
        public uint OutputTechnology;
        public ushort EdidManufactureId;
        public ushort EdidProductCodeId;
        public uint ConnectorInstance;
        public fixed char MonitorFriendlyDeviceName[64];
        public fixed char MonitorDevicePath[128];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigAdvancedColorInfo
    {
        public DisplayConfigDeviceInfoHeader Header;
        public uint Value;
        public uint ColorEncoding;
        public uint BitsPerColorChannel;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigSetAdvancedColorState
    {
        public DisplayConfigDeviceInfoHeader Header;
        public uint EnableAdvancedColor;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] DisplayConfigPathInfo[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] DisplayConfigModeInfo[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    private static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigSourceDeviceName deviceInfo);

    [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    private static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigTargetDeviceName deviceInfo);

    [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    private static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigAdvancedColorInfo deviceInfo);

    [DllImport("user32.dll", EntryPoint = "DisplayConfigSetDeviceInfo")]
    private static extern int DisplayConfigSetDeviceInfo(ref DisplayConfigSetAdvancedColorState deviceInfo);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDC(string driver, string? device, string? port, IntPtr initData);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool GetDeviceGammaRamp(IntPtr hdc, [Out] ushort[] ramp);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool SetDeviceGammaRamp(IntPtr hdc, ushort[] ramp);
}

internal readonly record struct Colour(byte R, byte G, byte B)
{
    public static Colour Zero => new(0, 0, 0);

    public static Colour Sample(int x, int y)
    {
        using var bitmap = new Bitmap(1, 1);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.CopyFromScreen(x, y, 0, 0, new Size(1, 1));
        var colour = bitmap.GetPixel(0, 0);
        return new Colour(colour.R, colour.G, colour.B);
    }

    public override string ToString() => $"R{R} G{G} B{B}";
}
