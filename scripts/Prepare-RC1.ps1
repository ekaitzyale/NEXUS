[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$name = 'NEXUS-v1.0.0-rc.1-win-x64'
$package = Join-Path $artifacts $name
$zip = Join-Path $artifacts "$name.zip"
$checksum = "$zip.sha256"

if ((Test-Path -LiteralPath $package) -or (Test-Path -LiteralPath $zip) -or
    (Test-Path -LiteralPath $checksum)) {
    throw 'Ya existe una salida RC1. Conserva o archiva esa salida antes de volver a generar el paquete.'
}

dotnet publish (Join-Path $root 'WindowsForms/WindowsForms.csproj') -c Release -r win-x64 `
    --self-contained false -p:DebugType=None -p:DebugSymbols=false -o $package
if ($LASTEXITCODE -ne 0) { throw "Falló dotnet publish (código $LASTEXITCODE)." }

$unexpected = Get-ChildItem -LiteralPath $package -Recurse -File |
    Where-Object Extension -in '.mp3', '.pdb' | Select-Object -First 1
if ($unexpected) { throw "El directorio publicado contiene un archivo excluido: $($unexpected.Name)." }
if (-not (Test-Path -LiteralPath (Join-Path $package 'WindowsForms.exe') -PathType Leaf)) {
    throw 'No se encontró WindowsForms.exe.'
}

Copy-Item -LiteralPath (Join-Path $root 'docs/INSTALACION_RC1.md') -Destination $package
Copy-Item -LiteralPath (Join-Path $root 'sql/01-inicializar.sql') -Destination $package
Compress-Archive -LiteralPath $package -DestinationPath $zip
$sha = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath $checksum -Value "$sha  $name.zip" -Encoding ascii
Get-Item -LiteralPath $zip, $checksum | Select-Object FullName, Length
