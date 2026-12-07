# ============================================================================
# LAB 16 - PASO 1: exportar y clasificar los logs de Cloud Code (Observability)
# ============================================================================
# No hay boton de "exportar" en el Dashboard: este script usa el CLI oficial
# (ugs observability logs list), pagina de 100 en 100 y guarda JSON + TXT + CSV.
#
# Ejemplos:
#   .\recursos\scripts\exportar-logs-lab16.ps1
#   .\recursos\scripts\exportar-logs-lab16.ps1 -Ambiente production
#   .\recursos\scripts\exportar-logs-lab16.ps1 -Desde 2026-09-17T00:00:00Z -Hasta 2026-09-29T23:59:59Z
#
# Solo LEE: no cambia backend, configuracion ni produccion.

param(
    [string]$Ambiente = "development",
    [string]$Desde = "now-30d",
    [string]$Hasta = "now",
    [string]$Proyecto = "",
    [int]$MaxPaginas = 80
)

$ErrorActionPreference = "Continue"
$Raiz = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$Ugs = Join-Path $Raiz "ugs\ugs.exe"
if (-not (Test-Path $Ugs)) {
    throw "No se encontro ugs.exe en $Ugs"
}

if ([string]::IsNullOrWhiteSpace($Proyecto)) {
    $projectSettings = Join-Path $Raiz "ProjectSettings\ProjectSettings.asset"
    if (Test-Path $projectSettings) {
        $match = Select-String -Path $projectSettings -Pattern "^\s*cloudProjectId:\s*([0-9a-fA-F\-]{36})"
        if ($match) { $Proyecto = $match.Matches[0].Groups[1].Value }
    }
}
if ([string]::IsNullOrWhiteSpace($Proyecto)) {
    throw "Falta el ProjectId: pasa -Proyecto o define UGS_PROJECT_ID."
}

$Salida = Join-Path $Raiz "recursos\evidencias\lab16"
New-Item -ItemType Directory -Force -Path $Salida | Out-Null
$Sello = Get-Date -Format "yyyyMMdd-HHmmss"
$Ansi = [char]27

function Escribir-UTF8([string]$Ruta, [string]$Texto) {
    [System.IO.File]::WriteAllText($Ruta, $Texto, (New-Object System.Text.UTF8Encoding($false)))
}

function Limpiar-Ansi([string]$Texto) {
    if ($null -eq $Texto) { return "" }
    return ($Texto -replace "$Ansi\[[0-9;]*[A-Za-z]", "")
}

function Normalizar-Firma([string]$Texto) {
    if ([string]::IsNullOrWhiteSpace($Texto)) { return "(vacio)" }
    $t = $Texto
    $t = $t -replace "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", "<guid>"
    $t = $t -replace "\b[0-9a-fA-F]{16,}\b", "<hex>"
    $t = $t -replace "\d+", "<n>"
    $t = $t -replace "\s+", " "
    if ($t.Length -gt 160) { $t = $t.Substring(0, 160) + "..." }
    return $t.Trim()
}

Write-Host "=== PASO 1 - EXPORTACION DE LOGS ($Ambiente) ==="
Write-Host "Proyecto: $Proyecto"
Write-Host "Rango:    $Desde -> $Hasta"
Write-Host "CLI:      $Ugs"
Write-Host ""

$Todos = New-Object System.Collections.ArrayList
$Offset = 0
$Pagina = 0
$ErrorPagina = ""
$TotalInformado = -1

do {
    $Pagina++
    $argumentos = @(
        "obs", "logs", "list",
        "--from", $Desde,
        "--to", $Hasta,
        "--limit", "100",
        "--offset", "$Offset",
        "-p", $Proyecto,
        "-e", $Ambiente,
        "-j"
    )

    $tmpErr = [System.IO.Path]::GetTempFileName()
    $crudo = & $Ugs @argumentos 2>$tmpErr
    $codigo = $LASTEXITCODE
    Remove-Item $tmpErr -ErrorAction SilentlyContinue
    $texto = Limpiar-Ansi (($crudo | Out-String).Trim())
    if ([string]::IsNullOrWhiteSpace($texto)) {
        $ErrorPagina = "El CLI no devolvio datos en la pagina $Pagina (codigo $codigo)."
        break
    }

    try {
        $json = $texto | ConvertFrom-Json
    }
    catch {
        $ErrorPagina = "No se pudo interpretar el JSON de la pagina $Pagina (codigo $codigo): $($_.Exception.Message)"
        break
    }

    if ($null -ne $json.Total) { $TotalInformado = [int]$json.Total }
    $items = @($json.Results)
    foreach ($item in $items) { [void]$Todos.Add($item) }
    Write-Host ("  pagina {0}: {1} registro(s), acumulado {2}" -f $Pagina, $items.Count, $Todos.Count)

    $Offset += $items.Count
    if ($items.Count -lt 100) { break }
}
while ($Pagina -lt $MaxPaginas)

# --------------------------------------------------------------------------
# Clasificacion
# --------------------------------------------------------------------------
$Registros = @()
foreach ($item in $Todos) {
    $tipo = ""
    $mensaje = ""
    if ($null -ne $item.LogAttributes) {
        $tipo = [string]$item.LogAttributes.'exception.type'
        $mensaje = [string]$item.LogAttributes.'exception.message'
    }
    $firma = Normalizar-Firma ([string]$item.Body)
    if (-not [string]::IsNullOrWhiteSpace($tipo)) { $firma = "$firma | $tipo" }
    if (-not [string]::IsNullOrWhiteSpace($mensaje)) { $firma = "$firma | $(Normalizar-Firma $mensaje)" }

    $Registros += [pscustomobject]@{
        Timestamp        = [string]$item.Timestamp
        Severity         = [string]$item.SeverityText
        Body             = [string]$item.Body
        ExceptionType    = $tipo
        ExceptionMessage = $mensaje
        Firma            = $firma
    }
}

$PorSeveridad = @()
foreach ($grupo in ($Registros | Group-Object Severity | Sort-Object Count -Descending)) {
    $PorSeveridad += [pscustomobject]@{ severidad = $grupo.Name; cantidad = $grupo.Count }
}

$TopFirmas = @()
foreach ($grupo in ($Registros | Group-Object Firma | Sort-Object Count -Descending | Select-Object -First 12)) {
    $fechas = @($grupo.Group | ForEach-Object { $_.Timestamp } | Sort-Object)
    $TopFirmas += [pscustomobject]@{
        firma    = $grupo.Name
        cantidad = $grupo.Count
        primera  = $fechas[0]
        ultima   = $fechas[$fechas.Count - 1]
        ejemplo  = $grupo.Group[0].Body
    }
}

$Errores = @($Registros | Where-Object { $_.Severity -eq "ERROR" })

$Resumen = [pscustomobject]@{
    paso          = 1
    ambito        = "Exportacion y clasificacion de logs de Cloud Code"
    ambiente      = $Ambiente
    proyecto      = $Proyecto
    desde         = $Desde
    hasta         = $Hasta
    fechaUtc      = (Get-Date).ToUniversalTime().ToString("o")
    paginas       = $Pagina
    totalInformado = $TotalInformado
    total         = $Registros.Count
    porSeveridad  = $PorSeveridad
    topFirmas     = $TopFirmas
    errores       = $Errores
    errorPagina   = $ErrorPagina
}

$RutaJSON = Join-Path $Salida "resumen-logs-$Ambiente-$Sello.json"
Escribir-UTF8 $RutaJSON ($Resumen | ConvertTo-Json -Depth 12)

$RutaCrudo = Join-Path $Salida "logs-$Ambiente-$Sello.json"
if ($Todos.Count -eq 0) {
    Escribir-UTF8 $RutaCrudo "[]"
} else {
    Escribir-UTF8 $RutaCrudo ($Todos | ConvertTo-Json -Depth 12)
}

$RutaCSV = Join-Path $Salida "errores-$Ambiente-$Sello.csv"
if ($Errores.Count -gt 0) {
    $Errores | Export-Csv -Path $RutaCSV -NoTypeInformation -Encoding UTF8
}

$Lineas = New-Object System.Collections.ArrayList
[void]$Lineas.Add("PASO 1 - EXPORTACION Y CLASIFICACION DE LOGS DE CLOUD CODE")
[void]$Lineas.Add("Ambiente: $Ambiente | Proyecto: $Proyecto")
[void]$Lineas.Add("Rango: $Desde -> $Hasta")
[void]$Lineas.Add("Fecha UTC: $($Resumen.fechaUtc)")
[void]$Lineas.Add("Paginas leidas: $Pagina | Registros: $($Registros.Count) | Total informado por el servicio: $TotalInformado")
[void]$Lineas.Add("")
[void]$Lineas.Add("POR SEVERIDAD")
foreach ($s in $PorSeveridad) { [void]$Lineas.Add(("  {0,-8} {1}" -f $s.severidad, $s.cantidad)) }
[void]$Lineas.Add("")
[void]$Lineas.Add("TOP FIRMAS (errores recurrentes)")
if ($TopFirmas.Count -eq 0) {
    [void]$Lineas.Add("  (sin registros en el rango)")
} else {
    foreach ($f in $TopFirmas) {
        [void]$Lineas.Add(("  {0,3}x  {1}" -f $f.cantidad, $f.firma))
        [void]$Lineas.Add("        primera: $($f.primera) | ultima: $($f.ultima)")
    }
}
[void]$Lineas.Add("")
[void]$Lineas.Add("ERRORES ($($Errores.Count))")
foreach ($e in $Errores) {
    [void]$Lineas.Add("  $($e.Timestamp) | $($e.ExceptionType) | $($e.ExceptionMessage)")
    [void]$Lineas.Add("    $($e.Body)")
}
if ($Errores.Count -eq 0) { [void]$Lineas.Add("  (ninguno)") }
if (-not [string]::IsNullOrWhiteSpace($ErrorPagina)) {
    [void]$Lineas.Add("")
    [void]$Lineas.Add("AVISO: $ErrorPagina")
}
[void]$Lineas.Add("")
[void]$Lineas.Add("JSON resumen: $(Split-Path $RutaJSON -Leaf)")
[void]$Lineas.Add("JSON crudo:   $(Split-Path $RutaCrudo -Leaf)")
if ($Errores.Count -gt 0) { [void]$Lineas.Add("CSV errores:  $(Split-Path $RutaCSV -Leaf)") }

$RutaTXT = Join-Path $Salida "resumen-logs-$Ambiente-$Sello.txt"
Escribir-UTF8 $RutaTXT ($Lineas -join "`r`n")

Write-Host ""
if ($Registros.Count -eq 0) {
    Write-Host "RESULTADO: 0 registros en $Ambiente para el rango indicado."
    if ($Ambiente -eq "production") {
        Write-Host "Produccion no tiene trafico registrado en Observability: no hay nada que exportar."
    }
} else {
    Write-Host "RESULTADO: $($Registros.Count) registros | errores: $($Errores.Count)"
    Write-Host "Top firmas:"
    foreach ($f in ($TopFirmas | Select-Object -First 5)) {
        Write-Host ("  {0,3}x  {1}" -f $f.cantidad, $f.firma)
    }
}
if (-not [string]::IsNullOrWhiteSpace($ErrorPagina)) { Write-Host "AVISO: $ErrorPagina" }
Write-Host "TXT:  $RutaTXT"
Write-Host "JSON: $RutaJSON"
