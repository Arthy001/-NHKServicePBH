; Script generated for Inno Setup 6
; Application: NHKService Windows Service Installer

#define MyAppName "NHKService"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "NHK"
#define MyAppExeName "NHKService.exe"
#define MyAppSourceDir "..\NHKService\bin\Release"

[Setup]
; NOTE: The value of AppId uniquely identifies this application.
AppId={{D8767788-D24C-4519-8F1E-13A6298F173F}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputBaseFilename=NHKService_Setup
OutputDir=Output
Compression=lzma
SolidCompression=yes
WizardStyle=modern

; Windows Service requires Administrator privileges
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Dirs]
Name: "{app}\Logs"; Permissions: authusers-modify
Name: "{app}\Error Logs"; Permissions: authusers-modify

[Files]
; Main Executable
Source: "{#MyAppSourceDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
; Application Configuration file (preserve user settings on upgrade)
Source: "{#MyAppSourceDir}\{#MyAppExeName}.config"; DestDir: "{app}"; Flags: onlyifdoesntexist uninsneveruninstall
; PDB debug symbols (optional)
Source: "{#MyAppSourceDir}\NHKService.pdb"; DestDir: "{app}"; Flags: ignoreversion

[Run]
; 1. Stop service if already running before installation
Filename: "{sys}\net.exe"; Parameters: "stop {#MyAppName}"; Flags: runhidden; StatusMsg: "Stopping old service instance (if running)..."

; 2. Register Windows Service using InstallUtil
Filename: "{code:GetInstallUtilPath}"; Parameters: """{app}\{#MyAppExeName}"""; Flags: runhidden; StatusMsg: "Installing and registering {#MyAppName}..."

; 3. Start Windows Service
Filename: "{sys}\net.exe"; Parameters: "start {#MyAppName}"; Flags: runhidden; StatusMsg: "Starting {#MyAppName}..."

[UninstallRun]
; 1. Stop service
Filename: "{sys}\net.exe"; Parameters: "stop {#MyAppName}"; Flags: runhidden; StatusMsg: "Stopping {#MyAppName}..."

; 2. Unregister Windows Service using InstallUtil
Filename: "{code:GetInstallUtilPath}"; Parameters: "/u ""{app}\{#MyAppExeName}"""; Flags: runhidden; StatusMsg: "Unregistering {#MyAppName}..."

; 3. Ensure service entry is removed from SCM
Filename: "{sys}\sc.exe"; Parameters: "delete {#MyAppName}"; Flags: runhidden

[Code]
// Determine appropriate InstallUtil path (.NET Framework 4.0/4.8 64-bit or 32-bit)
function GetInstallUtilPath(Param: String): String;
begin
  if IsWin64 and FileExists(ExpandConstant('{dotnet4064}\InstallUtil.exe')) then
    Result := ExpandConstant('{dotnet4064}\InstallUtil.exe')
  else
    Result := ExpandConstant('{dotnet40}\InstallUtil.exe');
end;
