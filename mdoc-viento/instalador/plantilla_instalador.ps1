# Instalador de MDOC Viento 2020 (Windows 10/11, sin permisos de administrador).
# Este texto lo ejecuta PowerShell desde el archivo .bat; el programa va comprimido al final del .bat.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$Version   = '{{VERSION}}'
$Nombre    = 'MDOC Viento 2020'
$Destino   = Join-Path $env:LOCALAPPDATA 'Programs\MDOC Viento 2020'
$ClaveDes  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MDOCViento2020'
$PyUrl     = 'https://www.python.org/ftp/python/3.12.10/python-3.12.10-amd64.exe'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Paso($t)  { Write-Host ''; Write-Host "  > $t" -ForegroundColor Cyan }
function Bien($t)  { Write-Host "    $t" -ForegroundColor Green }
function Aviso($t) { Write-Host "    $t" -ForegroundColor Yellow }
function Mensaje($t, $botones = 'OK', $icono = 'Information') {
    [System.Windows.Forms.MessageBox]::Show($t, "Instalador de $Nombre $Version", $botones, $icono)
}

function Buscar-Python {
    # Devuelve la ruta de python.exe 3.10 o posterior, o $null
    $q = "import sys;print('%d.%d|%s'%(sys.version_info[0],sys.version_info[1],sys.executable))"
    $cands = @()
    foreach ($c in 'py', 'python') {
        $g = Get-Command $c -ErrorAction SilentlyContinue
        if ($g -and $g.Source -notlike '*\WindowsApps\*') { $cands += $g.Source }   # el alias de la Tienda no sirve
    }
    $cands += Get-ChildItem -Path "$env:LOCALAPPDATA\Programs\Python\Python3*\python.exe",
                                  "$env:ProgramFiles\Python3*\python.exe" -ErrorAction SilentlyContinue |
              Sort-Object FullName -Descending | ForEach-Object { $_.FullName }
    foreach ($p in $cands) {
        try {
            if ((Split-Path $p -Leaf) -ieq 'py.exe') { $out = & $p -3 -c $q 2>$null } else { $out = & $p -c $q 2>$null }
            if ($LASTEXITCODE -eq 0 -and $out) {
                $v, $exe = ("$out".Trim()) -split '\|', 2
                $ma, $mi = $v -split '\.'
                if ([int]$ma -eq 3 -and [int]$mi -ge 10 -and (Test-Path $exe)) { return $exe }
            }
        } catch { }
    }
    return $null
}

function Instalar-Python {
    Paso 'Instalando Python 3.12 (solo para tu usuario)...'
    $tmp = Join-Path $env:TEMP 'python-3.12.10-amd64.exe'
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Aviso 'Descargando de python.org (unos 25 MB)...'
        Invoke-WebRequest -Uri $PyUrl -OutFile $tmp -UseBasicParsing
        $p = Start-Process -FilePath $tmp -Wait -PassThru -ArgumentList '/quiet', 'InstallAllUsers=0', 'PrependPath=1',
             'Include_launcher=1', 'InstallLauncherAllUsers=0', 'Include_test=0', 'Shortcuts=0'
        Remove-Item $tmp -ErrorAction SilentlyContinue
        if ($p.ExitCode -ne 0) { throw "el instalador de Python terminó con código $($p.ExitCode)" }
    } catch {
        Aviso "No se pudo con la descarga directa: $($_.Exception.Message)"
        if (Get-Command winget -ErrorAction SilentlyContinue) {
            Aviso 'Probando con winget...'
            $ErrorActionPreference = 'Continue'
            winget install -e --id Python.Python.3.12 --scope user --silent --accept-package-agreements --accept-source-agreements | Out-Host
            $ErrorActionPreference = 'Stop'
        }
    }
    return Buscar-Python
}

function Acceso($lnk, $exe, $argumentos, $dir, $ico, $desc) {
    $sh = New-Object -ComObject WScript.Shell
    $s = $sh.CreateShortcut($lnk)
    $s.TargetPath = $exe; $s.Arguments = $argumentos; $s.WorkingDirectory = $dir
    $s.IconLocation = "$ico,0"; $s.Description = $desc
    $s.Save()
}

try {
    $Host.UI.RawUI.WindowTitle = "Instalador de $Nombre $Version"
    Write-Host ''
    Write-Host "  ==========================================================" -ForegroundColor White
    Write-Host "     $Nombre $Version  -  cargas de viento CFE MDOC 2020" -ForegroundColor White
    Write-Host "  ==========================================================" -ForegroundColor White
    Write-Host "  Se instalará en: $Destino"

    $r = Mensaje ("Se instalará $Nombre $Version en:`n$Destino`n`n" +
                  "Se crearán accesos directos en el Escritorio y en el menú Inicio.`n" +
                  "No se necesitan permisos de administrador.`n`n¿Continuar?") 'YesNo' 'Question'
    if ($r -ne 'Yes') { Write-Host '  Instalación cancelada.'; exit 0 }

    # 1. Python
    Paso 'Buscando Python 3.10 o posterior...'
    $py = Buscar-Python
    if ($py) { Bien "Encontrado: $py" }
    else {
        $r = Mensaje ("El programa necesita Python 3.10 o posterior y no se encontró en este equipo.`n`n" +
                      "¿Descargarlo e instalarlo ahora desde python.org? (se necesita internet)") 'YesNo' 'Question'
        if ($r -eq 'Yes') { $py = Instalar-Python }
        if (-not $py) {
            Mensaje ("No hay Python instalado.`n`nInstálalo desde https://www.python.org/downloads/ " +
                     "(marca «Add python.exe to PATH») y vuelve a abrir este instalador.") 'OK' 'Warning' | Out-Null
            exit 2
        }
        Bien "Python instalado: $py"
    }
    $pyw = Join-Path (Split-Path $py) 'pythonw.exe'
    if (-not (Test-Path $pyw)) { $pyw = $py }

    # 2. Archivos del programa
    Paso 'Copiando los archivos del programa...'
    $txt = [IO.File]::ReadAllText($env:MDOC_INST)
    $marca = '#__DATOS_' + 'ZIP__'
    $i = $txt.IndexOf($marca)
    if ($i -lt 0) { throw 'El instalador está incompleto (no se encontraron los datos del programa). Descárgalo de nuevo.' }
    $bytes = [Convert]::FromBase64String($txt.Substring($i + $marca.Length))
    $zip = Join-Path $env:TEMP "mdoc_viento_$([guid]::NewGuid().ToString('N')).zip"
    [IO.File]::WriteAllBytes($zip, $bytes)
    $tmpDir = $zip + '_x'
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $tmpDir)
    if (Test-Path $Destino) {
        # actualización: se reemplazan los archivos del programa (los proyectos están en Documentos y no se tocan)
        Get-ChildItem $Destino -Force | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    } else { New-Item -ItemType Directory -Path $Destino -Force | Out-Null }
    Copy-Item -Path (Join-Path $tmpDir '*') -Destination $Destino -Recurse -Force
    Remove-Item $zip, $tmpDir -Recurse -Force -ErrorAction SilentlyContinue
    Get-ChildItem $Destino -Recurse -File | Unblock-File -ErrorAction SilentlyContinue
    Bien 'Listo.'

    # 3. comtypes (solo para enviar cargas a SAP2000 / ETABS)
    Paso 'Instalando comtypes (conexión con SAP2000 / ETABS)...'
    $okPip = $false
    try {
        $ErrorActionPreference = 'Continue'     # los avisos de pip van a stderr y no deben detener la instalación
        & $py -m pip install --disable-pip-version-check -q comtypes 2>&1 | Out-Null
        $okPip = ($LASTEXITCODE -eq 0)
    } catch { } finally { $ErrorActionPreference = 'Stop' }
    if ($okPip) { Bien 'Listo.' }
    else { Aviso 'No se pudo instalar comtypes (¿sin internet?). El programa funciona; solo el envío a SAP2000/ETABS lo necesita: py -m pip install comtypes' }

    # 4. Accesos directos
    Paso 'Creando accesos directos...'
    $ico = Join-Path $Destino 'icono.ico'
    $pyArg = '"' + (Join-Path $Destino 'MDOC_Viento.pyw') + '"'
    $desc = 'MDOC Viento 2020 - cargas de viento CFE'
    $escritorio = [Environment]::GetFolderPath('Desktop')
    Acceso (Join-Path $escritorio "$Nombre.lnk") $pyw $pyArg $Destino $ico $desc
    $menu = Join-Path ([Environment]::GetFolderPath('Programs')) $Nombre
    New-Item -ItemType Directory -Path $menu -Force | Out-Null
    Acceso (Join-Path $menu "$Nombre.lnk") $pyw $pyArg $Destino $ico $desc
    $ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $desArg = '-NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $Destino 'Desinstalar.ps1') + '"'
    Acceso (Join-Path $menu "Desinstalar $Nombre.lnk") $ps $desArg $Destino $ico "Desinstalar $Nombre"
    Bien 'Escritorio y menú Inicio.'

    # 5. Registro en «Aplicaciones instaladas» (para desinstalar desde Configuración)
    Paso 'Registrando el programa en Windows...'
    New-Item -Path $ClaveDes -Force | Out-Null
    $kb = [int]((Get-ChildItem $Destino -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
    $vals = @{ DisplayName = $Nombre; DisplayVersion = $Version; Publisher = 'MDOC Viento 2020';
               DisplayIcon = $ico; InstallLocation = $Destino; UninstallString = "`"$ps`" $desArg";
               Comments = 'Cargas de viento según CFE MDOC Diseño por Viento 2020';
               InstallDate = (Get-Date -Format 'yyyyMMdd') }
    foreach ($k in $vals.Keys) { New-ItemProperty -Path $ClaveDes -Name $k -Value $vals[$k] -PropertyType String -Force | Out-Null }
    foreach ($k in 'NoModify', 'NoRepair') { New-ItemProperty -Path $ClaveDes -Name $k -Value 1 -PropertyType DWord -Force | Out-Null }
    New-ItemProperty -Path $ClaveDes -Name EstimatedSize -Value $kb -PropertyType DWord -Force | Out-Null
    Bien 'Listo.'

    Write-Host ''
    Write-Host "  $Nombre $Version quedó instalado." -ForegroundColor Green
    $r = Mensaje ("$Nombre $Version quedó instalado.`n`nÁbrelo con el icono del Escritorio o desde el menú Inicio.`n" +
                  "Para quitarlo: Configuración > Aplicaciones > $Nombre > Desinstalar.`n`n¿Abrir el programa ahora?") 'YesNo' 'Information'
    if ($r -eq 'Yes') { Start-Process -FilePath $pyw -ArgumentList $pyArg -WorkingDirectory $Destino }
    exit 0
} catch {
    Write-Host ''
    Write-Host "  ERROR: $($_.Exception.Message)" -ForegroundColor Red
    Mensaje ("No se pudo completar la instalación:`n`n$($_.Exception.Message)") 'OK' 'Error' | Out-Null
    exit 3
}
