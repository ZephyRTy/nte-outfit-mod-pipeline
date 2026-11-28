# build_md_final.ps1 -- fbx patch -> UE import -> FixupMDGarment -> cook -unversioned -> pack -> retoc -> verify
# ASCII only on purpose (safe under Windows PowerShell 5.1).
#
# Usage:
#   powershell -NoProfile -ExecutionPolicy Bypass -File D:\project\mod\tools\build_md_final.ps1 `
#     -PrunedFbx D:\project\mod\work\builds\denim_skirt_md_v1\merged_pruned.fbx `
#     -BaseColorPng D:\project\mod\work\builds\denim_skirt_md_v1\tex\T_MD_Denim_BC.png `
#     -NormalPng D:\project\mod\work\builds\denim_skirt_md_v1\tex\T_MD_Denim_N.png `
#     -WorkDir D:\project\mod\work\builds\denim_skirt_md_v1\ue_pack `
#     -PackName zzz_Akane_MDDenimSkirt_f2_999_P

param(
    [Parameter(Mandatory = $true)][string]$PrunedFbx,
    [Parameter(Mandatory = $true)][string]$BaseColorPng,
    [string]$NormalPng = '',
    [Parameter(Mandatory = $true)][string]$WorkDir,
    [string]$PackName = 'zzz_Akane_MDGarment_f2_999_P',
    [string]$MicName = 'MIC_Custom_MDGarment',
    [string]$BcAssetName = 'T_MD_Garment_BC',
    [string]$NAssetName = 'T_MD_Garment_N'
)

$ErrorActionPreference = 'Stop'

$tools = 'D:\project\mod\tools'
$master = 'D:\project\mod\work\base_master'
$py = "$tools\blender\blender-4.5.16-windows-x64\4.5\python\bin\python.exe"
$addon = "$tools\blender\blender-4.5.16-windows-x64\4.5\scripts\addons_core\io_scene_fbx"
$sa = 'D:\project\mod\work\UE_Project\HT\SourceAssets'
$engine = "$tools\NTE-UE5.6-custom\Engine\Binaries\Win64\UnrealEditor-Cmd.exe"
$project = 'D:\project\mod\work\UE_Project\HT\HT.uproject'
$ddc = 'D:\project\mod\work\UE_DDC'
$cookedF2 = 'D:\project\mod\work\UE_Project\HT\Saved\Cooked\Windows\HT\Content\Characters\Player\057_Akane_fashion2'
$cookedF3 = 'D:\project\mod\work\UE_Project\HT\Saved\Cooked\Windows\HT\Content\Characters\Player\057_Akane_fashion3'
$dn = "$tools\dotnet10\dotnet.exe"
$mv = "$tools\meshverify\bin\Debug\net10.0\meshverify.dll"
$mp = "$tools\morphprobe\bin\Debug\net10.0\morphprobe.dll"

$env:TEMP = 'D:\project\mod\work\ue_temp'; $env:TMP = $env:TEMP
$env:DOTNET_CLI_HOME = 'D:\project\mod\work\dotnet_temp'
$env:NUGET_PACKAGES = 'D:\project\mod\tools\nuget-packages'
$env:MD_GARMENT_BC = $BaseColorPng
$env:MD_GARMENT_N = $NormalPng
$env:MD_GARMENT_MIC = $MicName
$env:MD_GARMENT_BC_NAME = $BcAssetName
$env:MD_GARMENT_N_NAME = $NAssetName
$env:MD_FIXUP_REPORT = "$WorkDir\fixup_report.txt"

if (-not (Test-Path $PrunedFbx)) { throw "PrunedFbx not found: $PrunedFbx" }
if (-not (Test-Path $BaseColorPng)) { throw "BaseColorPng not found: $BaseColorPng" }

New-Item -ItemType Directory -Force -Path "$WorkDir\patch", "$WorkDir\pack" | Out-Null

Write-Host "=== 1) FBX: drop Armature Null NodeAttribute only (keep Model) ==="
Copy-Item $PrunedFbx "$WorkDir\patch\in.fbx" -Force
& $py "$addon\fbx2json.py" "$WorkDir\patch\in.fbx" 2>&1 | Select-Object -Last 1
$drop = @'
import io, json, sys
sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", errors="replace")
src, dst = sys.argv[1], sys.argv[2]
root = json.load(io.open(src, encoding="ascii", errors="xmlcharrefreplace"))
uid_del = None
for n in root:
    if n[0] != "Objects":
        continue
    keep = []
    for o in n[3]:
        if o[0] == "NodeAttribute" and len(o[1]) > 2 and o[1][2] == "Null":
            uid_del = o[1][0]; print("DROP NodeAttribute", o[1][1]); continue
        keep.append(o)
    n[3][:] = keep
if uid_del is None: print("!! no Null NodeAttribute"); sys.exit(2)
for n in root:
    if n[0] == "Connections":
        before = len(n[3])
        n[3][:] = [c for c in n[3] if not (isinstance(c[1], list) and len(c[1]) >= 2 and c[1][-1] == uid_del)]
        print("CONN removed", before - len(n[3]))
json.dump(root, io.open(dst, "w", encoding="ascii", errors="xmlcharrefreplace"))
print("WROTE", dst)
'@
$dropPy = "$WorkDir\patch\drop_attr.py"
[System.IO.File]::WriteAllText($dropPy, $drop, (New-Object System.Text.UTF8Encoding($false)))
& $py $dropPy "$WorkDir\patch\in.json" "$WorkDir\patch\noattr.json" 2>&1 | Select-Object -Last 3
& $py "$addon\json2fbx.py" "$WorkDir\patch\noattr.json" 2>&1 | Select-Object -Last 1
Copy-Item "$WorkDir\patch\noattr.fbx" "$sa\player_057_Akane_fashion3_skin.fbx" -Force

$base = @($project, '-unattended', '-nop4', '-NullRHI', '-stdout', '-DDC=NoZenLocalFallback', "-LocalDataCachePath=$ddc", '-UTF8Output')

Write-Host "=== 2) UE Import (rotation 0 / uniform scale 0.01) ==="
$prev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
& $engine @base -run=pythonscript "-Script=$sa\ImportAkaneF2MorphRaw.py" *> "$WorkDir\import.log"
$impExit = $LASTEXITCODE
$ErrorActionPreference = $prev
Get-Content "$WorkDir\import.log" | Select-String -Pattern 'ASSET_OK|AKANE_F2_IMPORT_DONE|Error:' | Select-Object -Last 5 | ForEach-Object { "    " + $_.Line.Trim() }
if ($impExit -ne 0) {
    Write-Host "FAILED: UE Import failed (exit=$impExit)"
    Get-Content "$WorkDir\import.log" -Tail 25
    exit 1
}

Write-Host "=== 3) UE Fixup (skeleton + 8 body slots + garment MIC) ==="
Remove-Item "$WorkDir\fixup_report.txt" -Force -ErrorAction SilentlyContinue
$prev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
& $engine @base -run=pythonscript "-Script=$sa\FixupMDGarment.py" *> "$WorkDir\fixup.log"
$fixExit = $LASTEXITCODE
$ErrorActionPreference = $prev
Get-Content "$WorkDir\fixup.log" | Select-String -Pattern 'FIXUP_MD_GARMENT DONE|Error:|Fatal' | Select-Object -Last 4 | ForEach-Object { "    " + $_.Line.Trim() }
if ($fixExit -ne 0 -or -not (Test-Path "$WorkDir\fixup_report.txt")) {
    Write-Host "FAILED: UE Fixup failed (exit=$fixExit)"
    Get-Content "$WorkDir\fixup.log" -Tail 30
    exit 1
}
Get-Content "$WorkDir\fixup_report.txt" | ForEach-Object { "    " + $_ }

Write-Host "=== 4) UE Cook (-unversioned) ==="
$meshUa = "$cookedF2\player_057_Akane_fashion2_skin.uasset"
$meshUe = "$cookedF2\player_057_Akane_fashion2_skin.uexp"
Remove-Item $meshUa, $meshUe -Force -ErrorAction SilentlyContinue
$prev = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
& $engine $project -run=Cook -TargetPlatform=Windows -unattended -nop4 -NullRHI -stdout -DDC=NoZenLocalFallback "-LocalDataCachePath=$ddc" -UTF8Output -unversioned *> "$WorkDir\cook.log"
$cookExit = $LASTEXITCODE
$ErrorActionPreference = $prev
Get-Content "$WorkDir\cook.log" | Select-String -Pattern 'Success - |Error:' | Select-Object -Last 4 | ForEach-Object { "    " + $_.Line.Trim() }
if ($cookExit -ne 0 -or -not (Test-Path $meshUa)) {
    Write-Host "FAILED: cook failed (exit=$cookExit)"
    Get-Content "$WorkDir\cook.log" -Tail 30
    exit 1
}

Write-Host "=== 5) Assemble pack ==="
if (Test-Path "$WorkDir\pack") { Remove-Item "$WorkDir\pack\*" -Recurse -Force }
$p2 = "$WorkDir\pack\HT\Content\Characters\Player\057_Akane_fashion2"
$p3 = "$WorkDir\pack\HT\Content\Characters\Player\057_Akane_fashion3\ter\cloth_ter"
New-Item -ItemType Directory -Force -Path "$p2\ter\cloth_ter", $p3 | Out-Null

Copy-Item $meshUa $p2 -Force
Copy-Item $meshUe $p2 -Force
foreach ($ext in @('.uasset', '.uexp')) {
    $f = "$cookedF2\ter\cloth_ter\MIC_SkinBody$ext"
    if (Test-Path $f) { Copy-Item $f "$p2\ter\cloth_ter" -Force }
}
foreach ($suf in @('d', 'id', 'm', 'n')) {
    foreach ($ext in @('.uasset', '.uexp', '.ubulk')) {
        $f = "$master\skin_tex\T_player_057_Akane_fashion2_01_$suf$ext"
        if (Test-Path $f) { Copy-Item $f "$p2\ter\cloth_ter" -Force }
    }
}
$gAssets = @($MicName, $BcAssetName)
if (-not [string]::IsNullOrWhiteSpace($NormalPng)) { $gAssets += $NAssetName }
foreach ($n in $gAssets) {
    foreach ($ext in @('.uasset', '.uexp', '.ubulk')) {
        $f = "$cookedF3\ter\cloth_ter\$n$ext"
        if (Test-Path $f) { Copy-Item $f $p3 -Force }
    }
}
Get-ChildItem "$WorkDir\pack" -Recurse -File | Select-Object @{n='rel';e={$_.FullName.Substring("$WorkDir\pack".Length+1)}}, Length | Format-Table -AutoSize | Out-String -Width 130

Write-Host "=== 6) retoc to-zen + 347B pak stub ==="
$outDir = "$WorkDir\container"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Remove-Item "$outDir\*" -Force -ErrorAction SilentlyContinue
& "$tools\retoc.exe" to-zen --version UE5_6 "$WorkDir\pack" "$outDir\$PackName.utoc" 2>&1 | Select-Object -Last 3
Copy-Item "$master\stub_999_P.pak" "$outDir\$PackName.pak" -Force
Get-ChildItem $outDir -File | Select-Object Name, Length | Format-Table -AutoSize | Out-String -Width 100

Write-Host "=== 7) Self-checks (meshverify + morphprobe) ==="
$pkg = 'HT/Content/Characters/Player/057_Akane_fashion2/player_057_Akane_fashion2_skin'
$micSkin = 'HT/Content/Characters/Player/057_Akane_fashion2/ter/cloth_ter/MIC_SkinBody'
$micGar = "HT/Content/Characters/Player/057_Akane_fashion3/ter/cloth_ter/$MicName"
& $dn $mv validate $outDir $pkg "$WorkDir\val.txt" | Out-Null
& $dn $mv poses $outDir $pkg "$WorkDir\poses.txt" | Out-Null
& $dn $mv ver $outDir $pkg "$WorkDir\ver.txt" | Out-Null
& $dn $mv mic $outDir $micSkin "$WorkDir\mic_skin.txt" | Out-Null
& $dn $mv mic $outDir $micGar "$WorkDir\mic_garment.txt" | Out-Null

Write-Host "--- validate ---"
Get-Content "$WorkDir\val.txt" | Select-String -Pattern 'bones=|sections=|trisSum=|activeBones=|zeroWeightVerts=|vert0\.Pos|morphBatches'
Write-Host "--- poses (root) ---"
Get-Content "$WorkDir\poses.txt" | Select-Object -First 3
Write-Host "--- ver ---"
Get-Content "$WorkDir\ver.txt" | Select-String -Pattern 'bUnversioned'
Write-Host "--- mic_skin ---"
Get-Content "$WorkDir\mic_skin.txt" | Select-String -Pattern 'Parent|BaseColor|ID_Tex|LightMap|NomralMap'
Write-Host "--- mic_garment ---"
Get-Content "$WorkDir\mic_garment.txt" | Select-String -Pattern 'Parent|BaseColor|NomralMap'
Write-Host "--- morphprobe ---"
& $dn $mp $outDir $pkg | Select-String -Pattern 'MorphData=|sampled='

Write-Host "BUILD_MD_FINAL_DONE"
