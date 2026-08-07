; Instalador de Escáner V&C.
; Empaqueta el output de "dotnet publish" (self-contained win-x64, ver
; src/EscanerVC.App/Properties/PublishProfiles/win-x64.pubxml) en un único
; EscanerVC-Setup-<version>.exe: instala por usuario (sin requerir admin),
; crea accesos directos en Escritorio/Menú Inicio y un desinstalador.
;
; Uso: build.ps1 en esta misma carpeta hace "dotnet publish" + compila esto.
; Compilación manual: ISCC installer.iss (desde esta carpeta, tras publicar).

#define MyAppName "Escáner V&C"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Verificación y Control"
#define MyAppExeName "EscanerVC.App.exe"
#define MyPublishDir "..\src\EscanerVC.App\bin\Release\net8.0-windows10.0.26100.0\win-x64\publish"

[Setup]
AppId={{43D81B76-3CC4-426F-AC01-563DF7AF564F}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
; Instalación por usuario (sin UAC): los técnicos que usan la app no
; necesariamente tienen permisos de administrador en su equipo.
DefaultDirName={autopf}\EscanerVC
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=output
OutputBaseFilename=EscanerVC-Setup-{#MyAppVersion}
SetupIconFile=..\assets\Escaner.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; credentials.json queda excluido a propósito: es una service-account key de
; Google sin uso (el login corre por Supabase, ver memoria del proyecto) y
; nunca debe salir de esta máquina.
Source: "{#MyPublishDir}\*"; DestDir: "{app}"; Excludes: "credentials.json"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent
