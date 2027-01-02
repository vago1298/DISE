# ============================================================================
#  PYTHON EMBEBIDO PARA MDOC VIENTO
#
#  La pestana "Viento (CFE 2020)" de CadLink corre MDOC Viento, que es Python. Para que
#  funcione en cualquier PC sin instalar nada, el instalador lleva su propio Python en la
#  carpeta "python" junto a CadLink.exe. Este script la arma:
#
#    1. baja el Python "embeddable" oficial de python.org (un zip de ~10 MB);
#    2. lo descomprime en -Destino;
#    3. habilita Lib\site-packages en el archivo ._pth;
#    4. baja comtypes de PyPI (puro Python) a Lib\site-packages: es lo que usa MDOC para
#       mandar las cargas a SAP2000 / ETABS.
#
#  Lo llama 6-crear-instalador.bat. Si falla (sin internet), el instalador sale igual y la
#  pestana Viento usa el Python que tenga la PC.
# ============================================================================
param(
    [string]$Version = "3.12.8",
    [Parameter(Mandatory = $true)][string]$Destino
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$cache = Join-Path $env:TEMP "cadlink-python"
New-Item -ItemType Directory -Force -Path $cache | Out-Null

$zip = Join-Path $cache "python-$Version-embed-amd64.zip"
if (-not (Test-Path $zip)) {
    $url = "https://www.python.org/ftp/python/$Version/python-$Version-embed-amd64.zip"
    Write-Host "   Bajando $url"
    Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
}

if (Test-Path $Destino) { Remove-Item -Recurse -Force $Destino }
Expand-Archive -Path $zip -DestinationPath $Destino

# El ._pth limita sys.path a lo que dice; se agrega site-packages y se activa "import site".
$pth = Get-ChildItem -Path $Destino -Filter "python*._pth" | Select-Object -First 1
if ($null -eq $pth) { throw "No se encontro el archivo ._pth en el Python embebido." }
$lineas = Get-Content $pth.FullName | Where-Object { $_ -notmatch '^\s*#?\s*import site' }
$lineas += "Lib\site-packages"
$lineas += "import site"
Set-Content -Path $pth.FullName -Value $lineas -Encoding ASCII

$sitio = Join-Path $Destino "Lib\site-packages"
New-Item -ItemType Directory -Force -Path $sitio | Out-Null

# comtypes: la rueda "py3-none-any" de la ultima version, segun la API JSON de PyPI.
$info = Invoke-RestMethod -Uri "https://pypi.org/pypi/comtypes/json" -UseBasicParsing
$rueda = $info.urls | Where-Object { $_.packagetype -eq "bdist_wheel" -and $_.filename -like "*py3-none-any.whl" } | Select-Object -First 1
if ($null -eq $rueda) { throw "No se encontro la rueda de comtypes en PyPI." }
$whl = Join-Path $cache $rueda.filename
if (-not (Test-Path $whl)) {
    Write-Host "   Bajando $($rueda.filename)"
    Invoke-WebRequest -Uri $rueda.url -OutFile $whl -UseBasicParsing
}
# Una rueda es un zip: se descomprime tal cual en site-packages.
$tmp = Join-Path $cache "comtypes.zip"
Copy-Item $whl $tmp -Force
Expand-Archive -Path $tmp -DestinationPath $sitio -Force

& (Join-Path $Destino "python.exe") -c "import sys, comtypes; print('   Python', sys.version.split()[0], '+ comtypes', comtypes.__version__)"
if ($LASTEXITCODE -ne 0) { throw "El Python embebido no arranco." }
