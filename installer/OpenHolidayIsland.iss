; Windows-Installer (Inno Setup ab 6.3). Aufruf über installer/build.ps1, das Version und Programmordner übergibt.
;
; Installiert je Benutzer ohne Administratorrechte, damit die Update-Funktion des Spiels ihre Dateien selbst
; austauschen kann. Spielstände, Einstellungen und eingerichtete Spieldaten liegen unter %APPDATA% und bleiben
; bei der Deinstallation erhalten. Das Paket enthält keine Originaldaten.
;
; Liegen die Daten der CD neben dem Installer, übernimmt er sie, sofern es noch keine gibt:
;   - ein Ordner cd-ext, cd oder cd-en (auch unter data\) wird nach %APPDATA%\OpenHolidayIsland\data kopiert,
;   - sonst richtet das Spiel sie aus einem Abbild (.cue, .iso oder .mdf) ein (OpenHolidayIsland.exe --import-only).
; Ohne beides fragt das Spiel beim ersten Start danach.

#ifndef AppVersion
  #error AppVersion fehlt (/DAppVersion=x.y.z)
#endif
#ifndef SourceDir
  #error SourceDir fehlt (/DSourceDir=...)
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

#define AppName "OpenHolidayIsland"
#define AppExe "OpenHolidayIsland.exe"
#define AppUrl "https://github.com/dtnprt/OpenHolidayIsland"

[Setup]
; Die Kennung nie ändern: Daran erkennt Windows eine vorhandene Installation.
AppId={{7C5B3E0A-5B0D-4C6E-9E55-2F4F7C1D9A41}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}
AppUpdatesURL={#AppUrl}/releases
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
LicenseFile=..\LICENSE
SetupIconFile=OpenHolidayIsland.ico
UninstallDisplayIcon={app}\{#AppExe}
OutputDir={#OutputDir}
OutputBaseFilename={#AppName}-{#AppVersion}-win-x64-setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Daten neben dem Installer; uninsneveruninstall: Die Deinstallation lässt sie stehen.
Source: "{src}\cd-ext\*"; DestDir: "{userappdata}\{#AppName}\data\cd-ext"; Flags: external recursesubdirs createallsubdirs uninsneveruninstall; Check: CopyFolder('cd-ext', False)
Source: "{src}\cd\*"; DestDir: "{userappdata}\{#AppName}\data\cd"; Flags: external recursesubdirs createallsubdirs uninsneveruninstall; Check: CopyFolder('cd', False)
Source: "{src}\cd-en\*"; DestDir: "{userappdata}\{#AppName}\data\cd-en"; Flags: external recursesubdirs createallsubdirs uninsneveruninstall; Check: CopyFolder('cd-en', False)
Source: "{src}\data\cd-ext\*"; DestDir: "{userappdata}\{#AppName}\data\cd-ext"; Flags: external recursesubdirs createallsubdirs uninsneveruninstall; Check: CopyFolder('cd-ext', True)
Source: "{src}\data\cd\*"; DestDir: "{userappdata}\{#AppName}\data\cd"; Flags: external recursesubdirs createallsubdirs uninsneveruninstall; Check: CopyFolder('cd', True)
Source: "{src}\data\cd-en\*"; DestDir: "{userappdata}\{#AppName}\data\cd-en"; Flags: external recursesubdirs createallsubdirs uninsneveruninstall; Check: CopyFolder('cd-en', True)

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[CustomMessages]
de.ImportingData=Spieldaten werden aus dem Abbild eingerichtet ...
en.ImportingData=Setting up the game data from the disc image ...

[Run]
Filename: "{app}\{#AppExe}"; Parameters: """--import={code:ImagePath}"" --import-only"; StatusMsg: "{cm:ImportingData}"; Flags: waituntilterminated; Check: ImportImage
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Sicherung des letzten Updates; alles andere im Programmordner stammt aus dem Paket.
Type: filesandordirs; Name: "{app}\.update-backup"

[Code]
// Die Daten der CD neben dem Installer: als Ordner (cd-ext, cd, cd-en; auch unter data\) oder als Abbild.

function TargetFolder(const Name: string): string;
begin
  Result := ExpandConstant('{userappdata}\{#AppName}\data\') + Name;
end;

// Name als Ordner direkt neben dem Installer; nested: unter data\
function SourceFolder(const Name: string; Nested: Boolean): string;
begin
  if Nested then
    Result := ExpandConstant('{src}\data\') + Name
  else
    Result := ExpandConstant('{src}\') + Name;
end;

// Es werden nur Ordner übernommen, die es am Ziel noch nicht gibt (Neuinstallation und Update lassen alles stehen).
function CopyFolder(const Name: string; Nested: Boolean): Boolean;
begin
  Result := DirExists(SourceFolder(Name, Nested)) and not DirExists(TargetFolder(Name));
  // data\<Name> zählt nur, wenn es keinen Ordner <Name> direkt neben dem Installer gibt
  if Result and Nested then
    Result := not DirExists(SourceFolder(Name, False));
end;

function HaveData: Boolean;
begin
  Result := DirExists(TargetFolder('cd-ext')) or DirExists(TargetFolder('cd')) or DirExists(TargetFolder('cd-en'));
end;

function HaveFolderToCopy: Boolean;
begin
  Result := CopyFolder('cd-ext', False) or CopyFolder('cd', False) or CopyFolder('cd-en', False) or
            CopyFolder('cd-ext', True) or CopyFolder('cd', True) or CopyFolder('cd-en', True);
end;

function FindImage(const Pattern: string): string;
var
  Found: TFindRec;
begin
  Result := '';
  if FindFirst(ExpandConstant('{src}\') + Pattern, Found) then
  begin
    try
      Result := ExpandConstant('{src}\') + Found.Name;
    finally
      FindClose(Found);
    end;
  end;
end;

// .cue vor .iso vor .mdf; eine einzelne .bin ist ohne ihre .cue nicht brauchbar
function ImagePath(Param: string): string;
begin
  Result := FindImage('*.cue');
  if Result = '' then Result := FindImage('*.iso');
  if Result = '' then Result := FindImage('*.mdf');
end;

function ImportImage: Boolean;
begin
  Result := (not HaveData) and (not HaveFolderToCopy) and (ImagePath('') <> '');
end;
