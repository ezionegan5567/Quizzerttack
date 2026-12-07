# =============================================================================
#  LAB 15 - Proxy de red mala
# =============================================================================
#  Levanta un proxy local que agrega latencia y pierde conexiones.
#  Si no hay Python instalado, descarga un Python portatil en la carpeta TEMP
#  (no modifica el PATH ni instala nada en el sistema).
#
#  Uso:
#    .\recursos\scripts\red-mala.ps1
#    .\recursos\scripts\red-mala.ps1 -Latencia 2000 -Perdida 0.3 -Puerto 8899
# =============================================================================

param(
    [int]$Latencia = 2000,
    [double]$Perdida = 0.3,
    [int]$Puerto = 8899
)

$ErrorActionPreference = "Stop"

$pyDir = Join-Path $env:TEMP "opencode\python-embed"
$py = Join-Path $pyDir "python.exe"

if (-not (Test-Path $py)) {
    Write-Host "No hay Python portatil. Descargando (solo a TEMP, sin instalar)..." -ForegroundColor Yellow
    New-Item -ItemType Directory -Force -Path $pyDir | Out-Null
    $zip = Join-Path $env:TEMP "python-embed-lab15.zip"
    Invoke-WebRequest -Uri "https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip" -OutFile $zip -UseBasicParsing
    Expand-Archive -Path $zip -DestinationPath $pyDir -Force
    Remove-Item $zip -Force
}

$script = Join-Path $PSScriptRoot "..\pruebas\red_mala.py"
if (-not (Test-Path $script)) {
    throw "No encuentro el proxy: $script"
}

Write-Host "Iniciando proxy en http://127.0.0.1:$Puerto (latencia=$Latencia ms, perdida=$([math]::Round($Perdida*100))%). Ctrl+C para detener." -ForegroundColor Cyan
& $py -u $script --latencia $Latencia --perdida $Perdida --port $Puerto
