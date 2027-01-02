# Desinstalador de MDOC Viento 2020. Quita el programa, sus accesos directos y su registro en Windows.
# No borra tus proyectos (Documentos\MDOC Viento 2020).
Add-Type -AssemblyName System.Windows.Forms
$Nombre  = 'MDOC Viento 2020'
$Destino = $PSScriptRoot
$Clave   = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MDOCViento2020'

$r = [System.Windows.Forms.MessageBox]::Show(
    "¿Desinstalar $Nombre?`n`nTus proyectos guardados en Documentos no se borran.",
    "Desinstalar $Nombre", 'YesNo', 'Question')
if ($r -ne 'Yes') { exit 1 }

# cierra el programa si está abierto (su proceso pythonw ejecuta MDOC_Viento.pyw desde esta carpeta)
Get-CimInstance Win32_Process -Filter "Name='pythonw.exe' OR Name='python.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -like "*MDOC_Viento.pyw*" } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }

Remove-Item (Join-Path ([Environment]::GetFolderPath('Desktop')) "$Nombre.lnk") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) $Nombre) -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $Clave -Recurse -Force -ErrorAction SilentlyContinue

# la carpeta se borra unos segundos después, cuando este script ya terminó
if ($Destino -and (Test-Path (Join-Path $Destino 'MDOC_Viento.pyw'))) {
    Start-Process -FilePath "$env:SystemRoot\System32\cmd.exe" -WindowStyle Hidden -WorkingDirectory $env:TEMP `
        -ArgumentList "/c ping -n 4 127.0.0.1 >nul & rmdir /s /q `"$Destino`""
}
[System.Windows.Forms.MessageBox]::Show("$Nombre se desinstaló.", "Desinstalar $Nombre", 'OK', 'Information') | Out-Null
