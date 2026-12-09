; ============================================================================
;  INSTALADOR DEL COMPLEMENTO DE CADLINK PARA REVIT
;
;  Lo arma 9-crear-instalador-revit.bat: primero compila el complemento contra
;  cada Revit de ESTA computadora y lo deja en installer\revit-publicado\<version>,
;  y despues llama a Inno Setup con este guion. Sale un solo
;  dist\CadLink-Revit-Setup-<version>.exe para darle al cliente.
;
;  El cliente NO necesita .NET SDK ni nada mas: solo Revit 2025 o 2026. Se
;  instala para su usuario, sin permisos de administrador, en
;  %APPDATA%\Autodesk\Revit\Addins\<version>, solo en los Revit que tenga.
; ============================================================================

#ifndef Version
  #define Version "1.0.0"
#endif

#define Nombre     "CadLink para Revit"
#define Empresa    "MiEmpresa"
#define Publicado  "revit-publicado"

#if DirExists(AddBackslash(SourcePath) + Publicado + "\2025")
  #define Hay2025
#endif
#if DirExists(AddBackslash(SourcePath) + Publicado + "\2026")
  #define Hay2026
#endif

#if !Defined(Hay2025) && !Defined(Hay2026)
  #error No hay complemento compilado en installer\revit-publicado. Usa 9-crear-instalador-revit.bat.
#endif

#define RutaIcono "..\client\src\CadLink.App\Assets\app.ico"
#if FileExists(AddBackslash(SourcePath) + RutaIcono)
  #define HayIcono
#endif

[Setup]
; Distinto del de la aplicacion: son dos programas que se instalan y desinstalan por separado.
AppId={{3E9A6C21-8D4B-4F7E-A1C5-6B2D0E9F4A87}
AppName={#Nombre}
AppVersion={#Version}
AppVerName={#Nombre} {#Version}
AppPublisher={#Empresa}
VersionInfoVersion={#Version}
VersionInfoCompany={#Empresa}
VersionInfoDescription=Instalador del complemento de CadLink para Revit
; Los archivos van a la carpeta de complementos de Revit; esta solo guarda el desinstalador.
DefaultDirName={userappdata}\CadLink\Revit
DisableDirPage=yes
DisableProgramGroupPage=yes
CreateUninstallRegKey=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=10.0
OutputDir=..\dist
OutputBaseFilename=CadLink-Revit-Setup-{#Version}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=no
UninstallDisplayName={#Nombre} {#Version}
LicenseFile=LICENCIA.txt
#ifdef HayIcono
SetupIconFile={#RutaIcono}
#endif

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
; TRES archivos por version: el complemento, su nucleo y el manifiesto. Las DLL de Revit
; NO van: hacen que Revit cargue dos veces los mismos tipos.
#ifdef Hay2025
Source: "{#Publicado}\2025\CadLink.Revit.dll";        DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Flags: ignoreversion; Check: HayRevit('2025')
Source: "{#Publicado}\2025\CadLink.Revit.Nucleo.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Flags: ignoreversion; Check: HayRevit('2025')
Source: "{#Publicado}\2025\CadLink.Revit.addin";      DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Flags: ignoreversion; Check: HayRevit('2025')
#endif
#ifdef Hay2026
Source: "{#Publicado}\2026\CadLink.Revit.dll";        DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Flags: ignoreversion; Check: HayRevit('2026')
Source: "{#Publicado}\2026\CadLink.Revit.Nucleo.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Flags: ignoreversion; Check: HayRevit('2026')
Source: "{#Publicado}\2026\CadLink.Revit.addin";      DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Flags: ignoreversion; Check: HayRevit('2026')
#endif

[Messages]
es.FinishedLabel=Listo. Abre Revit: si pregunta si cargar el complemento CadLink, elige «Cargar siempre» (Always Load). La pestaña CadLink aparece en la cinta.

[Code]
{ Si esa version de Revit esta en la computadora: por el registro de Autodesk o por su carpeta. }
function HayRevit(V: String): Boolean;
var
  I: Integer;
begin
  Result := RegKeyExists(HKLM64, 'SOFTWARE\Autodesk\Revit\' + V)
         or RegKeyExists(HKLM64, 'SOFTWARE\Autodesk\Revit\Autodesk Revit ' + V)
         or DirExists(ExpandConstant('{userappdata}\Autodesk\Revit\Addins\' + V))
         or FileExists(ExpandConstant('{commonpf64}\Autodesk\Revit ' + V + '\RevitAPI.dll'));

  if not Result then
    for I := Ord('D') to Ord('H') do
      if FileExists(Chr(I) + ':\Program Files\Autodesk\Revit ' + V + '\RevitAPI.dll') then
        Result := True;
end;

function RevitAbierto: Boolean;
var
  Codigo: Integer;
begin
  Result := Exec(ExpandConstant('{cmd}'), '/c tasklist /fi "imagename eq Revit.exe" | find /i "Revit.exe" >nul',
                 '', SW_HIDE, ewWaitUntilTerminated, Codigo) and (Codigo = 0);
end;

function InitializeSetup: Boolean;
var
  Versiones: String;
begin
  Versiones := '';
#ifdef Hay2025
  if HayRevit('2025') then Versiones := Versiones + ' 2025';
#endif
#ifdef Hay2026
  if HayRevit('2026') then Versiones := Versiones + ' 2026';
#endif

  if Versiones = '' then
  begin
    MsgBox('No encontré Revit 2025 ni 2026 en esta computadora.' + #13#10#13#10 +
           'Este complemento funciona con Revit 2025 y 2026.', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';

  while RevitAbierto do
    if MsgBox('Revit está abierto. Guarda tu trabajo, cierra Revit y pulsa Aceptar.' + #13#10 +
              'Con Revit abierto no se puede reemplazar el complemento.', mbInformation, MB_OKCANCEL) = IDCANCEL then
    begin
      Result := 'Cierra Revit y vuelve a ejecutar el instalador.';
      Exit;
    end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;

  while RevitAbierto do
    if MsgBox('Cierra Revit para quitar el complemento y pulsa Aceptar.', mbInformation, MB_OKCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
end;
