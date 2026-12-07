# ============================================================================
# LAB 16 - PASO 6: inventario del sistema REALMENTE desplegado
# ============================================================================
# Lee (solo lectura) modulos de Cloud Code, endpoints, indices de Cloud Save,
# leaderboards, politicas de acceso y Remote Config de development y production.
# Compara las dos ambientes y marca la deriva (drift) entre lo desplegado y el
# codigo del repositorio.
#
# Ejemplo:
#   .\recursos\scripts\inventario-lab16.ps1
#   .\recursos\scripts\inventario-lab16.ps1 -Ambientes development,production

param(
    [string[]]$Ambientes = @("development", "production"),
    [string]$Proyecto = ""
)

$ErrorActionPreference = "Continue"
$Raiz = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$Ugs = Join-Path $Raiz "ugs\ugs.exe"
if (-not (Test-Path $Ugs)) { throw "No se encontro ugs.exe en $Ugs" }

if ([string]::IsNullOrWhiteSpace($Proyecto)) {
    $projectSettings = Join-Path $Raiz "ProjectSettings\ProjectSettings.asset"
    if (Test-Path $projectSettings) {
        $match = Select-String -Path $projectSettings -Pattern "^\s*cloudProjectId:\s*([0-9a-fA-F\-]{36})"
        if ($match) { $Proyecto = $match.Matches[0].Groups[1].Value }
    }
}
if ([string]::IsNullOrWhiteSpace($Proyecto)) { throw "Falta el ProjectId." }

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

function Invocar-UgsJson([string[]]$Argumentos) {
    $tmpErr = [System.IO.Path]::GetTempFileName()
    $crudo = & $Ugs @Argumentos 2>$tmpErr
    Remove-Item $tmpErr -ErrorAction SilentlyContinue
    $texto = Limpiar-Ansi (($crudo | Out-String).Trim())
    if ([string]::IsNullOrWhiteSpace($texto)) { return $null }
    try { return ($texto | ConvertFrom-Json) } catch { return $null }
}

function Ocultar-URLsFirmadas($Objeto) {
    if ($null -eq $Objeto) { return $null }
    if ($Objeto -is [System.Collections.IEnumerable] -and -not ($Objeto -is [string])) {
        foreach ($elemento in $Objeto) { Ocultar-URLsFirmadas $elemento | Out-Null }
        return $Objeto
    }
    if ($Objeto -is [pscustomobject]) {
        foreach ($propiedad in @($Objeto.PSObject.Properties)) {
            if ($propiedad.Name -match "SignedDownloadUrl|signedDownloadUrl") {
                $Objeto.($propiedad.Name) = "<oculto: URL firmada temporal>"
            } elseif ($propiedad.Value -is [pscustomobject] -or ($propiedad.Value -is [System.Collections.IEnumerable] -and -not ($propiedad.Value -is [string]))) {
                Ocultar-URLsFirmadas $propiedad.Value | Out-Null
            }
        }
    }
    return $Objeto
}

function Nombres-Endpoints($Modulo) {
    if ($null -eq $Modulo.Endpoints) { return @() }
    return @($Modulo.Endpoints.PSObject.Properties.Name | Sort-Object)
}

$Inventario = [ordered]@{
    paso          = 6
    ambito        = "Inventario del sistema desplegado"
    fechaUtc      = (Get-Date).ToUniversalTime().ToString("o")
    proyecto      = $Proyecto
    ambientes     = @()
    comparacion   = @()
    llavesCloudSave = @(
        @{ llave = "saldos"; clase = "protected"; uso = "monedas del jugador" },
        @{ llave = "inventario"; clase = "protected"; uso = "heroes y objetos" },
        @{ llave = "operaciones"; clase = "protected"; uso = "idempotencia (ultimos 20)" },
        @{ llave = "progreso"; clase = "protected"; uso = "trofeos y desbloqueos" },
        @{ llave = "perfil"; clase = "protected"; uso = "nivel y experiencia" },
        @{ llave = "ultimo_combate"; clase = "protected"; uso = "recibo del combate" },
        @{ llave = "control_estado"; clase = "protected"; uso = "version del inicializador" },
        @{ llave = "defensa"; clase = "public"; uso = "defensa PvP visible" },
        @{ llave = "nivel"; clase = "public"; uso = "indice de emparejamiento" },
        @{ llave = "trofeos"; clase = "default"; uso = "indice del ranking" }
    )
    llavesRemoteConfig = @("tabla_heroes", "rivales_npc", "progresion", "campana_evento", "bienvenida", "temporada")
}

foreach ($ambiente in $Ambientes) {
    Write-Host "=== Inventario de $ambiente ==="
    $item = [ordered]@{
        ambiente        = $ambiente
        modulos         = @()
        indices         = @()
        leaderboards    = @()
        politicaProyecto = @()
        politicaJugador = @()
        remoteConfig    = @()
        remoteConfigEntradas = @()
        errores         = @()
    }

    $modulos = Invocar-UgsJson @("cc", "modules", "list", "-p", $Proyecto, "-e", $ambiente, "-j")
    if ($null -eq $modulos) {
        $item.errores += "No se pudo listar los modulos."
    } else {
        foreach ($modulo in @($modulos)) {
            $detalle = Invocar-UgsJson @("cc", "modules", "get", $modulo.Name, "-p", $Proyecto, "-e", $ambiente, "-j")
            if ($null -eq $detalle) {
                $item.modulos += [pscustomobject]@{
                    nombre = $modulo.Name; modificado = $modulo.DateModified; endpoints = @(); error = "sin detalle"
                }
                continue
            }
            $detalle = Ocultar-URLsFirmadas $detalle
            $endpoints = Nombres-Endpoints $detalle
            $item.modulos += [pscustomobject]@{
                nombre      = $detalle.Name
                modificado  = $detalle.DateModified
                creado      = $detalle.DateCreated
                lenguaje    = $detalle.Language
                endpointCount = $endpoints.Count
                endpoints   = $endpoints
            }
            Write-Host ("  modulo {0}: {1} endpoints, modificado {2}" -f $detalle.Name, $endpoints.Count, $detalle.DateModified)
        }
    }

    $indices = Invocar-UgsJson @("cloud-save", "data", "index", "list", "-p", $Proyecto, "-e", $ambiente, "-j")
    if ($null -ne $indices) {
        foreach ($indice in @($indices.IndexIds)) {
            $item.indices += [pscustomobject]@{
                id = $indice.Id; estado = $indice.Status; entidad = $indice.EntityType
                clase = $indice.AccessClass
                campos = (@($indice.Fields | ForEach-Object { "$($_.Key) asc=$($_.Ascending)" }) -join ", ")
            }
        }
    } else { $item.errores += "No se pudieron listar los indices de Cloud Save." }

    $leaderboards = Invocar-UgsJson @("lb", "list", "-p", $Proyecto, "-e", $ambiente, "-j")
    if ($null -ne $leaderboards) {
        foreach ($lb in @($leaderboards.Leaderboards)) {
            $item.leaderboards += [pscustomobject]@{ id = $lb.Id; nombre = $lb.Name }
        }
    } else { $item.errores += "No se pudieron listar las leaderboards." }

    $politica = Invocar-UgsJson @("access", "project-policy", "list", "-p", $Proyecto, "-e", $ambiente, "-j")
    if ($null -ne $politica) {
        foreach ($sentencia in @($politica.Policy.statements)) {
            $item.politicaProyecto += [pscustomobject]@{
                sid = $sentencia.Sid; efecto = $sentencia.Effect; principal = $sentencia.Principal
                acciones = (@($sentencia.Action) -join ","); recurso = $sentencia.Resource
            }
        }
    } else { $item.errores += "No se pudo leer la politica del proyecto." }

    $politicaJugador = Invocar-UgsJson @("access", "player-policy", "list", "-p", $Proyecto, "-e", $ambiente, "-j")
    if ($null -ne $politicaJugador) {
        foreach ($p in @($politicaJugador.Results)) {
            $item.politicaJugador += [pscustomobject]@{ jugador = $p.PlayerId; sentencias = @($p.Statements).Count }
        }
    }

    $dirRC = Join-Path $Salida "rc-$ambiente"
    New-Item -ItemType Directory -Force -Path $dirRC | Out-Null
    $rc = Invocar-UgsJson @("rc", "export", $dirRC, "remote-config-$ambiente.rczip", "-p", $Proyecto, "-e", $ambiente, "-j")
    if (Test-Path $dirRC) {
        $item.remoteConfig = @(Get-ChildItem $dirRC -File | Select-Object -ExpandProperty Name)
        $rczip = Join-Path $dirRC "remote-config-$ambiente.rczip"
        if (Test-Path $rczip) {
            try {
                Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction SilentlyContinue
                $zip = [System.IO.Compression.ZipFile]::OpenRead($rczip)
                $item.remoteConfigEntradas = @($zip.Entries | ForEach-Object { $_.FullName })
                $zip.Dispose()
            } catch { }
        }
    }
    if ($null -eq $rc) { $item.errores += "Remote Config no se pudo exportar (401: el CLI de Hub no tiene permiso de Remote Config Admin); las llaves se toman del codigo." }

    $Inventario.ambientes += $item
}

# --------------------------------------------------------------------------
# Comparacion development vs production
# --------------------------------------------------------------------------
if ($Inventario.ambientes.Count -ge 2) {
    $dev = $Inventario.ambientes | Where-Object { $_.ambiente -eq "development" } | Select-Object -First 1
    $prod = $Inventario.ambientes | Where-Object { $_.ambiente -eq "production" } | Select-Object -First 1
    if ($null -ne $dev -and $null -ne $prod) {
        foreach ($moduloDev in $dev.modulos) {
            $moduloProd = $prod.modulos | Where-Object { $_.nombre -eq $moduloDev.nombre } | Select-Object -First 1
            if ($null -eq $moduloProd) {
                $Inventario.comparacion += [pscustomobject]@{
                    modulo = $moduloDev.nombre; estado = "solo en development"
                    modificadoDev = $moduloDev.modificado; modificadoProd = ""
                    endpointsDev = $moduloDev.endpointCount; endpointsProd = 0
                    faltanEnProduccion = (@($moduloDev.endpoints) -join ", ")
                }
                continue
            }
            $faltan = @($moduloDev.endpoints | Where-Object { $_ -notin $moduloProd.endpoints })
            $sobran = @($moduloProd.endpoints | Where-Object { $_ -notin $moduloDev.endpoints })
            $Inventario.comparacion += [pscustomobject]@{
                modulo = $moduloDev.nombre
                estado = if ($faltan.Count -eq 0 -and $sobran.Count -eq 0) { "iguales" } else { "deriva" }
                modificadoDev = $moduloDev.modificado
                modificadoProd = $moduloProd.modificado
                endpointsDev = $moduloDev.endpointCount
                endpointsProd = $moduloProd.endpointCount
                faltanEnProduccion = (@($faltan) -join ", ")
                soloEnProduccion = (@($sobran) -join ", ")
            }
        }
    }
}

$RutaJSON = Join-Path $Salida "inventario-sistema-$Sello.json"
Escribir-UTF8 $RutaJSON ($Inventario | ConvertTo-Json -Depth 12)

$Lineas = New-Object System.Collections.ArrayList
[void]$Lineas.Add("PASO 6 - INVENTARIO DEL SISTEMA DESPLEGADO")
[void]$Lineas.Add("Proyecto: $Proyecto")
[void]$Lineas.Add("Fecha UTC: $($Inventario.fechaUtc)")
foreach ($ambiente in $Inventario.ambientes) {
    [void]$Lineas.Add("")
    [void]$Lineas.Add("AMBIENTE: $($ambiente.ambiente)")
    [void]$Lineas.Add("  Modulos de Cloud Code:")
    foreach ($m in $ambiente.modulos) {
        [void]$Lineas.Add(("    - {0}: {1} endpoints | modificado {2}" -f $m.nombre, $m.endpointCount, $m.modificado))
        [void]$Lineas.Add(("      {0}" -f (($m.endpoints) -join ", ")))
    }
    [void]$Lineas.Add("  Indices de Cloud Save:")
    foreach ($i in $ambiente.indices) {
        [void]$Lineas.Add(("    - {0} ({1}, {2}): {3}" -f $i.id, $i.clase, $i.estado, $i.campos))
    }
    [void]$Lineas.Add("  Leaderboards:")
    foreach ($lb in $ambiente.leaderboards) { [void]$Lineas.Add(("    - {0}: {1}" -f $lb.id, $lb.nombre)) }
    [void]$Lineas.Add("  Politica del proyecto:")
    if ($ambiente.politicaProyecto.Count -eq 0) { [void]$Lineas.Add("    - (sin sentencias)") }
    foreach ($p in $ambiente.politicaProyecto) {
        [void]$Lineas.Add(("    - {0}: {1} {2} sobre {3}" -f $p.sid, $p.efecto, $p.principal, $p.recurso))
    }
    [void]$Lineas.Add("  Politicas por jugador: $($ambiente.politicaJugador.Count)")
    [void]$Lineas.Add("  Remote Config exportado: $($ambiente.remoteConfig -join ', ')")
    if ($ambiente.remoteConfigEntradas.Count -gt 0) {
        [void]$Lineas.Add("    entradas del .rczip: $(($ambiente.remoteConfigEntradas) -join ', ')")
    }
    foreach ($e in $ambiente.errores) { [void]$Lineas.Add("  AVISO: $e") }
}

if ($Inventario.comparacion.Count -gt 0) {
    [void]$Lineas.Add("")
    [void]$Lineas.Add("COMPARACION DEVELOPMENT vs PRODUCTION")
    foreach ($c in $Inventario.comparacion) {
        [void]$Lineas.Add(("  {0}: {1} | dev {2} ({3} endpoints) | prod {4} ({5} endpoints)" -f `
            $c.modulo, $c.estado, $c.modificadoDev, $c.endpointsDev, $c.modificadoProd, $c.endpointsProd))
        if (-not [string]::IsNullOrWhiteSpace($c.faltanEnProduccion)) {
            [void]$Lineas.Add("    faltan en produccion: $($c.faltanEnProduccion)")
        }
        if ($c.PSObject.Properties.Name -contains "soloEnProduccion" -and -not [string]::IsNullOrWhiteSpace($c.soloEnProduccion)) {
            [void]$Lineas.Add("    solo en produccion: $($c.soloEnProduccion)")
        }
    }
}

[void]$Lineas.Add("")
[void]$Lineas.Add("LLAVES DE CLOUD SAVE (segun el codigo)")
foreach ($k in $Inventario.llavesCloudSave) {
    [void]$Lineas.Add(("  - {0} [{1}]: {2}" -f $k.llave, $k.clase, $k.uso))
}
[void]$Lineas.Add("LLAVES DE REMOTE CONFIG (segun el codigo): $($Inventario.llavesRemoteConfig -join ', ')")
[void]$Lineas.Add("")
[void]$Lineas.Add("JSON: $(Split-Path $RutaJSON -Leaf)")
[void]$Lineas.Add("Nota: las URLs firmadas de descarga se ocultan a proposito (son credenciales temporales).")

$RutaTXT = Join-Path $Salida "inventario-sistema-$Sello.txt"
Escribir-UTF8 $RutaTXT ($Lineas -join "`r`n")

Write-Host ""
Write-Host "RESULTADO: inventario guardado."
foreach ($c in $Inventario.comparacion) {
    Write-Host ("  {0}: {1} (dev {2} endpoints, prod {3} endpoints)" -f $c.modulo, $c.estado, $c.endpointsDev, $c.endpointsProd)
}
Write-Host "TXT:  $RutaTXT"
Write-Host "JSON: $RutaJSON"
