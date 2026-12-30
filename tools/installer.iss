; Windows-Installer. Aufruf über tools\veroeffentlichen.ps1.
[Setup]
AppId={{85F952F3-60CE-4924-B83C-0555BC1F28A3}
AppName=Snake Puzzle
AppVersion={#Version}
AppPublisher=gthts
AppPublisherURL=https://github.com/gthts/snake-puzzle
; Ohne Administratorrechte, nur für den angemeldeten Benutzer
PrivilegesRequired=lowest
DefaultDirName={autopf}\SnakePuzzle
DefaultGroupName=Snake Puzzle
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#Ziel}
OutputBaseFilename=SnakePuzzle-{#Version}-Setup
UninstallDisplayIcon={app}\SnakePuzzle.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[InstallDelete]
; Beim Aktualisieren keine Dateien der alten Version liegen lassen
Type: filesandordirs; Name: "{app}\SnakePuzzle_Data"

[Files]
Source: "{#Quelle}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\Snake Puzzle"; Filename: "{app}\SnakePuzzle.exe"
Name: "{autodesktop}\Snake Puzzle"; Filename: "{app}\SnakePuzzle.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\SnakePuzzle.exe"; Description: "{cm:LaunchProgram,Snake Puzzle}"; Flags: nowait postinstall skipifsilent
