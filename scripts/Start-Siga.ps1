param([switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$appFolder = Join-Path $projectRoot 'Aplicacion'
$appExecutable = Join-Path $appFolder 'Siga.Web.exe'
$localFolder = Join-Path $projectRoot '.local'
$address = 'http://127.0.0.1:5186'

function Test-Siga {
    try {
        $response = Invoke-WebRequest -Uri "$address/Account/Login" -UseBasicParsing -TimeoutSec 2
        return $response.StatusCode -eq 200 -and $response.Content.Contains('Ingresar a SIGA')
    } catch { return $false }
}

if (Test-Siga) {
    if (-not $NoBrowser) { Start-Process $address }
    Write-Host 'SIGA ya esta abierta en esta computadora.'
    exit 0
}
if (-not (Test-Path -LiteralPath $appExecutable)) {
    throw 'No se encuentra la aplicacion compilada. Conserva la carpeta Aplicacion junto a este acceso.'
}
New-Item -ItemType Directory -Path $localFolder -Force | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Siga__DemoData = 'true'
$process = Start-Process -FilePath $appExecutable -WorkingDirectory $appFolder -WindowStyle Hidden -PassThru -ArgumentList @('--urls', $address, '--contentRoot', ('"' + $appFolder + '"')) -RedirectStandardOutput (Join-Path $localFolder 'siga.log') -RedirectStandardError (Join-Path $localFolder 'siga-errors.log')
@{ ProcessId = $process.Id; Executable = $appExecutable } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $localFolder 'process.json')
for ($attempt = 0; $attempt -lt 40; $attempt++) {
    if (Test-Siga) {
        if (-not $NoBrowser) { Start-Process $address }
        Write-Host 'SIGA esta lista.'
        exit 0
    }
    if ($process.HasExited) { throw 'SIGA no pudo iniciar. Revisa los archivos de la carpeta .local.' }
    Start-Sleep -Milliseconds 250
}
throw 'La aplicacion no respondio a tiempo. Revisa los archivos de la carpeta .local.'

