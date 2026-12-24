@echo off
rem Inicia MDOC Viento 2020 (requiere Python 3.10 o posterior)
cd /d "%~dp0"
where pythonw >nul 2>nul
if not errorlevel 1 goto conpythonw
where py >nul 2>nul
if not errorlevel 1 goto conpy
echo No se encontro Python. Instalelo desde https://www.python.org/downloads/
pause
goto :eof
:conpythonw
start "" pythonw MDOC_Viento.pyw
goto :eof
:conpy
start "" py -3 MDOC_Viento.pyw
