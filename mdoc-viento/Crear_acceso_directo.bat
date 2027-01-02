@echo off
rem Crea el acceso directo "MDOC Viento 2020" en el escritorio con el icono del programa
cd /d "%~dp0"
where py >nul 2>nul
if not errorlevel 1 ( py -3 MDOC_Viento.pyw --acceso-directo ) else ( python MDOC_Viento.pyw --acceso-directo )
pause
