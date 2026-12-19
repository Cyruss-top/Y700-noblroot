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

Write-Host "=== [3/4] Staging runtime payload (极简纯净版 · 仅保留简体中文) ==="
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

$srcModules = Join-Path $kitRoot "05_modules"
if (Test-Path $srcModules) {
    $dstModules = Join-Path $stageApp "05_modules"
    New-Item -ItemType Directory -Force -Path $dstModules | Out-Null
    Copy-Item -Force -Recurse (Join-Path $srcModules "*") $dstModules
}

Write-Host "=== [3.5/4] Stripping non-zh-CN locale MUI folders ==="
Get-ChildItem -Path $stageApp -Directory | Where-Object {
    $_.Name -match '^[a-z]{2,3}(-[A-Za-z0-9]+)+$' -and $_.Name -ne 'zh-CN'
} | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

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

$setupExe = Join-Path $distDir "菠萝工具箱_V1.0.5_Setup.exe"
if (-not (Test-Path $setupExe)) {
    throw "Expected output installer not found: $setupExe"
}
$fi = Get-Item $setupExe
Write-Host ("SUCCESS: {0} ({1:N2} MB)" -f $fi.FullName, ($fi.Length / 1MB))
