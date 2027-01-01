using System.Globalization;

namespace TeinteLab.App;

/// <summary>The interface languages TeinteLab ships with.</summary>
public enum AppLanguage
{
    French,
    English,
}

/// <summary>
/// Lightweight, dependency-free localization. Every user-visible string lives
/// here as a (French, English) pair; <see cref="Get"/> returns the active
/// language's value (French when a key is missing). The active language is
/// restored from <see cref="PreferencesStore"/> at startup, following Windows
/// until the user picks one in the Options pane.
/// </summary>
public static class Loc
{
    public static AppLanguage Current { get; private set; } = AppLanguage.French;

    private static readonly Dictionary<string, (string French, string English)> Strings =
        new(StringComparer.Ordinal)
        {
            ["AppSubtitle"] = ("Éditeur de colorisation ICC", "ICC colorization editor"),
            ["NavBasic"] = ("De base", "Basic"),
            ["NavAdvanced"] = ("Avancé", "Advanced"),
            ["NavOptions"] = ("Options", "Options"),
            ["DisplayLabel"] = ("Écran :", "Display :"),
            ["DisplayNumber"] = ("Écran {0}", "Display {0}"),
            ["ClickToClose"] = ("Cliquez pour fermer", "Click to close"),
            ["DisplayPlaceholder"] = ("Sélectionner un écran…", "Select a display…"),
            ["Identify"] = ("Identifier", "Identify"),
            ["ProfileLabel"] = ("Profil ICC :", "Profile ICC :"),
            ["ProfilePlaceholder"] = ("Sélectionner un profil…", "Select a profile…"),
            ["PreviewTitle"] = ("Aperçu", "Preview"),
            ["StatusLogTitle"] = ("Messages", "Messages"),
            ["Before"] = ("Avant", "Before"),
            ["After"] = ("Après", "After"),
            ["SectionLight"] = ("Lumière", "Light"),
            ["SectionColor"] = ("Couleur", "Color"),
            ["SectionLevels"] = ("Niveaux", "Levels"),
            ["SectionGains"] = ("Gains", "Gains"),
            ["SectionFilter"] = ("Filtre", "Filter"),
            ["Reset"] = ("Réinitialiser", "Reset"),
            ["Neutral"] = ("Neutre", "Neutral"),
            ["Save"] = ("Enregistrer sous…", "Save as…"),
            ["OptionsTitle"] = ("Options", "Options"),
            ["LanguageTitle"] = ("Langue", "Language"),
            ["LanguageDesc"] =
                ("Choisissez la langue de l'interface. Le choix est conservé pour la prochaine session.",
                 "Choose the interface language. Your choice is kept for the next session."),
            // Language names are endonyms: shown in their own language in
            // every UI language ("Français" and "English" in both FR and EN).
            ["French"] = ("Français", "Français"),
            ["English"] = ("English", "English"),

            // Profile deletion (Options).
            ["DeleteTitle"] = ("Suppression de profil", "Delete a profile"),
            ["DeleteDesc"] =
                ("Choisissez un profil ICC créé par TeinteLab, sur n'importe quel écran, puis supprimez-le. Le fichier ICC associé est effacé en même temps.",
                 "Choose an ICC profile created by TeinteLab, on any display, then delete it. The associated ICC file is erased at the same time."),
            ["DeletePlaceholder"] = ("Sélectionner un profil…", "Select a profile…"),
            ["Delete"] = ("Supprimer", "Delete"),
            ["DeleteConfirmTitle"] = ("Supprimer ce profil ?", "Delete this profile?"),
            ["DeleteConfirmContent"] =
                ("Le profil « {0} » ({1}) et son fichier ICC seront supprimés définitivement.",
                 "The profile \"{0}\" ({1}) and its ICC file will be permanently deleted."),
            ["DeleteActiveWarning"] =
                ("Ce profil est actuellement actif sur un écran : sa correction des couleurs sera retirée.",
                 "This profile is currently active on a display: its color correction will be removed."),
            ["DeleteFinalTitle"] = ("Confirmer la suppression définitive ?", "Confirm permanent deletion?"),
            ["DeleteFinalContent"] =
                ("Cette action est irréversible. Le profil « {0} » ne pourra pas être récupéré.",
                 "This action is irreversible. The profile \"{0}\" cannot be recovered."),
            ["DeleteFinal"] = ("Supprimer définitivement", "Delete permanently"),
            ["StatusProfileDeleted"] = ("Profil « {0} » supprimé.", "Profile \"{0}\" deleted."),
            ["StatusDeleteFailed"] = ("Échec de la suppression : {0}", "Deletion failed: {0}"),
            ["StatusDeleteAdminRequired"] =
                ("Suppression annulée : l'autorisation administrateur est nécessaire pour retirer ce profil de Windows.",
                 "Deletion cancelled: administrator permission is needed to remove this profile from Windows."),
            ["StatusDeleteStillInstalled"] =
                ("Suppression annulée : Windows n'a pas retiré ce profil.",
                 "Deletion cancelled: Windows did not remove this profile."),

            // Slider rows.
            ["RowBrightness"] = ("Luminosité (%)", "Brightness (%)"),
            ["RowContrast"] = ("Contraste (%)", "Contrast (%)"),
            ["RowShadows"] = ("Ombres (%)", "Shadows (%)"),
            ["RowHighlights"] = ("Hautes lumières (%)", "Highlights (%)"),
            ["RowTemperature"] = ("Température (K)", "Temperature (K)"),
            ["RowTint"] = ("Teinte", "Tint"),
            ["RowSaturation"] = ("Saturation (%)", "Saturation (%)"),
            ["RowBlackLevel"] = ("Niveau de noir (%)", "Black level (%)"),
            ["RowWhiteLevel"] = ("Niveau de blanc (%)", "White level (%)"),
            ["RowGamma"] = ("Gamma", "Gamma"),
            ["RowGainR"] = ("Gain R", "Gain R"),
            ["RowGainG"] = ("Gain V", "Gain G"),
            ["RowGainB"] = ("Gain B", "Gain B"),
            ["RowVibrance"] = ("Vibrance", "Vibrance"),
            ["RowSharpness"] = ("Netteté", "Sharpness"),
            ["RowResetTo"] = ("Réinitialiser à {0}", "Reset to {0}"),
            ["RowReset"] = ("Réinitialiser {0}", "Reset {0}"),

            ["ProfileActiveSuffix"] = ("(actif)", "(active)"),

            // Activate button.
            ["Activate"] = ("Activer", "Activate"),
            ["CreateAndActivate"] = ("Créer et activer", "Create and activate"),
            ["ActiveProfile"] = ("Profil actif", "Active profile"),
            ["TooltipAlreadyActive"] =
                ("Ce profil est déjà associé à l'écran.", "This profile is already associated with the display."),
            ["TooltipAssociate"] =
                ("Associer ce profil ICC à l'écran (toutes les applications).",
                 "Associate this ICC profile with the display (all applications)."),
            ["TooltipCreateAndActivate"] =
                ("Ce profil n'a pas encore de fichier ICC : créer le fichier ICC à partir des réglages actuels et l'associer à l'écran.",
                 "This profile has no ICC file yet: create the ICC file from the current settings and associate it with the display."),

            // Status bar.
            ["StatusNoDisplay"] = ("Aucun écran détecté", "No display detected"),
            ["StatusError"] = ("Erreur : {0}", "Error: {0}"),
            ["StatusProfileError"] = ("Erreur profil : {0}", "Profile error: {0}"),
            ["StatusNoMhc2"] = ("Pas MHC2", "No MHC2"),
            ["StatusProfileSelectedActive"] =
                ("Profil « {0} » sélectionné (déjà actif sur cet écran)",
                 "Profile \"{0}\" selected (already active on this display)"),
            ["StatusProfileLoaded"] =
                ("Profil « {0} » chargé — cliquez sur Activer pour l'associer à l'écran",
                 "Profile \"{0}\" loaded — click Activate to associate it with the display"),
            ["StatusActivated"] =
                ("Profil « {0} » activé sur {1}",
                 "Profile \"{0}\" activated on {1}"),
            ["StatusAdminRequired"] =
                ("Activation impossible : lancez TeinteLab en tant qu'administrateur.",
                 "Cannot activate: run TeinteLab as administrator."),
            ["StatusActivateFailed"] = ("Échec de l'activation du profil : {0}", "Profile activation failed: {0}"),
            ["StatusIdentifying"] = ("Identification : {0}", "Identifying: {0}"),
            ["StatusIdentifyFailed"] = ("Identification impossible : {0}", "Identification failed: {0}"),
            ["StatusRestored"] =
                ("Réglages restaurés (état d'avant les modifications)",
                 "Settings restored (state before the changes)"),
            ["StatusZeroed"] = ("Réglages remis à zéro", "Settings zeroed"),

            // Save dialog.
            ["DialogUpdate"] = ("Mettre à jour « {0} »", "Update \"{0}\""),
            ["DialogNewName"] = ("Enregistrer sous un nouveau nom", "Save under a new name"),
            ["DialogProfileNamePlaceholder"] = ("Nom du profil", "Profile name"),
            ["DialogDisplay"] = ("Écran : {0}", "Display: {0}"),
            ["DialogEditing"] = ("Profil en cours d'édition : « {0} »", "Profile being edited: \"{0}\""),
            ["DialogInstalled"] =
                ("Le profil est installé et associé à cet écran ; il s'applique à toutes les applications.",
                 "The profile is installed and associated with this display; it applies to all applications."),
            ["DialogActiveProfile"] = ("Profil actif : {0}", "Active profile: {0}"),
            ["DialogNonNeutral"] = ("Réglages non neutres : {0} paramètre(s).", "Non-neutral settings: {0} parameter(s)."),
            ["DialogMode"] = ("Mode d'enregistrement", "Save mode"),
            ["DialogTitle"] = ("Enregistrer le profil", "Save profile"),
            ["DialogApply"] = ("Appliquer", "Apply"),
            ["DialogCancel"] = ("Annuler", "Cancel"),
            ["StatusDialogAlreadyOpen"] = ("Un autre dialogue est déjà ouvert.", "Another dialog is already open."),
            ["StatusSaveCancelledEmpty"] =
                ("Enregistrement annulé : le nom du profil est vide.", "Save cancelled: the profile name is empty."),
            ["StatusNameInUse"] =
                ("Le profil « {0} » existe déjà avec les mêmes réglages : aucun changement à enregistrer.",
                 "Profile \"{0}\" already exists with the same settings: nothing to save."),
            ["StatusInvalidProfile"] =
                ("Profil invalide, installation annulée : {0}", "Invalid profile, installation cancelled: {0}"),
            ["StatusSaved"] =
                ("Profil « {0} » enregistré et appliqué sur {1}",
                 "Profile \"{0}\" saved and applied to {1}"),
            ["StatusOverwritten"] =
                ("Profil « {0} » écrasé avec les nouveaux réglages sur {1}",
                 "Profile \"{0}\" overwritten with the new settings on {1}"),
            ["StatusInstallAdmin"] =
                ("Installation impossible : lancez TeinteLab en tant qu'administrateur.",
                 "Installation failed: run TeinteLab as administrator."),
            ["StatusApplyFailed"] = ("Échec de l'application du profil : {0}", "Profile application failed: {0}"),
            ["StatusSystemScope"] =
                ("Cet écran utilise les réglages système : lancez TeinteLab.exe en administrateur pour appliquer le profil.",
                 "This display uses system settings: run TeinteLab.exe as administrator to apply the profile."),
            ["StatusElevatedLaunchFailed"] =
                ("Impossible de lancer l'application élevée.", "Could not launch the elevated application."),
            ["StatusAdminRefused"] =
                ("Enregistrement annulé : autorisation administrateur refusée.",
                 "Save cancelled: administrator permission denied."),

            // Live gamma ramp.
            ["StatusLivePreviewInactive"] =
                ("Aperçu écran physique désactivé : ce profil n'est pas actif sur l'écran — cliquez sur « Activer » pour l'appliquer à l'écran.",
                 "Physical-display preview disabled: this profile is not active on the display — click \"Activate\" to apply it to the display."),
            ["StatusPreviewClamped"] =
                ("Aperçu moniteur limité par le pilote sur ce réglage extrême — « Enregistrer sous » l'appliquera intégralement via le profil ICC.",
                 "Monitor preview limited by the driver for this extreme setting — \"Save as\" will apply it fully via the ICC profile."),
            ["StatusGammaRefused"] =
                ("Rampe gamma refusée par le pilote : utilisez « Enregistrer sous » pour appliquer à l'écran physique (profil ICC).",
                 "Gamma ramp refused by the driver: use \"Save as\" to apply to the physical display (ICC profile)."),
        };

    /// <summary>Returns the active language's string for <paramref name="key"/>, formatted with <paramref name="args"/>.</summary>
    public static string Get(string key, params object?[] args)
    {
        if (!Strings.TryGetValue(key, out var pair))
        {
            return key;
        }

        var format = Current == AppLanguage.English ? pair.English : pair.French;
        return args.Length == 0 ? format : string.Format(CultureInfo.CurrentCulture, format, args);
    }

    /// <summary>
    /// Loads the startup language without saving it, so the interface keeps
    /// following Windows until the user makes a choice.
    /// </summary>
    public static void Initialize() => Current = PreferencesStore.LoadLanguage();

    /// <summary>Switches the active language and persists the choice.</summary>
    public static void SetLanguage(AppLanguage language)
    {
        Current = language;
        PreferencesStore.SaveLanguage(language);
    }

    /// <summary>Formats a row reset tooltip for a default value shown with <paramref name="decimals"/> decimals.</summary>
    public static string ResetTooltip(double defaultValue, int decimals)
    {
        var formatted = defaultValue.ToString(
            "F" + decimals.ToString(CultureInfo.InvariantCulture),
            CultureInfo.CurrentCulture);
        return Get("RowResetTo", formatted);
    }
}
