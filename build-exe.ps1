$ErrorActionPreference = 'Stop'

$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$CsFile = Join-Path $RootDir 'src\Program.cs'
$OverlayMain = Join-Path $RootDir 'resources\antigravity-hans-overlay.js'
$OverlaySwarm = Join-Path $RootDir 'resources\swarm-overlay.js'
$IconFile = Join-Path $RootDir 'assets\app.ico'
$IconGenScript = Join-Path $RootDir 'assets\generate-icon.ps1'
$ManifestFile = Join-Path $RootDir 'assets\app.manifest'
$DistDir = Join-Path $RootDir 'dist'
$OutExe = Join-Path $DistDir 'Antigravity-Hans-Launcher.exe'
$CscExe = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $CscExe)) {
    Write-Error "未找到 .NET C# 编译器: $CscExe"
    exit 1
}

if (-not (Test-Path $IconFile)) {
    Write-Host "未检测到图标文件，正在自动生成 assets\app.ico..." -ForegroundColor Cyan
    & powershell -ExecutionPolicy Bypass -File $IconGenScript
}

New-Item -ItemType Directory -Force -Path $DistDir | Out-Null

& $CscExe `
    /nologo `
    /target:winexe `
    /optimize+ `
    /platform:anycpu `
    "/win32icon:$IconFile" `
    "/win32manifest:$ManifestFile" `
    "/out:$OutExe" `
    "/reference:System.dll" `
    "/reference:System.Core.dll" `
    "/reference:System.Drawing.dll" `
    "/reference:System.Web.Extensions.dll" `
    "/reference:System.Windows.Forms.dll" `
    "/resource:$OverlayMain,antigravity-hans-overlay.js" `
    "/resource:$OverlaySwarm,swarm-overlay.js" `
    $CsFile

if ($LASTEXITCODE -ne 0) {
    Write-Error "编译失败，退出码: $LASTEXITCODE"
    exit $LASTEXITCODE
}

$Hash = (Get-FileHash -Path $OutExe -Algorithm SHA256).Hash.ToLower()
"$Hash  Antigravity-Hans-Launcher.exe" | Out-File -FilePath (Join-Path $DistDir 'SHA256SUMS.txt') -Encoding ascii

$Item = Get-Item $OutExe
Write-Host "编译成功: $($Item.FullName) ($([Math]::Round($Item.Length / 1MB, 2)) MB)" -ForegroundColor Green
Write-Host "SHA256: $Hash" -ForegroundColor Cyan
