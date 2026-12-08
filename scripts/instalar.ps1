# Instala Facturas en la PC y crea el acceso directo del escritorio.
# No requiere permisos de administrador: todo vive en el perfil del usuario.
#
# Uso desde el repositorio (después de scripts/publicar.ps1):
#   powershell -ExecutionPolicy Bypass -File scripts/instalar.ps1
#
# Uso en la PC destino (dentro de la carpeta publicada):
#   powershell -ExecutionPolicy Bypass -File instalar.ps1
#
[CmdletBinding()]
param(
    [string] $SourceDirectory,
    [string] $InstallDirectory,
    [string] $ShortcutDirectory,
    [switch] $NoShortcut
)

$ErrorActionPreference = "Stop"

$repositoryRoot = Split-Path -Parent $PSScriptRoot

if (-not $SourceDirectory) {
    if (Test-Path (Join-Path $PSScriptRoot "Facturas.Web.exe")) {
        # El script viaja dentro de la carpeta publicada.
        $SourceDirectory = $PSScriptRoot
    }
    else {
        $SourceDirectory = Join-Path $repositoryRoot "dist\Facturas"
    }
}

if (-not $InstallDirectory) {
    $InstallDirectory = Join-Path $env:LOCALAPPDATA "Facturas\App"
}

$sourceExecutable = Join-Path $SourceDirectory "Facturas.Web.exe"
if (-not (Test-Path $sourceExecutable)) {
    throw "No se encontró Facturas.Web.exe en $SourceDirectory. Ejecuta primero scripts\publicar.ps1."
}

if (Get-Process -Name "Facturas.Web" -ErrorAction SilentlyContinue) {
    throw "Cierra la aplicación Facturas antes de instalarla de nuevo."
}

New-Item -ItemType Directory -Path $InstallDirectory -Force | Out-Null
Copy-Item -Path (Join-Path $SourceDirectory "*") -Destination $InstallDirectory -Recurse -Force

$executable = Join-Path $InstallDirectory "Facturas.Web.exe"

if (-not $NoShortcut) {
    if (-not $ShortcutDirectory) {
        $ShortcutDirectory = [Environment]::GetFolderPath("Desktop")
    }

    $shortcutPath = Join-Path $ShortcutDirectory "Facturas.lnk"
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $executable
    # Debe coincidir con BrowserLauncher.OpenFlag en src/Facturas.Web/Hosting/BrowserLauncher.cs.
    $shortcut.Arguments = "--abrir-navegador"
    $shortcut.WorkingDirectory = $InstallDirectory
    $shortcut.IconLocation = "$executable,0"
    $shortcut.Description = "Facturas: emitir facturas a partir de un CFDI de proveedor"
    $shortcut.Save()
    Write-Host "Acceso directo creado en $shortcutPath"
}

Write-Host ""
Write-Host "Aplicación instalada en $InstallDirectory"
Write-Host "Base de datos: $(Join-Path $env:LOCALAPPDATA 'Facturas\facturas.db')"
Write-Host "Abre Facturas desde el acceso directo del escritorio."
