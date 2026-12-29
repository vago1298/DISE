@echo off
chcp 65001 >nul
title Actualizar CadLink
setlocal
cd /d "%~dp0"

echo ==========================================================
echo   ACTUALIZAR CADLINK A LA VERSION MAS NUEVA
echo ==========================================================
echo.
echo   Baja de GitHub la version mas nueva y la pone en una
echo   carpeta NUEVA, junto a esta. Esta carpeta no se toca: si
echo   algo sale mal, aqui sigue todo como estaba.
echo.

REM ---------------------------------------------------------------------
REM  Sin bloques de parentesis a proposito, todo con etiquetas y goto,
REM  como los demas .bat: en CMD un parentesis dentro de un echo que este
REM  dentro de un bloque rompe el bloque entero.
REM
REM  NO SE COPIA ENCIMA DE ESTA CARPETA. Copiar encima dejaria los archivos
REM  que la version nueva ya no trae (un .cs renombrado se compilaria dos
REM  veces), y borrar lo que sobra podria borrar algo tuyo. Una carpeta nueva
REM  no tiene ninguno de los dos problemas, y es lo mismo que hacer a mano:
REM  bajar el zip y descomprimirlo en una carpeta nueva.
REM ---------------------------------------------------------------------

REM ---------- Esta copia de CadLink ----------
set "RAIZ=%~dp0"
if exist "%RAIZ%client\src\CadLink.App\CadLink.App.csproj" goto :raiz_ok
set "RAIZ=%~dp0cadlink\"
if exist "%RAIZ%client\src\CadLink.App\CadLink.App.csproj" goto :raiz_ok
goto :no_proyecto

:raiz_ok
set "VER_ACTUAL="
for /f "tokens=3 delims=<>" %%v in ('findstr /c:"<Version>" "%RAIZ%client\src\CadLink.App\CadLink.App.csproj"') do set "VER_ACTUAL=%%v"
echo   Version de esta carpeta: %VER_ACTUAL%

REM ---------- De donde se baja ----------
set "REPO=https://github.com/vago1298/DISE"
if exist "%RAIZ%.github-repo.txt" set /p REPO=<"%RAIZ%.github-repo.txt"
set "REPO=%REPO:.git=%"
set "RAMA=memorias-de-calculo-y-mdoc-viento"
if exist "%RAIZ%.rama-actualizar.txt" set /p RAMA=<"%RAIZ%.rama-actualizar.txt"
echo   Repositorio: %REPO%
echo   Rama:        %RAMA%
echo.
echo   Para seguir con esa rama pulsa Enter. Para otra, escribe su nombre
echo   (por ejemplo main, cuando los cambios ya esten juntos ahi).
set "OTRA="
set /p OTRA="   Rama: "
if defined OTRA set "RAMA=%OTRA%"
set "URL=%REPO%/archive/refs/heads/%RAMA%.zip"

REM ---------- La carpeta nueva va junto a esta ----------
for %%p in ("%RAIZ%.") do set "AQUI=%%~fp"
for %%p in ("%AQUI%\..") do set "PADRE=%%~fp"
set "BAJADA=%PADRE%\cadlink-descarga-%RANDOM%"
mkdir "%BAJADA%" >nul 2>&1
if not exist "%BAJADA%" goto :sin_carpeta
set "ZIP=%BAJADA%\cadlink.zip"

echo.
echo   Bajando %URL%
echo   Tarda uno o dos minutos...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ProgressPreference='SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12; try { Invoke-WebRequest -UseBasicParsing -Uri '%URL%' -OutFile '%ZIP%'; exit 0 } catch { Write-Host $_.Exception.Message; exit 1 }"
if errorlevel 1 goto :sin_descarga
if not exist "%ZIP%" goto :sin_descarga

echo   Descomprimiendo...
powershell -NoProfile -ExecutionPolicy Bypass -Command "try { Expand-Archive -LiteralPath '%ZIP%' -DestinationPath '%BAJADA%\x' -Force; exit 0 } catch { Write-Host $_.Exception.Message; exit 1 }"
if errorlevel 1 goto :sin_descomprimir

set "NUEVO="
for /d %%d in ("%BAJADA%\x\*") do set "NUEVO=%%d"
if not defined NUEVO goto :zip_raro
if not exist "%NUEVO%\client\src\CadLink.App\CadLink.App.csproj" goto :zip_raro
set "VER_NUEVA="
for /f "tokens=3 delims=<>" %%v in ('findstr /c:"<Version>" "%NUEVO%\client\src\CadLink.App\CadLink.App.csproj"') do set "VER_NUEVA=%%v"
if not defined VER_NUEVA set "VER_NUEVA=nueva"

set "FECHA=%RANDOM%"
for /f %%f in ('powershell -NoProfile -Command "Get-Date -Format yyyy-MM-dd_HHmm"') do set "FECHA=%%f"
set "DESTINO=%PADRE%\CadLink-%VER_NUEVA%-%FECHA%"
if exist "%DESTINO%" set "DESTINO=%DESTINO%-%RANDOM%"
move "%NUEVO%" "%DESTINO%" >nul
if errorlevel 1 goto :sin_mover

REM Lo que queda de la descarga: el zip y las carpetas, que ya estan vacias.
REM rmdir sin /s solo borra una carpeta vacia: no se lleva nada mas.
del /q "%ZIP%" >nul 2>&1
rmdir "%BAJADA%\x" >nul 2>&1
rmdir "%BAJADA%" >nul 2>&1

REM ---------- Lo tuyo pasa a la carpeta nueva ----------
> "%DESTINO%\.rama-actualizar.txt" echo %RAMA%

REM cadlink.config.json es tuyo (la direccion del servidor de licencias,
REM la ruta de la libreria de ETABS): si lo cambiaste, se pasa el tuyo, y el
REM que trae la version nueva se guarda aparte para que no se pierda.
set "CFG_VIEJO=%RAIZ%client\src\CadLink.App\cadlink.config.json"
set "CFG_NUEVO=%DESTINO%\client\src\CadLink.App\cadlink.config.json"
if not exist "%CFG_VIEJO%" goto :cfg_listo
if not exist "%CFG_NUEVO%" goto :cfg_copiar
fc /b "%CFG_VIEJO%" "%CFG_NUEVO%" >nul 2>&1
if not errorlevel 1 goto :cfg_listo
copy /y "%CFG_NUEVO%" "%DESTINO%\client\src\CadLink.App\cadlink.config.nuevo.json" >nul
:cfg_copiar
copy /y "%CFG_VIEJO%" "%CFG_NUEVO%" >nul
echo   Se paso tu cadlink.config.json a la carpeta nueva. El que trae la
echo   version nueva quedo como cadlink.config.nuevo.json, por si lo quieres ver.
:cfg_listo

echo.
echo ==========================================================
echo   LISTO: CadLink %VER_NUEVA% quedo en
echo      %DESTINO%
echo ==========================================================
echo.
echo   La carpeta de antes, version %VER_ACTUAL%, sigue igual. Borrala
echo   cuando ya no la necesites.
if exist "%RAIZ%server\.venv" echo   OJO: si en esa carpeta corre tu servidor de licencias, no la borres;
if exist "%RAIZ%server\.venv" echo   sigue arrancandolo desde ahi con 2-iniciar-servidor.bat.
echo.
set "ABRIR="
set /p ABRIR="   Abrir CadLink de la carpeta nueva ahora? S/N: "
if /i "%ABRIR%"=="S" goto :abrir
echo.
echo   Para abrirla despues: 3-abrir-app.bat de la carpeta nueva.
echo.
pause
exit /b 0

:abrir
cd /d "%DESTINO%"
call "%DESTINO%\3-abrir-app.bat"
exit /b 0

REM ==========================================================
REM  ERRORES
REM ==========================================================
:no_proyecto
echo.
echo ERROR: no encuentro los archivos de CadLink junto a este .bat.
echo.
echo Busque  client\src\CadLink.App\CadLink.App.csproj  en:
echo    %~dp0
echo    %~dp0cadlink\
echo.
echo Pon este .bat en la carpeta de CadLink, junto a 3-abrir-app.bat.
echo.
pause
exit /b 1

:sin_carpeta
echo.
echo ERROR: no se pudo crear la carpeta de la descarga en
echo    %PADRE%
echo.
echo Revisa que esa carpeta no sea de solo lectura, o mueve la carpeta de
echo CadLink a Documentos y vuelve a correr este .bat.
echo.
pause
exit /b 1

:sin_descarga
echo.
echo ERROR: no se pudo bajar
echo    %URL%
echo.
echo Revisa:
echo   - que haya internet;
echo   - que la rama %RAMA% exista. Si los cambios ya se juntaron en main,
echo     vuelve a correr este .bat y escribe main.
echo.
rmdir "%BAJADA%" >nul 2>&1
pause
exit /b 1

:sin_descomprimir
echo.
echo ERROR: se bajo el zip pero no se pudo descomprimir:
echo    %ZIP%
echo.
echo Puedes descomprimirlo a mano en una carpeta nueva y abrir su 3-abrir-app.bat.
echo.
pause
exit /b 1

:zip_raro
echo.
echo ERROR: el zip no trae CadLink adentro: falta
echo    client\src\CadLink.App\CadLink.App.csproj
echo Lo que se bajo esta en
echo    %BAJADA%
echo.
pause
exit /b 1

:sin_mover
echo.
echo ERROR: no se pudo pasar la version nueva a
echo    %DESTINO%
echo Lo que se bajo esta en
echo    %BAJADA%
echo.
pause
exit /b 1
