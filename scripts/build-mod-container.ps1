#requires -Version 5.1
<#
.SYNOPSIS
    鎶?cook 缁撴灉涓庡師濮?mod 璧勪骇鍚堝苟锛岀敤 retoc 鎵撳寘鎴?IoStore 瀹瑰櫒锛屽苟鐢熸垚 mod 鐩綍銆?
.DESCRIPTION
    杈撳叆鏍圭洰褰曞繀椤绘槸"鍖呭惈 HT\Content\... 鐨勭洰褰?锛宺etoc to-zen 浼氭妸鐩稿璺緞鍐欐垚
    ../../../HT/Content/...锛宮ount_point 涓?../../../锛屾渶缁堟槧灏勫埌娓告垙
    <WindowsNoEditor>\HT\Content\... 銆?
    鍙墦鍖呯櫧鍚嶅崟閲岀殑 cook 浜х墿锛岄伩鍏嶆妸鍗犱綅鐨勬父鎴忔潗璐ㄨ矾寰勶紙Common_ter / 057_Akane/ter锛?    鎵撹繘瀹瑰櫒瑕嗙洊娓告垙鍘熻祫婧愩€?#>
param(
    [string]$CookRoot = 'D:\project\mod\work\UE_Project\HT\Saved\Cooked\Windows',
    [string]$PackIn   = 'D:\project\mod\work\pack_in',
    [string]$OutDir   = 'D:\project\mod\work\mod_out',
    [string]$ContainerName = 'Akane_StrapsHotpants_P'
)

$ErrorActionPreference = 'Stop'
$retoc = 'D:\project\mod\tools\retoc.exe'

if (-not (Test-Path -LiteralPath $retoc)) { throw "retoc 涓嶅瓨鍦? $retoc" }

# 闇€瑕佷粠 cook 缁撴灉鎷疯繘瀹瑰櫒鐨勮祫浜э紙鐩稿 HT/Content/ 鐨勮矾寰勶紝涓嶅甫鎵╁睍鍚嶏級
$cookWhitelist = @(
    'Characters/Player/057_Akane_fashion3/player_057_Akane_fashion3_skin',
    'Characters/Player/057_Akane_fashion3/player_057_Akane_fashion3_skin_Skeleton',
    'Characters/Player/057_Akane_fashion3/Akane_Straps_Denim_Blue',
    'Characters/Player/057_Akane_fashion3/Akane_Straps_Denim_Stitch',
    'Characters/Player/057_Akane_fashion3/Akane_Straps_Black_Webbing',
    'Characters/Player/057_Akane_fashion3/Akane_Straps_Buckle_Metal',
    'Characters/Player/057_Akane_fashion3/Akane_Straps_Sneaker_White'
)

if (-not (Test-Path -LiteralPath $CookRoot)) { throw "cook 杈撳嚭鐩綍涓嶅瓨鍦? $CookRoot" }

# 1) 浠?cook 浜х墿鎷疯礉鐧藉悕鍗曡祫浜у埌 pack_in
$copied = 0
foreach ($rel in $cookWhitelist) {
    $base = Join-Path (Join-Path $CookRoot 'HT\Content') ($rel -replace '/', '\')
    $found = Get-ChildItem -LiteralPath ([IO.Path]::GetDirectoryName($base)) -Filter ([IO.Path]::GetFileName($base) + '.*') -File -ErrorAction SilentlyContinue
    if (-not $found) { Write-Warning "cook 浜х墿缂哄け: $rel"; continue }
    $dstFile = Join-Path (Join-Path $PackIn 'HT\Content') ($rel -replace '/', '\')
    $dstDir = Split-Path -Parent $dstFile
    New-Item -ItemType Directory -Path $dstDir -Force | Out-Null
    foreach ($f in $found) {
        Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $dstDir $f.Name) -Force
        $copied++
    }
}
Write-Host "浠?cook 鎷疯礉鏂囦欢鏁? $copied"

# 2) 缁熻 pack_in
$all = Get-ChildItem -LiteralPath $PackIn -Recurse -File
Write-Host "pack_in 鎬绘枃浠舵暟: $($all.Count)锛屾€诲ぇ灏? $([math]::Round((($all | Measure-Object Length -Sum).Sum)/1MB,1)) MB"

# 3) 鎵撳寘鎴?IoStore 瀹瑰櫒
if (Test-Path -LiteralPath $OutDir) { Remove-Item -LiteralPath $OutDir -Recurse -Force }
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
& $retoc to-zen --version UE5_6 $PackIn (Join-Path $OutDir "$ContainerName.utoc")
if ($LASTEXITCODE -ne 0) { throw "retoc to-zen 澶辫触锛宔xit=$LASTEXITCODE" }

# 4) mod 鐩綍甯冨眬锛堜笌娓告垙鍐?AuroraMods 閲屽叾瀹?mod 涓€鑷达級
$modDir = Join-Path $OutDir 'AU GRP - 鏄庨煶鍑浡峰叏閲戝睘鎽囨粴\鏄庨煶鍑浡峰叏閲戝睘鎽囨粴-鑳屽甫鐑￥'
New-Item -ItemType Directory -Path $modDir -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $OutDir "$ContainerName.utoc") -Destination $modDir -Force
Copy-Item -LiteralPath (Join-Path $OutDir "$ContainerName.ucas") -Destination $modDir -Force
# to-zen 浼氶『鎵嬬敓鎴愪竴涓?347 瀛楄妭鐨?.pak 瀛樻牴锛涘叾绛惧悕涓嶆槸瀹樻柟绛惧悕锛屾寜鍏跺畠宸茶 mod 鐨勫仛娉曟敼鎴?.disabled
if (Test-Path -LiteralPath (Join-Path $OutDir "$ContainerName.pak")) {
    Move-Item -LiteralPath (Join-Path $OutDir "$ContainerName.pak") -Destination (Join-Path $modDir "$ContainerName.pak.disabled") -Force
}
$modJson = @{
    Name = '鏄庨煶鍑浡峰叏閲戝睘鎽囨粴-鑳屽甫鐑￥'
    Version = '0.1.0'
    Author = 'local'
    Icon = ''
    Optionals = @{
        'Support Link' = ''
        'Custom Image URL' = ''
    }
} | ConvertTo-Json -Depth 5
[IO.File]::WriteAllText((Join-Path $modDir 'mod.json'), $modJson, (New-Object Text.UTF8Encoding($false)))

# 5) 鏍￠獙
Write-Host "`n=== retoc info ==="
& $retoc info (Join-Path $modDir "$ContainerName.utoc")
Write-Host "`n=== 瀹瑰櫒鍐呰矾寰?==="
& $retoc list (Join-Path $modDir "$ContainerName.utoc") --path
Write-Host "`n=== mod 鐩綍 ==="
Get-ChildItem -LiteralPath $modDir -Recurse -File | Select-Object Name, Length
Write-Host "`n瀹屾垚锛?modDir"
