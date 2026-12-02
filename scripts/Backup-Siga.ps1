$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$folder=Join-Path $projectRoot 'Respaldos'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$target=Join-Path $folder ('SIGA-'+(Get-Date -Format 'yyyy-MM-dd-HHmmss')+'.zip')
$appFolder=Join-Path $projectRoot 'Aplicacion'
Push-Location -LiteralPath $appFolder
try {
    & (Join-Path $appFolder 'Siga.Web.exe') --respaldo $target --contentRoot $appFolder
    if($LASTEXITCODE -ne 0){throw 'No se pudo crear o verificar el respaldo.'}
    Write-Host ('Respaldo guardado en: '+$target)
} finally {Pop-Location}
