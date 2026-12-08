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

$outputFullPath = [System.IO.Path]::GetFullPath($OutputDirectory)
$repositoryFullPath = [System.IO.Path]::GetFullPath($repositoryRoot)
$driveRoot = [System.IO.Path]::GetPathRoot($outputFullPath)

if ($outputFullPath -eq $repositoryFullPath -or $outputFullPath -eq $driveRoot) {
    throw "La carpeta de salida no puede ser la raíz del repositorio ni la raíz de una unidad: $outputFullPath"
}

if (Test-Path $outputFullPath) {
    Remove-Item $outputFullPath -Recurse -Force
}

dotnet publish $project `
    --configuration $Configuration `
    --runtime $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    --output $outputFullPath

if ($LASTEXITCODE -ne 0) {
    throw "La publicación falló con el código $LASTEXITCODE."
}

Write-Host ""
Write-Host "Publicación lista en $outputFullPath"
Write-Host "Ejecuta scripts\instalar.ps1 o copia la carpeta a la PC y corre el instalar.ps1 que va dentro."
