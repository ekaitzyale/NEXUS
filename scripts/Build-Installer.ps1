[CmdletBinding()]
param([switch] $Replace)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root 'artifacts/NEXUS-Setup-win-x64.exe'
if ((Test-Path -LiteralPath $output) -and -not $Replace) { throw 'Ya existe un instalador en la ruta de salida.' }

$staging = Join-Path ([IO.Path]::GetTempPath()) ('NexusInstaller_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging | Out-Null
$game = Join-Path $staging 'game'
$payload = Join-Path $staging 'game.zip'
$setup = Join-Path $staging 'setup'

try {
    dotnet publish (Join-Path $root 'WindowsForms/WindowsForms.csproj') -c Release -r win-x64 --self-contained true `
        -p:NexusAudioEnabled=false -p:DebugType=None -p:DebugSymbols=false -o $game
    if ($LASTEXITCODE -ne 0) { throw 'Falló la publicación autocontenida del juego.' }
    if (Get-ChildItem -LiteralPath $game -Recurse -File -Filter '*.mp3') { throw 'La publicación contiene MP3.' }
    Compress-Archive -Path (Join-Path $game '*') -DestinationPath $payload

    dotnet publish (Join-Path $root 'installer/Nexus.Setup.csproj') -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false "-p:GamePayload=$payload" -o $setup
    if ($LASTEXITCODE -ne 0) { throw 'Falló la publicación del instalador.' }
    $built = Join-Path $setup 'NEXUS-Setup-win-x64.exe'
    & $built --verify-package
    if ($LASTEXITCODE -ne 0) { throw 'El paquete integrado no pasó la verificación.' }
    New-Item -ItemType Directory -Path (Split-Path $output) -Force | Out-Null
    Copy-Item -LiteralPath $built -Destination $output -Force:$Replace
    Get-Item -LiteralPath $output | Select-Object FullName, Length
    Get-FileHash -LiteralPath $output -Algorithm SHA256
} finally {
    $absolute = (Resolve-Path -LiteralPath $staging).Path
    if ($absolute -eq [IO.Path]::GetFullPath($staging)) {
        Remove-Item -LiteralPath $absolute -Recurse -Force
    }
}
