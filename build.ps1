$ErrorActionPreference = 'Stop'
$fw  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$wpf = "$fw\WPF"
$csc = "$fw\csc.exe"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

$icoPath = Join-Path $root 'Assets\BaminiLive.ico'
if (-not (Test-Path $icoPath)) {
    & "$root\generate-icon.ps1"
}

Write-Host "Building BaminiLive.exe (Production WPF + HiDPI + Icon)..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /optimize+ /codepage:65001 `
    /win32icon:"$icoPath" `
    /win32manifest:"$root\app.manifest" `
    /out:"$root\BaminiLive.exe" `
    /r:"$wpf\PresentationFramework.dll" `
    /r:"$wpf\PresentationCore.dll" `
    /r:"$wpf\WindowsBase.dll" `
    /r:"$fw\System.Xaml.dll" `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    "$root\AssemblyInfo.cs" `
    "$root\SystemHelpers.cs" `
    "$root\BaminiEngine.cs" `
    "$root\KeyboardHook.cs" `
    "$root\PerAppManager.cs" `
    "$root\UiTheme.cs" `
    "$root\FloatingMiniBar.cs" `
    "$root\MainWindow.cs" `
    "$root\Program.cs"

if ($LASTEXITCODE -ne 0) { throw "Build failed!" }
Write-Host "Built: $root\BaminiLive.exe" -ForegroundColor Green

Write-Host "Building and running tests..." -ForegroundColor Cyan
& $csc /nologo /target:exe /codepage:65001 `
    /out:"$root\Tests\BaminiEngineTests.exe" `
    "$root\BaminiEngine.cs" "$root\Tests\BaminiEngineTests.cs"

if ($LASTEXITCODE -ne 0) { throw "Test build failed!" }

& "$root\Tests\BaminiEngineTests.exe"
if ($LASTEXITCODE -ne 0) { throw "Tests failed!" }
