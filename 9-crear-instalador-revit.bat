@echo off
chcp 65001 >nul
title Crear el instalador del complemento de Revit
setlocal enabledelayedexpansion

cd /d "%~dp0"

echo ==========================================================
echo   CREAR EL INSTALADOR DEL COMPLEMENTO DE REVIT
echo   (para darselo a tus clientes)
echo ==========================================================
echo.
echo   Compila el complemento contra cada Revit 2025 / 2026 de
echo   ESTA computadora y arma un solo
echo       dist\CadLink-Revit-Setup-1.0.0.exe
echo.
echo   El cliente solo da doble clic al .exe: no necesita .NET,
echo   ni este .bat, ni permisos de administrador.
echo.
echo   Hace falta en ESTA computadora: Revit 2025 y/o 2026, el
echo   SDK de .NET 8 y Inno Setup 6.
echo.

set "RAIZ=%~dp0"
set "PROY=%RAIZ%client\src\CadLink.Revit\CadLink.Revit.csproj"
set "MANIFIESTO=%RAIZ%client\src\CadLink.Revit\CadLink.Revit.addin"
set "GUION=%RAIZ%installer\CadLinkRevit.iss"
set "PUB=%RAIZ%installer\revit-publicado"
set "LOG=%RAIZ%crear-instalador-revit.log"
set "VER=1.0.0"

echo "%RAIZ%" | findstr /i /c:"\AppData\Local\Temp\" >nul
if not errorlevel 1 goto :desde_zip
if not exist "%PROY%" goto :no_proyecto
if not exist "%GUION%" goto :no_proyecto

echo Crear instalador de Revit > "%LOG%"

set /p "VER_IN=Version del instalador [!VER!]: "
if defined VER_IN set "VER=!VER_IN!"

REM ---------- El SDK de .NET ----------
set "DOTNET="
for /f "tokens=1" %%s in ('dotnet --list-sdks 2^>nul') do for /f "tokens=1 delims=." %%m in ("%%s") do if %%m GEQ 8 set "DOTNET=dotnet"
if not defined DOTNET if exist "%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" set "DOTNET=%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe"
if not defined DOTNET goto :sin_dotnet
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"

REM ---------- Inno Setup ----------
set "ISCC="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not defined ISCC if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not defined ISCC for /f "delims=" %%s in ('where ISCC 2^>nul') do if not defined ISCC set "ISCC=%%s"
if not defined ISCC goto :sin_inno

REM ---------- Compilar para cada Revit ----------
if exist "%PUB%" rmdir /s /q "%PUB%"
mkdir "%PUB%"
set "HECHAS="

set "FALLO="
for %%v in (2025 2026) do call :compilar %%v
if defined FALLO goto :error_compilar
if not defined HECHAS goto :sin_revit

REM ---------- Empaquetar ----------
echo.
echo   Armando el instalador con Inno Setup...
"%ISCC%" /DVersion=%VER% "%GUION%" >> "%LOG%" 2>&1
if errorlevel 1 goto :error_iscc
if not exist "%RAIZ%dist\CadLink-Revit-Setup-%VER%.exe" goto :error_iscc

echo.
echo ==========================================================
echo   LISTO
echo ==========================================================
echo.
echo   Instalador:  dist\CadLink-Revit-Setup-%VER%.exe
echo   Trae el complemento para Revit:!HECHAS!
echo.
echo   Mandale ese .exe a tu cliente. Con Revit cerrado, le da
echo   doble clic y sigue los pasos. Se desinstala desde
echo   Configuracion ^> Aplicaciones ^> "CadLink para Revit".
echo.
explorer "%RAIZ%dist"
pause
exit /b 0


:compilar
if defined FALLO exit /b 1
set "RUTA="
for %%d in (C D E F G H) do if not defined RUTA if exist "%%d:\Program Files\Autodesk\Revit %1\RevitAPI.dll" set "RUTA=%%d:\Program Files\Autodesk\Revit %1"
if not defined RUTA exit /b 0

echo.
echo   Revit %1: compilando...
echo ===== Revit %1: !RUTA! ===== >> "%LOG%"
set "OUT=%TEMP%\CadLink-Revit-Setup-%1"
if exist "!OUT!" rmdir /s /q "!OUT!"

"!DOTNET!" build "%PROY%" -c Release --nologo --no-incremental -o "!OUT!" /p:RutaRevit="!RUTA!" /p:NuGetAudit=false >> "%LOG%" 2>&1
if errorlevel 1 set "FALLO=%1"
if not defined FALLO if not exist "!OUT!\CadLink.Revit.dll" set "FALLO=%1"
if defined FALLO exit /b 1

mkdir "%PUB%\%1"
copy /y "!OUT!\CadLink.Revit.dll" "%PUB%\%1\" >nul
copy /y "!OUT!\CadLink.Revit.Nucleo.dll" "%PUB%\%1\" >nul
copy /y "%MANIFIESTO%" "%PUB%\%1\" >nul
echo   Revit %1: listo.
set "HECHAS=!HECHAS! %1"
exit /b 0


:desde_zip
echo.
echo ERROR: lo estas abriendo desde dentro del ZIP. Extraelo
echo primero (clic derecho ^> Extraer todo) y ejecutalo ahi.
goto :error

:no_proyecto
echo.
echo ERROR: no encuentro los archivos del proyecto. Ejecuta esto
echo desde la carpeta del proyecto, sin moverlo.
goto :error

:sin_dotnet
echo.
echo ERROR: falta el SDK de .NET 8. Ejecuta primero
echo 7-instalar-plugin-revit.bat (lo instala solo) o bajalo de
echo   https://dotnet.microsoft.com/download/dotnet/8.0
goto :error

:sin_inno
echo.
echo ERROR: falta Inno Setup 6. Bajalo gratis de
echo   https://jrsoftware.org/isdl.php
echo instalalo (con el idioma Espanol) y vuelve a ejecutar esto.
goto :error

:sin_revit
echo.
echo ERROR: no encuentro Revit 2025 ni 2026 en esta computadora.
echo El complemento se compila contra el Revit que tengas aqui.
goto :error

:error_compilar
echo.
echo ERROR: no compilo para Revit !FALLO!. Ultimas lineas:
powershell -NoProfile -Command "Get-Content -LiteralPath $env:LOG -Tail 25"
echo Mandame el archivo completo:  %LOG%
goto :error

:error_iscc
echo.
echo ERROR: Inno Setup no armo el instalador. Ultimas lineas:
powershell -NoProfile -Command "Get-Content -LiteralPath $env:LOG -Tail 25"
goto :error

:error
echo.
pause
exit /b 1
