# =============================================================================
#  LAB 15 - Empaquetar la entrega
# =============================================================================
#  Uso:
#    .\recursos\scripts\empaquetar-lab15.ps1
#
#  Incluye el informe, las pruebas, los scripts del bot/proxy, los logs de
#  evidencia y las capturas que haya en recursos\evidencias\capturas.
# =============================================================================

param(
    [string]$Salida = ""
)

$ErrorActionPreference = "Stop"
$raiz = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$evidencias = Join-Path $raiz "recursos\evidencias"
$capturas = Join-Path $evidencias "capturas"
$informe = Join-Path $raiz "docs\LAB15.md"

if (-not (Test-Path $informe)) {
    throw "No existe el informe: $informe"
}

if ([string]::IsNullOrWhiteSpace($Salida)) {
    $Salida = Join-Path $evidencias "AlexanderVillena_Lab15.zip"
}

$temp = Join-Path $env:TEMP ("lab15-zip-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $temp | Out-Null

function Copiar-SiExiste($origen, $destino) {
    if (Test-Path $origen) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destino) | Out-Null
        Copy-Item $origen $destino -Recurse -Force
    }
}

# 1. Informe
New-Item -ItemType Directory -Force -Path (Join-Path $temp "informe") | Out-Null
Copy-Item $informe (Join-Path $temp "informe\LAB15.md") -Force

# 2. Pruebas locales
$pruebas = Join-Path $raiz "Tienda.Pruebas"
if (Test-Path $pruebas) {
    New-Item -ItemType Directory -Force -Path (Join-Path $temp "pruebas-locales") | Out-Null
    Get-ChildItem $pruebas -File | Where-Object { $_.Extension -in ".cs", ".csproj" } |
        Copy-Item -Destination (Join-Path $temp "pruebas-locales") -Force
}

# 3. Scripts del laboratorio
$scripts = Join-Path $raiz "recursos\pruebas"
if (Test-Path $scripts) {
    New-Item -ItemType Directory -Force -Path (Join-Path $temp "scripts-pruebas") | Out-Null
    Get-ChildItem $scripts -File | Copy-Item -Destination (Join-Path $temp "scripts-pruebas") -Force
    Copiar-SiExiste (Join-Path $raiz "recursos\scripts\red-mala.ps1") (Join-Path $temp "scripts-pruebas\red-mala.ps1")
    Copiar-SiExiste (Join-Path $raiz "recursos\scripts\paso6-con-proxy.ps1") (Join-Path $temp "scripts-pruebas\paso6-con-proxy.ps1")
    Copiar-SiExiste (Join-Path $raiz "recursos\scripts\empaquetar-lab15.ps1") (Join-Path $temp "scripts-pruebas\empaquetar-lab15.ps1")
}

# 4. Logs de evidencia del Lab 15
if (Test-Path $evidencias) {
    New-Item -ItemType Directory -Force -Path (Join-Path $temp "evidencias") | Out-Null
    Get-ChildItem $evidencias -File -Filter "lab15-*.log" |
        Copy-Item -Destination (Join-Path $temp "evidencias") -Force
}

# 5. Capturas (si ya existen)
if (Test-Path $capturas) {
    New-Item -ItemType Directory -Force -Path (Join-Path $temp "capturas") | Out-Null
    Get-ChildItem $capturas -File | Copy-Item -Destination (Join-Path $temp "capturas") -Force
}

# Crear el ZIP
if (Test-Path $Salida) { Remove-Item $Salida -Force }
Compress-Archive -Path (Join-Path $temp "*") -DestinationPath $Salida -Force
Remove-Item $temp -Recurse -Force

$zip = Get-Item $Salida
Write-Host "ZIP creado: $($zip.FullName)" -ForegroundColor Green
Write-Host ("Tamano: {0:N0} bytes" -f $zip.Length) -ForegroundColor Green
Write-Host "Contenido:" -ForegroundColor Cyan
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::OpenRead($zip.FullName).Entries |
    Select-Object -ExpandProperty FullName | Sort-Object
