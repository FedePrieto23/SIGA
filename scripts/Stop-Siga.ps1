$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$record = Join-Path $projectRoot '.local/process.json'
if (-not (Test-Path -LiteralPath $record)) { Write-Host 'No hay una sesion de SIGA iniciada por este acceso.'; exit 0 }
$info = Get-Content -LiteralPath $record -Raw | ConvertFrom-Json
$process = Get-Process -Id $info.ProcessId -ErrorAction SilentlyContinue
$expected = [IO.Path]::GetFullPath((Join-Path $projectRoot 'Aplicacion/Siga.Web.exe'))
if ($process -and [string]::Equals($process.Path, $expected, [StringComparison]::OrdinalIgnoreCase)) {
    Stop-Process -Id $process.Id
    Write-Host 'SIGA se cerro. Los datos quedaron guardados.'
} else {
    Write-Host 'SIGA ya estaba cerrada. No se modifico otro proceso.'
}
Remove-Item -LiteralPath $record

