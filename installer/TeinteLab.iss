; TeinteLab installer (Inno Setup 6).
;
; Per-user install: no administrator rights are needed and the app lands in
; %LocalAppData%\Programs\TeinteLab. Nothing is written to %APPDATA% or
; %LocalAppData%\TeinteLab by the installer, and uninstalling only removes
; {app}: the user's profiles (%APPDATA%\TeinteLab\profiles, including the
; TeinteLab_*.icc files), preferences (%LocalAppData%\TeinteLab\preferences.json)
; and safety journal survive every install, upgrade and uninstall. The ICC
; profiles installed into the Windows color directory by the app itself are
; likewise left in place; removing one is a user action in the Options pane.
;
; Upgrades: the stable AppId below makes Setup find a previous installation
; and replace it in place (same directory, same Start Menu group), so a
; newer setup simply overwrites the previous TeinteLab.exe.

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif

#ifndef SourceDir
  #define SourceDir "..\src\TeinteLab.App\bin\Release\net8.0-windows10.0.22621.0\win-x64\publish"
#endif

#define MyAppName "TeinteLab"
#define MyAppPublisher "TeinteLab"

[Setup]
AppId={{D0CD602E-EB79-4F1D-8421-5E3710A32637}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\TeinteLab
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
UsePreviousAppDir=yes
UsePreviousTasks=yes
CloseApplications=yes
RestartApplications=yes
SetupIconFile=..\src\TeinteLab.App\Assets\TeinteLab.ico
UninstallDisplayIcon={app}\TeinteLab.exe
UninstallDisplayName={#MyAppName} {#MyAppVersion}
OutputDir=..\dist
OutputBaseFilename=TeinteLab-Setup-{#MyAppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Single-file self-contained publish: the executable is the whole app.
; The .pdb debug symbols next to it are deliberately not shipped.
Source: "{#SourceDir}\TeinteLab.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\TeinteLab.exe"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\TeinteLab.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\TeinteLab.exe"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall
