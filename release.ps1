$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$version = '1.0.0'
$distDir = Join-Path $root 'dist'

if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }

# 1. Stop running instance cleanly if active
Stop-Process -Name BaminiLive -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

# 2. Build & run unit tests
& "$root\build.ps1"

# 3. Package Portable ZIP
$stageDir = Join-Path $distDir "BaminiLive-v$version-Portable"
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir | Out-Null

Copy-Item "$root\BaminiLive.exe" $stageDir
Copy-Item "$root\README.md" $stageDir

$zipPath = Join-Path $distDir "BaminiLive-v$version-Portable.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path "$stageDir\*" -DestinationPath $zipPath -CompressionLevel Optimal
Remove-Item $stageDir -Recurse -Force
Write-Host "Packaged Portable ZIP: $zipPath" -ForegroundColor Green

# 4. Build Inno Setup Installer if ISCC.exe is installed
$isccCandidates = @(
    (Get-Command iscc -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source),
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "${env:LOCALAPPDATA}\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) }

$iscc = $isccCandidates | Select-Object -First 1
if ($iscc) {
    Write-Host "Building Windows Installer with Inno Setup..." -ForegroundColor Cyan
    & $iscc "$root\installer\BaminiLive.iss"
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup build failed!" }
    Write-Host "Built Installer: $distDir\BaminiLive-Setup-v$version.exe" -ForegroundColor Green
} else {
    Write-Host "Inno Setup (ISCC.exe) not found — skipped Setup.exe." -ForegroundColor Yellow
    Write-Host "To build Setup.exe anytime, install Inno Setup 6 (winget install JRSoftware.InnoSetup) and re-run release.ps1." -ForegroundColor Gray
}

Write-Host "`nRelease artifacts in $distDir :" -ForegroundColor Cyan
Get-ChildItem $distDir | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
