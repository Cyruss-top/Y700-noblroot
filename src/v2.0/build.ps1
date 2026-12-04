$ErrorActionPreference = "Stop"

$srcDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$binDir = Join-Path $srcDir "bin"
New-Item -ItemType Directory -Force -Path $binDir | Out-Null

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at: $csc"
}

$outExe = Join-Path $binDir "01_Y700五代免解BL刷机工具_v2.0.exe"
$icoPath = Join-Path $srcDir "app.ico"
$manifestPath = Join-Path $srcDir "app.manifest"

$csFiles = Get-ChildItem -Path $srcDir -Filter "*.cs" -Recurse |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
    Select-Object -ExpandProperty FullName

$argsList = @(
    "/nologo"
    "/target:winexe"
    "/platform:anycpu"
    "/optimize+"
    "/utf8output"
    "/out:$outExe"
    "/r:System.dll"
    "/r:System.Core.dll"
    "/r:System.Drawing.dll"
    "/r:System.Windows.Forms.dll"
    "/r:System.Management.dll"
)

if (Test-Path $icoPath) {
    $argsList += "/win32icon:$icoPath"
}
if (Test-Path $manifestPath) {
    $argsList += "/win32manifest:$manifestPath"
}

$argsList += $csFiles

Write-Host "Building $outExe with $($csFiles.Count) C# files..."
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}

$fi = Get-Item $outExe
Write-Host "Build succeeded: $($fi.FullName) ($($fi.Length) bytes)"
