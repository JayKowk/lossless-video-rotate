# 编译脚本：用 Windows 自带的 C# 编译器（.NET Framework 4.x）出单文件 exe
# 优点：目标机器不用装 .NET SDK / 也不用装运行时（Win10 / Win11 自带 4.x）
param(
    [string]$OutName = "视频无损旋转.exe",
    [switch]$DevDump
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Split-Path -Parent $PSCommandPath)).Path

$cscCandidates = @(
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
$csc = $null
foreach ($c in $cscCandidates) { if (Test-Path $c) { $csc = $c; break } }
if (-not $csc) { throw "找不到 C# 编译器 csc.exe（需要 .NET Framework 4.x）" }

New-Item -ItemType Directory -Force -Path "$root\build" | Out-Null

$srcs = Get-ChildItem -Path "$root\src" -Filter *.cs | ForEach-Object { $_.FullName }
$icon = "$root\build\app.ico"
$manifest = "$root\src\app.manifest"

$args = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/out:$root\$OutName",
    "/r:System.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Drawing.dll"
)
if (Test-Path $icon) {
    $args += "/win32icon:$icon"
}
if (Test-Path $manifest) {
    $args += "/win32manifest:$manifest"
}
$args += $srcs

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "编译失败" }

$exe = "$root\$OutName"
Write-Output ("build ok -> " + $exe)
Write-Output ("size: " + [Math]::Round((Get-Item $exe).Length / 1KB, 1) + " KB")

if ($DevDump) {
    & $csc /nologo /target:exe "/out:$root\build\dump.exe" /r:System.dll "$root\src\Mp4Rotation.cs" "$root\tools\dump.cs"
    Write-Output "dev dump -> build\dump.exe"
}
