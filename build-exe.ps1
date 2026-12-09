$ErrorActionPreference = 'Stop'

$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$CsFile = Join-Path $RootDir 'src\Program.cs'
$OverlayMain = Join-Path $RootDir 'resources\antigravity-hans-overlay.js'
$OverlaySwarm = Join-Path $RootDir 'resources\swarm-overlay.js'
$DistDir = Join-Path $RootDir 'dist'
$OutExe = Join-Path $DistDir 'Antigravity-Hans-Launcher.exe'
$CscExe = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path $CscExe)) {
    Write-Error "未找到 .NET C# 编译器: $CscExe"
    exit 1
}

New-Item -ItemType Directory -Force -Path $DistDir | Out-Null

& $CscExe `
    /nologo `
    /target:exe `
    /optimize+ `
    /platform:anycpu `
    "/out:$OutExe" `
    "/reference:System.dll" `
    "/reference:System.Core.dll" `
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
