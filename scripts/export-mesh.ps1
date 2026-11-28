# 从游戏里导出角色网格为 OBJ（Blender 可直接打开）
# 用法：
#   .\export-mesh.ps1 -Asset "HT/Content/Characters/Player/057_Akane_fashion1/player_057_Akane_fashion1_skin" -Out "D:\project\mod\work\akane.obj" -Lod 0
# 资产路径规则：/Game/xxx 对应 "HT/Content/xxx"，不带 .uasset 扩展名
param(
    [Parameter(Mandatory = $true)][string]$Asset,
    [Parameter(Mandatory = $true)][string]$Out,
    [int]$Lod = 0
)

$ErrorActionPreference = 'Stop'
$dn = 'D:\project\mod\tools\dotnet10\dotnet.exe'
$proj = 'D:\project\mod\tools\meshtool'

if (-not (Test-Path $dn)) { throw "找不到 .NET 10: $dn" }
if (-not (Test-Path $proj)) { throw "找不到导出器工程: $proj" }

$env:DOTNET_ROOT = 'D:\project\mod\tools\dotnet10'
$env:DOTNET_CLI_HOME = 'D:\project\mod\tools\dotnet-home10'
$env:NUGET_PACKAGES = 'D:\project\mod\tools\nuget-packages'
$env:TMP = 'D:\project\mod\tools\tmp'
$env:TEMP = $env:TMP
$env:DOTNET_NOLOGO = '1'

Push-Location $proj
try {
    & $dn run --no-build -- $Asset $Out $Lod
    if ($LASTEXITCODE -ne 0) { throw "导出失败 (exit $LASTEXITCODE)" }
}
finally {
    Pop-Location
}

if (Test-Path $Out) {
    $size = [math]::Round((Get-Item $Out).Length / 1MB, 2)
    Write-Host "`n完成：$Out  ($size MB)" -ForegroundColor Green
    Write-Host "在 Blender 里：文件 > 导入 > Wavefront (.obj)，Up=Z，Forward=Y" -ForegroundColor Green
}
