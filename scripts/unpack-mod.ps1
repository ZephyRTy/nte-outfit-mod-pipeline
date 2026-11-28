# NTE mod 解包脚本 —— 把容器解开成可编辑的 .uasset / .uexp / .ubulk
# 用法示例：
#   .\unpack-mod.ps1 -Utoc "G:\...\AuroraMods\AU GRP - 明音凛\明音凛-JK制服\Akane_P.utoc" -OutDir "D:\project\mod\work\jk"
# 说明：必须同时提供 global.utoc / global.ucas（含 ScriptObjects），否则会报
#       "does not contain FIoChunkId ... ScriptObjects" 并且所有资产转换失败。
param(
    [Parameter(Mandatory = $true)][string]$Utoc,
    [string]$OutDir = 'D:\project\mod\work\unpacked',
    [string]$AesKey = '0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7',
    [switch]$UseBaseGame
)

$ErrorActionPreference = 'Stop'
$retoc = 'D:\project\mod\tools\retoc.exe'
$paks = 'G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks'
if (-not (Test-Path $retoc)) { throw "找不到 retoc: $retoc" }

$stage = Join-Path ([System.IO.Path]::GetTempPath()) ('nte-unpack-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Path $stage -Force | Out-Null
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null

try {
    Write-Host "[1/3] 准备 global 容器 ..." -ForegroundColor Cyan
    Copy-Item -LiteralPath (Join-Path $paks 'global.utoc') -Destination $stage -Force
    Copy-Item -LiteralPath (Join-Path $paks 'global.ucas') -Destination $stage -Force

    if ($UseBaseGame) {
        Write-Host "      使用本体全部容器（很慢，仅用于提取游戏原版资产）" -ForegroundColor Yellow
        Get-ChildItem -LiteralPath $paks -File -Filter 'pakchunk*' |
            Copy-Item -Destination $stage -Force
    }
    else {
        $modDir = Split-Path -Parent $Utoc
        $base = [System.IO.Path]::GetFileNameWithoutExtension($Utoc)
        foreach ($ext in '.utoc', '.ucas') {
            $src = Join-Path $modDir ($base + $ext)
            if (Test-Path $src) { Copy-Item -LiteralPath $src -Destination $stage -Force }
        }
    }

    Write-Host "[2/3] 转换为 legacy 资产 ..." -ForegroundColor Cyan
    & $retoc --aes-key $AesKey to-legacy --version UE5_6 --no-shaders $stage $OutDir
    if ($LASTEXITCODE -ne 0) { throw "retoc to-legacy 失败 (exit $LASTEXITCODE)" }

    Write-Host "[3/3] 结果 ..." -ForegroundColor Cyan
    $files = Get-ChildItem -LiteralPath $OutDir -Recurse -File
    Write-Host ("      共 {0} 个文件，合计 {1:N0} 字节" -f $files.Count, ($files | Measure-Object Length -Sum).Sum)
    $files | Where-Object { $_.Extension -eq '.uasset' } | Select-Object -First 30 -ExpandProperty Name
}
finally {
    Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
}
