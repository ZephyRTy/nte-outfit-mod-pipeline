# NTE mod 打包脚本 —— 把资产目录打成游戏能加载的三件套
# 用法示例：
#   .\pack-mod.ps1 -AssetRoot "D:\project\mod\work\jk2" -ModName "AkaneJK_V1"
# 产出：<OutDir>\<ModName>_P.utoc  / .ucas / .pak  +  mod.json
param(
    [Parameter(Mandatory = $true)][string]$AssetRoot,
    [Parameter(Mandatory = $true)][string]$ModName,
    [string]$OutDir = 'D:\project\mod\work\packed',
    [string]$DisplayName = '',
    [string]$Author = '',
    [string]$Version = '1.0.0'
)

$ErrorActionPreference = 'Stop'
$retoc = 'D:\project\mod\tools\retoc.exe'
if (-not (Test-Path $retoc)) { throw "找不到 retoc: $retoc" }
if (-not (Test-Path $AssetRoot)) { throw "找不到资产目录: $AssetRoot" }
if ([string]::IsNullOrWhiteSpace($DisplayName)) { $DisplayName = $ModName }

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$toc = Join-Path $OutDir "$ModName`_P.utoc"

Write-Host "[1/3] 打包 IoStore 容器 ..." -ForegroundColor Cyan
& $retoc to-zen --version UE5_6 $AssetRoot $toc
if ($LASTEXITCODE -ne 0) { throw "retoc to-zen 失败 (exit $LASTEXITCODE)" }

Write-Host "[2/3] 生成 mod.json ..." -ForegroundColor Cyan
$modJson = [ordered]@{
    Name     = $DisplayName
    Version  = $Version
    Author   = $Author
    Icon     = ''
    Optionals = [ordered]@{
        'Support Link'     = ''
        'Custom Image URL' = ''
    }
}
$jsonPath = Join-Path $OutDir 'mod.json'
$modJson | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $jsonPath -Encoding utf8

Write-Host "[3/3] 校验产物 ..." -ForegroundColor Cyan
Get-ChildItem -LiteralPath $OutDir -File | Where-Object { $_.BaseName -like "$ModName`_P*" -or $_.Name -eq 'mod.json' } |
    Select-Object Name, Length | Format-Table -AutoSize | Out-String | Write-Host

$pak = Join-Path $OutDir "$ModName`_P.pak"
if (-not (Test-Path $pak)) { Write-Warning "未生成空壳 pak，可能打包异常" }
elseif ((Get-Item $pak).Length -ne 347) { Write-Host "注意：pak 大小 $((Get-Item $pak).Length) 字节（正常空壳为 347）" -ForegroundColor Yellow }

Write-Host "`n完成。把 $OutDir 里这四个文件整个拷到：" -ForegroundColor Green
Write-Host "  G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks\AuroraMods\<分组>\<mod名>\" -ForegroundColor Green
