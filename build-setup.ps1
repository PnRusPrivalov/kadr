# Builds the self-contained installer dist\Kadr-Setup-1.0.exe (Kadr.exe is embedded as a resource)
# and copies it to the destination folder (D:\ by default).
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File build-setup.ps1 [-DestDir D:\] [-NoCopy]
param(
    [string]$DestDir = 'D:\',
    [switch]$NoCopy
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$distDir = Join-Path $root 'dist'
$payload = Join-Path $distDir 'Kadr.exe'
$iconPath = Join-Path $root 'assets\kadr.ico'
$manifest = Join-Path $root 'assets\app.manifest'
$setupSrc = Join-Path $root 'setup\Setup.cs'
$outExe = Join-Path $distDir 'Kadr-Setup-1.0.exe'

if (-not (Test-Path -LiteralPath $payload)) { throw 'dist\Kadr.exe not found. Run build.ps1 first.' }
if (-not (Test-Path -LiteralPath $setupSrc)) { throw 'setup\Setup.cs not found.' }

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "C# compiler not found: $csc" }
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath (Join-Path $fx 'System.Windows.Forms.dll'))) {
    $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}

if (-not (Test-Path -LiteralPath $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/debug-',
    '/codepage:65001',
    "/out:$outExe",
    "/win32icon:$iconPath",
    "/win32manifest:$manifest",
    "/resource:$payload,KadrPayload.exe",
    "/reference:$(Join-Path $fx 'System.dll')",
    "/reference:$(Join-Path $fx 'System.Core.dll')",
    "/reference:$(Join-Path $fx 'System.Drawing.dll')",
    "/reference:$(Join-Path $fx 'System.Windows.Forms.dll')",
    $setupSrc
)

Write-Host 'Compiling installer...'
& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }

$info = Get-Item -LiteralPath $outExe
Write-Host ("Build OK: {0} ({1:N0} bytes)" -f $info.FullName, $info.Length)

if (-not $NoCopy -and $DestDir) {
    $dest = Join-Path $DestDir 'Kadr-Setup-1.0.exe'
    try {
        Copy-Item -LiteralPath $outExe -Destination $dest -Force
        Write-Host ("Copied to: {0}" -f $dest)
    } catch {
        Write-Warning ("Could not copy installer to {0}: {1}" -f $dest, $_.Exception.Message)
    }
}
