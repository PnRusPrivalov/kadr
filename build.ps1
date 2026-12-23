# Builds dist\Kadr.exe using the C# 5 compiler that ships with .NET Framework 4.8.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
param(
    [switch]$Icon
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root 'src'
$assets = Join-Path $root 'assets'
$distDir = Join-Path $root 'dist'
$iconPath = Join-Path $assets 'kadr.ico'
$manifest = Join-Path $assets 'app.manifest'
$outExe = Join-Path $distDir 'Kadr.exe'

if ($Icon -or -not (Test-Path $iconPath)) {
    Write-Host 'Generating application icon...'
    & (Join-Path $root 'tools\make-icon.ps1')
    if (-not (Test-Path $iconPath)) { throw 'Icon generation failed.' }
}

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "C# compiler not found: $csc"
}

$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path (Join-Path $fx 'WPF\PresentationCore.dll'))) {
    $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}

if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }

$references = @(
    (Join-Path $fx 'WPF\PresentationCore.dll'),
    (Join-Path $fx 'WPF\PresentationFramework.dll'),
    (Join-Path $fx 'WPF\WindowsBase.dll'),
    (Join-Path $fx 'WPF\System.Printing.dll'),
    (Join-Path $fx 'WPF\ReachFramework.dll'),
    (Join-Path $fx 'System.Xaml.dll'),
    (Join-Path $fx 'System.Drawing.dll'),
    (Join-Path $fx 'System.Windows.Forms.dll'),
    (Join-Path $fx 'System.Core.dll')
)

$sources = @(Get-ChildItem -Path $srcDir -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
if ($sources.Count -eq 0) { throw 'No source files found.' }

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/debug-',
    '/codepage:65001',
    "/out:$outExe",
    "/win32icon:$iconPath",
    "/win32manifest:$manifest"
)
foreach ($r in $references) { $argsList += "/reference:$r" }
$argsList += $sources

Write-Host ("Compiling {0} source files -> {1}" -f $sources.Count, $outExe)
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$info = Get-Item $outExe
Write-Host ("Build OK: {0} ({1:N0} bytes)" -f $info.FullName, $info.Length)
