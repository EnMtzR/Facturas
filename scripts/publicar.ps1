# Publica la aplicación como ejecutable self-contained de Windows.
# La PC donde se factura no necesita el SDK ni el runtime de .NET instalado.
#
# Uso:
#   powershell -ExecutionPolicy Bypass -File scripts/publicar.ps1
#
[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string] $Configuration = "Release",
    [string] $Runtime = "win-x64",
    [string] $OutputDirectory
)

$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repositoryRoot "src\Facturas.Web\Facturas.Web.csproj"

if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $repositoryRoot "dist\Facturas"
}

if (Test-Path $OutputDirectory) {
    Remove-Item $OutputDirectory -Recurse -Force
}

dotnet publish $project `
    --configuration $Configuration `
    --runtime $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    --output $OutputDirectory

if ($LASTEXITCODE -ne 0) {
    throw "La publicación falló con el código $LASTEXITCODE."
}

Write-Host ""
Write-Host "Publicación lista en $OutputDirectory"
Write-Host "Ejecuta scripts\instalar.ps1 o copia la carpeta a la PC y corre el instalar.ps1 que va dentro."
