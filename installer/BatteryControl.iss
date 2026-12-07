[Setup]
AppId=Wujie14x.BatteryControl
AppName=Wujie 14X Battery Control
AppVersion={#BuildVersion}
AppPublisher=lronkitty
DefaultDirName={localappdata}\Programs\Wujie 14X Battery Control
DisableProgramGroupPage=yes
DefaultGroupName=Wujie 14X Battery Control
OutputDir={#OutputFolder}
OutputBaseFilename=Wujie14X-BatteryControl-Setup-x64
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19041
LanguageDetectionMethod=uilanguage
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
UninstallDisplayIcon={app}\wujie14x-battery-control.exe
CloseApplications=no
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinese"; MessagesFile: "{#ChineseMessages}"

[CustomMessages]
english.ShortcutTitle=Wujie 14X Battery Control
chinese.ShortcutTitle=无界 14X 电池充电控制

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\{cm:ShortcutTitle}"; Filename: "{app}\wujie14x-battery-control.exe"; WorkingDir: "{app}"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  RunEntry, Expected: String;
begin
  if CurUninstallStep <> usUninstall then
    Exit;
  if not RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run',
      'Wujie14xBatteryControl', RunEntry) then
    Exit;
  Expected := '"' + ExpandConstant('{app}\wujie14x-battery-control.exe') + '" --login-apply';
  if CompareText(RunEntry, Expected) = 0 then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Wujie14xBatteryControl');
end;
