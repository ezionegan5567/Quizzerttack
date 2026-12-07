# =============================================================================
#  LAB 15 - Paso 6 con proxy del sistema (latencia + perdida)
# =============================================================================
#  Este script hace todo por vos:
#    1. Levanta el proxy local red_mala.py.
#    2. Apunta el proxy del sistema (solo el usuario actual) a 127.0.0.1:8899.
#    3. Espera a que ejecutes el Paso 6 en Unity.
#    4. Restaura el proxy anterior y detiene el proxy local.
#
#  Uso:
#    .\recursos\scripts\paso6-con-proxy.ps1
#    .\recursos\scripts\paso6-con-proxy.ps1 -Latencia 2000 -Perdida 0.3
# =============================================================================

param(
    [int]$Latencia = 2000,
    [double]$Perdida = 0.3,
    [int]$Puerto = 8899
)

$ErrorActionPreference = "Stop"

$raiz = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$pyDir = Join-Path $env:TEMP "opencode\python-embed"
$py = Join-Path $pyDir "python.exe"

if (-not (Test-Path $py)) {
    Write-Host "No hay Python portatil. Descargando solo a TEMP (no instala nada)..." -ForegroundColor Yellow
    New-Item -ItemType Directory -Force -Path $pyDir | Out-Null
    $zip = Join-Path $env:TEMP "python-embed-lab15.zip"
    Invoke-WebRequest -Uri "https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip" -OutFile $zip -UseBasicParsing
    Expand-Archive -Path $zip -DestinationPath $pyDir -Force
    Remove-Item $zip -Force
}

$proxyScript = Join-Path $raiz "recursos\pruebas\red_mala.py"
if (-not (Test-Path $proxyScript)) {
    throw "No encuentro el proxy: $proxyScript"
}

$evidencias = Join-Path $raiz "recursos\evidencias"
New-Item -ItemType Directory -Force -Path $evidencias | Out-Null
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$log = Join-Path $evidencias "lab15-red-mala-$stamp.log"
$err = Join-Path $evidencias "lab15-red-mala-$stamp.err.log"

$reg = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings"
$antes = Get-ItemProperty -Path $reg
$prevEnable = $antes.ProxyEnable
$prevServer = $antes.ProxyServer
$prevOverride = $antes.ProxyOverride
$teniaServer = $null -ne $prevServer
$teniaOverride = $null -ne $prevOverride

function Update-WinInet {
    if (-not ("Lab15.WinInet" -as [type])) {
        Add-Type -Namespace Lab15 -Name WinInet -MemberDefinition @'
[DllImport("wininet.dll", SetLastError = true)]
public static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
'@
    }
    # 39 = INTERNET_OPTION_SETTINGS_CHANGED, 37 = INTERNET_OPTION_REFRESH
    [Lab15.WinInet]::InternetSetOption([IntPtr]::Zero, 39, [IntPtr]::Zero, 0) | Out-Null
    [Lab15.WinInet]::InternetSetOption([IntPtr]::Zero, 37, [IntPtr]::Zero, 0) | Out-Null
}

$proceso = $null
try {
    Write-Host "Iniciando proxy local..." -ForegroundColor Cyan
    $proceso = Start-Process -FilePath $py `
        -ArgumentList @("-u", $proxyScript, "--latencia", $Latencia, "--perdida", $Perdida, "--port", $Puerto) `
        -RedirectStandardOutput $log -RedirectStandardError $err -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 2

    if ($proceso.HasExited) {
        throw "El proxy se cerro al arrancar. Revisa $log y $err"
    }

    Set-ItemProperty -Path $reg -Name ProxyEnable -Value 1
    Set-ItemProperty -Path $reg -Name ProxyServer -Value "127.0.0.1:$Puerto"
    Set-ItemProperty -Path $reg -Name ProxyOverride -Value "localhost;127.0.0.1;<local>"
    Update-WinInet

    Write-Host ""
    Write-Host "Proxy del sistema activo: 127.0.0.1:$Puerto" -ForegroundColor Green
    Write-Host "Latencia: $Latencia ms | Perdida: $([math]::Round($Perdida * 100))%" -ForegroundColor Green
    Write-Host ""
    Write-Host "Ahora:" -ForegroundColor Yellow
    Write-Host "  1. Cerra Unity si estaba abierto."
    Write-Host "  2. Abri Unity y la escena 'pruebas de tareas'."
    Write-Host "  3. Dale Play y pulsa 'Paso 6 - Red mala'."
    Write-Host "  4. Espera a que termine: con latencia tarda bastante mas."
    Write-Host "  5. Captura la consola de Unity (se tienen que ver intentos > 1)."
    Write-Host "  6. Volve a esta ventana y presiona Enter para restaurar la red."
    Write-Host ""
    Read-Host "Enter para restaurar el proxy y detener el proxy local"
}
finally {
    try {
        Set-ItemProperty -Path $reg -Name ProxyEnable -Value $prevEnable
        if ($teniaServer) {
            Set-ItemProperty -Path $reg -Name ProxyServer -Value $prevServer
        } else {
            Remove-ItemProperty -Path $reg -Name ProxyServer -ErrorAction SilentlyContinue
        }
        if ($teniaOverride) {
            Set-ItemProperty -Path $reg -Name ProxyOverride -Value $prevOverride
        } else {
            Remove-ItemProperty -Path $reg -Name ProxyOverride -ErrorAction SilentlyContinue
        }
        Update-WinInet
        Write-Host ""
        Write-Host "Proxy del sistema restaurado." -ForegroundColor Green
    }
    catch {
        Write-Host ""
        Write-Host "No pude restaurar el proxy automaticamente: $($_.Exception.Message)" -ForegroundColor Red
        Write-Host "Revisa Configuracion > Red e Internet > Proxy." -ForegroundColor Red
    }

    if ($proceso -and -not $proceso.HasExited) {
        Stop-Process -Id $proceso.Id -Force -ErrorAction SilentlyContinue
    }

    Start-Sleep -Milliseconds 500
    $ok = 0
    $cortes = 0
    if (Test-Path $log) {
        $ok = @(Select-String -Path $log -Pattern "\[red_mala\] OK" -ErrorAction SilentlyContinue).Count
        $cortes = @(Select-String -Path $log -Pattern "\[red_mala\] CORTE" -ErrorAction SilentlyContinue).Count
    }

    Write-Host ""
    Write-Host "Peticiones que pasaron por el proxy: $ok | cortes simulados: $cortes" -ForegroundColor Cyan
    if ($ok -eq 0) {
        Write-Host "AVISO: Unity no paso por el proxy." -ForegroundColor Red
        Write-Host "Cerra Unity, volve a ejecutar este script y abri Unity DESPUES de activarlo." -ForegroundColor Red
    } else {
        Write-Host "Bien: el trafico paso por el proxy." -ForegroundColor Green
    }
    Write-Host "Log del proxy: $log"
    if (Test-Path $log) {
        Get-Content $log -Tail 12
    }
}
