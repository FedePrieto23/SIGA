$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$baseDemo = Join-Path $raiz '.local\siga-demo-movil\siga.db'
$movil = Join-Path $raiz 'src\Siga.Mobile'
$web = 'http://127.0.0.1:5186'

function Citar([string]$valor) {
    return "'" + $valor.Replace("'", "''") + "'"
}

function Iniciar-Terminal([string]$titulo, [string]$comando) {
    $script = '$Host.UI.RawUI.WindowTitle = ' + (Citar $titulo) + '; ' +
        'Set-Location -LiteralPath ' + (Citar $raiz) + '; ' +
        '$env:ConnectionStrings__SigaPostgres = $null; $env:Siga__Render = $null; $env:Siga__DemoPrivada = $null; ' + $comando
    $codificado = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($script))
    Start-Process powershell.exe -ArgumentList @('-NoProfile', '-NoExit', '-EncodedCommand', $codificado)
}

function Esperar-SIGA([string]$url, [int]$estado) {
    $limite = (Get-Date).AddMinutes(3)
    do {
        try {
            $respuesta = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 2
            if ([int]$respuesta.StatusCode -eq $estado) { return }
        } catch {
            if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -eq $estado) { return }
        }
        Start-Sleep -Seconds 1
    } while ((Get-Date) -lt $limite)
    throw "SIGA no respondio en $url. Revisa la terminal correspondiente antes de volver a iniciar."
}

Get-Command dotnet, npm.cmd, powershell.exe -ErrorAction Stop | Out-Null
dotnet --version
if ($LASTEXITCODE -ne 0) { throw 'Instala el SDK .NET indicado en global.json.' }
$puertos = @(Get-NetTCPConnection -State Listen -ErrorAction Stop |
    Where-Object { $_.LocalPort -in @(5186, 5188, 8081) } |
    Select-Object LocalPort, OwningProcess -Unique)
if ($puertos.Count -gt 0) {
    $puertos | Format-Table -AutoSize | Out-Host
    throw 'Hay puertos ocupados. Detene la sesion anterior desde su terminal o Visual Studio y volve a intentar.'
}

$opciones = @(Get-NetIPConfiguration |
    Where-Object { $_.NetAdapter.Status -eq 'Up' } |
    ForEach-Object {
        $conexion = $_
        foreach ($direccion in $conexion.IPv4Address) {
            if ($direccion.IPAddress -notmatch '^(127\.|169\.254\.|0\.)') {
                [pscustomobject]@{ Red = $conexion.InterfaceAlias; IP = $direccion.IPAddress }
            }
        }
    } | Sort-Object IP -Unique)
if ($opciones.Count -eq 0) { throw 'No se encontro una IPv4 de red activa. Conecta la PC a la misma red que el celular.' }
$elegida = $opciones[0]
if ($opciones.Count -gt 1) {
    for ($i = 0; $i -lt $opciones.Count; $i++) {
        Write-Host ("{0}. {1} - {2}" -f ($i + 1), $opciones[$i].Red, $opciones[$i].IP)
    }
    do {
        $numero = 0
        $valida = [int]::TryParse((Read-Host 'Elegi la red que comparte el celular'), [ref]$numero)
    } until ($valida -and $numero -ge 1 -and $numero -le $opciones.Count)
    $elegida = $opciones[$numero - 1]
}
$api = "http://$($elegida.IP):5188"
Write-Host "Base de demo: $baseDemo"
if (-not (Test-Path -LiteralPath $baseDemo)) {
    Write-Host 'No existe una base de demo en esta ruta. SIGA creara una nueva con datos ficticios.'
}
Write-Host "Web: $web | API para el celular: $api"

if (-not (Test-Path -LiteralPath (Join-Path $movil 'node_modules\expo\package.json'))) {
    Push-Location $movil
    try {
        npm.cmd ci
        if ($LASTEXITCODE -ne 0) { throw 'No se pudieron instalar las dependencias de Expo.' }
    } finally { Pop-Location }
}

$baseCit = Citar $baseDemo
$urls = Citar "http://127.0.0.1:5188;$api"
Iniciar-Terminal 'SIGA - API' "dotnet run --project src/Siga.Api --launch-profile Siga.Api -- --Siga:DatabasePath $baseCit --urls $urls"
Esperar-SIGA "$api/api/empresas" 401
Iniciar-Terminal 'SIGA - Web' "dotnet run --project src/Siga.Web --launch-profile 'SIGA con API' -- --Siga:DatabasePath $baseCit --Siga:DemoData true"
Esperar-SIGA "$web/Account/Login" 200
$comandoExpo = 'Set-Location -LiteralPath ' + (Citar $movil) +
    '; $env:EXPO_PUBLIC_SIGA_API_URL = ' + (Citar $api) +
    '; $env:REACT_NATIVE_PACKAGER_HOSTNAME = ' + (Citar $elegida.IP) +
    '; npm.cmd start -- --lan --port 8081'
Iniciar-Terminal 'SIGA - Expo (QR)' $comandoExpo
Write-Host "Web lista: $web"
Write-Host "API lista: $api"
Write-Host 'Escanea el QR que aparecera en la terminal SIGA - Expo. Mantene las tres ventanas abiertas.'
Start-Process $web
