[Setup]
AppId=SoundManager.7B044475
AppName=Sound Manager
AppVersion=1.0.0
DefaultDirName={localappdata}\Programs\Sound Manager
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\SoundManager.exe
SetupIconFile=SoundManager.ico
OutputDir=.
OutputBaseFilename=SoundManagerSetup
AppMutex=Local\SoundManager.7B044475
WizardStyle=modern

[Messages]
SetupAppRunningError=Please select Exit Sound Manager from the system tray, then click OK to continue.
UninstallAppRunningError=Please select Exit Sound Manager from the system tray, then click OK to continue.

[Tasks]
Name: "startup"; Description: "Start Sound Manager in the system tray when I sign in"; Flags: unchecked; Check: not InstalledAlready

[Files]
Source: "SoundManager.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Sound Manager"; Filename: "{app}\SoundManager.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "SoundManager"; ValueData: """{app}\SoundManager.exe"" --tray"; Tasks: startup; Check: not InstalledAlready
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "SoundManager"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\SoundManager.exe"; Parameters: "--tray"; Description: "Start Sound Manager in the system tray"; Flags: nowait postinstall skipifsilent

[Code]
function InstalledAlready: Boolean;
begin
  Result := RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\SoundManager.7B044475_is1');
end;
