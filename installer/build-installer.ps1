$ErrorActionPreference = "Stop"

$installerDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$kitRoot = Split-Path -Parent $installerDir
$csproj = Join-Path $kitRoot "src\v3.0-winui\Y700FlashTool.WinUI.csproj"
$stageApp = Join-Path $kitRoot "build\stage\app"
$distDir = Join-Path $kitRoot "dist"
$issPath = Join-Path $installerDir "Y700FlashTool.iss"

Write-Host "=== [1/4] Cleaning staging directory ==="
if (Test-Path $stageApp) {
    Remove-Item -Recurse -Force $stageApp
}
New-Item -ItemType Directory -Force -Path $stageApp | Out-Null
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

Write-Host "=== [2/4] Publishing WinUI 3 self-contained x64 app ==="
dotnet publish $csproj -c Release -r win-x64 -p:Platform=x64 --self-contained true -o $stageApp
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

Write-Host "=== [3/4] Staging runtime payload (精简实用版) ==="
Copy-Item -Force (Join-Path $kitRoot "00_先看这里_使用说明.txt") $stageApp

$dstRootFiles = Join-Path $stageApp "02_root_files"
New-Item -ItemType Directory -Force -Path $dstRootFiles | Out-Null
Copy-Item -Force -Recurse (Join-Path $kitRoot "02_root_files\*") $dstRootFiles

$dstOfficial = Join-Path $stageApp "03_088_official"
New-Item -ItemType Directory -Force -Path $dstOfficial | Out-Null
foreach ($name in @("00_下载说明_先看我.txt", "088_download.url", "088_解压密码.txt")) {
    $srcFile = Join-Path (Join-Path $kitRoot "03_088_official") $name
    if (Test-Path $srcFile) {
        Copy-Item -Force $srcFile $dstOfficial
    }
}

$dstTools = Join-Path $stageApp "04_tools"
$dstAdb = Join-Path $dstTools "adb"
$dstNdm = Join-Path $dstTools "ndm"
$dstApks = Join-Path $dstTools "apks"
New-Item -ItemType Directory -Force -Path $dstAdb, $dstNdm, $dstApks | Out-Null

Copy-Item -Force -Recurse (Join-Path $kitRoot "04_tools\adb\*") $dstAdb
Copy-Item -Force (Join-Path $kitRoot "04_tools\7zr.exe") $dstTools
Copy-Item -Force (Join-Path $kitRoot "04_tools\ndm\NeatDM.exe") $dstNdm
Copy-Item -Force (Join-Path $kitRoot "04_tools\apks\KSU管理器.apk") $dstApks
$ksuBackupApk = Join-Path $kitRoot "04_tools\apks\KSU管理器_备用.apk"
if (Test-Path $ksuBackupApk) {
    Copy-Item -Force $ksuBackupApk $dstApks
}
Copy-Item -Force (Join-Path $kitRoot "04_tools\紫罗兰工具箱V3.2.exe") $dstTools

# Ensure UTF-8 BOM on .iss and .isl so Inno Setup 6 reads Chinese strings cleanly
foreach ($f in @($issPath, (Join-Path $installerDir "ChineseSimplified.isl"))) {
    if (Test-Path $f) {
        $content = [System.IO.File]::ReadAllText($f, [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText($f, $content, (New-Object System.Text.UTF8Encoding($true)))
    }
}

Write-Host "=== [4/4] Building Inno Setup installer ==="
$isccCandidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
    "${env:LOCALAPPDATA}\Programs\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    throw "ISCC.exe not found. Please install Inno Setup 6 first."
}

& $iscc $issPath
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed with exit code $LASTEXITCODE"
}

$setupExe = Join-Path $distDir "Y700五代免解BL刷机工具_V1.0.1_Setup.exe"
if (-not (Test-Path $setupExe)) {
    throw "Expected output installer not found: $setupExe"
}
$fi = Get-Item $setupExe
Write-Host ("SUCCESS: {0} ({1:N2} MB)" -f $fi.FullName, ($fi.Length / 1MB))
