# build_nude_final.ps1 -- prune -> fbx patch -> import -> fixup -> cook -> pack -> retoc
# ASCII only on purpose (safe under Windows PowerShell 5.1).
param(
  [string]$MeshFbx = 'D:\project\mod\work\base_master\nude_master.fbx',
  [string]$W = 'D:\project\mod\work\builds\nude_f2',
  [string]$PackName = 'zzz_Akane_NudeBody_f2_999_P'
)
$ErrorActionPreference = 'Stop'
$tools='D:\project\mod\tools'
$master='D:\project\mod\work\base_master'
$bl="$tools\blender\blender-4.5.16-windows-x64\blender.exe"
$py="$tools\blender\blender-4.5.16-windows-x64\4.5\python\bin\python.exe"
$addon="$tools\blender\blender-4.5.16-windows-x64\4.5\scripts\addons_core\io_scene_fbx"
$sa='D:\project\mod\work\UE_Project\HT\SourceAssets'
$engine="$tools\NTE-UE5.6-custom\Engine\Binaries\Win64\UnrealEditor-Cmd.exe"
$project='D:\project\mod\work\UE_Project\HT\HT.uproject'
$ddc='D:\project\mod\work\UE_DDC'
$cooked='D:\project\mod\work\UE_Project\HT\Saved\Cooked\Windows\HT\Content\Characters\Player\057_Akane_fashion2'
$whitelist="$master\game_morph_whitelist.txt"
$env:TEMP='D:\project\mod\work\ue_temp'; $env:TMP=$env:TEMP
$env:BLENDER_USER_CONFIG='D:\project\mod\work\blender_user\config'
$env:BLENDER_USER_SCRIPTS='D:\project\mod\work\blender_user\scripts'
$env:NUDE_FIXUP_REPORT="$W\fixup_report.txt"
New-Item -ItemType Directory -Force -Path "$W\patch","$W\pack" | Out-Null

Write-Host "=== 0) prune morphs (whitelist 133, snap 0.01cm)"
& $bl -b --factory-startup --python "$tools\prune_morphs.py" -- $MeshFbx "$W\pruned.fbx" $whitelist 0.01 ROOT 'ARMATURE,MESH' *> "$W\prune.log"
Get-Content "$W\prune.log" | Select-String -Pattern 'WHITELIST|IMPORTED|REMOVED|KEPT|EXPORT|Error' | Select-Object -Last 8 | ForEach-Object { "    " + $_.Line.Trim() }
if (-not (Test-Path "$W\pruned.fbx")) { Write-Host "FAILED: prune produced nothing"; Get-Content "$W\prune.log" -Tail 20; exit 1 }

Write-Host "=== 1) FBX: drop Armature NodeAttribute only (keep Model / units / axes / morph)"
Copy-Item "$W\pruned.fbx" "$W\patch\in.fbx" -Force
& $py "$addon\fbx2json.py" "$W\patch\in.fbx" 2>&1 | Select-Object -Last 1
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
$dropPy = "$W\patch\drop_attr.py"
[System.IO.File]::WriteAllText($dropPy, $drop, (New-Object System.Text.UTF8Encoding($false)))
& $py $dropPy "$W\patch\in.json" "$W\patch\noattr.json" 2>&1 | Select-Object -Last 3
& $py "$addon\json2fbx.py" "$W\patch\noattr.json" 2>&1 | Select-Object -Last 1
Copy-Item "$W\patch\noattr.fbx" "$sa\player_057_Akane_fashion3_skin.fbx" -Force

$base=@($project,'-unattended','-nop4','-NullRHI','-DDC=NoZenLocalFallback',"-LocalDataCachePath=$ddc",'-UTF8Output')
Write-Host "=== 2) import (rotation 0 / uniform scale 0.01)"
& $engine @base -run=pythonscript "-Script=$sa\ImportAkaneF2MorphRaw.py" *> "$W\import.log"
Get-Content "$W\import.log" | Select-String -Pattern 'ASSET_OK|Error:' | Select-Object -Last 4 | ForEach-Object { $_.Line.Trim() }

Write-Host "=== 3) fixup (skeleton + 8 slots + 4 skin texture params)"
& $engine @base -run=pythonscript "-Script=$sa\FixupNudeF2.py" *> "$W\fixup.log"
Get-Content "$W\fixup.log" | Select-String -Pattern 'FIXUP_NUDE_F2 DONE|Error:' | Select-Object -Last 3 | ForEach-Object { $_.Line.Trim() }
if (Test-Path "$W\fixup_report.txt") {
  Get-Content "$W\fixup_report.txt" | Select-String -Pattern '父材质|skin MIC|verify|slot[0-9]' | ForEach-Object { "   " + $_.Line.Trim() }
}

Write-Host "=== 4) cook (unversioned)"
& $engine $project -run=Cook -TargetPlatform=Windows -unattended -nop4 -NullRHI -DDC=NoZenLocalFallback "-LocalDataCachePath=$ddc" -UTF8Output -unversioned *> "$W\cook.log"
Get-Content "$W\cook.log" | Select-String -Pattern 'Success - |Error:' | Select-Object -Last 3 | ForEach-Object { $_.Line.Trim() }
$meshUa = "$cooked\player_057_Akane_fashion2_skin.uasset"
$meshUe = "$cooked\player_057_Akane_fashion2_skin.uexp"
Write-Host ("    mesh uasset={0} uexp={1}" -f (Get-Item $meshUa).Length, (Get-Item $meshUe).Length)

Write-Host "=== 5) assemble clean nude pack (mesh + MIC_SkinBody + 4 author skin textures only)"
if (Test-Path "$W\pack") { Remove-Item "$W\pack\*" -Recurse -Force }
$dstMesh = "$W\pack\HT\Content\Characters\Player\057_Akane_fashion2"
$dstTex = Join-Path $dstMesh 'ter\cloth_ter'
New-Item -ItemType Directory -Force -Path $dstTex | Out-Null
Copy-Item $meshUa $dstMesh -Force
Copy-Item $meshUe $dstMesh -Force
foreach ($ext in @('.uasset','.uexp')) {
  $f = "$cooked\ter\cloth_ter\MIC_SkinBody$ext"
  if (Test-Path $f) { Copy-Item $f $dstTex -Force; Write-Host "    cooked MIC_SkinBody$ext" }
}
foreach ($suf in @('d','id','m','n')) {
  foreach ($ext in @('.uasset','.uexp','.ubulk')) {
    $f = "$master\skin_tex\T_player_057_Akane_fashion2_01_$suf$ext"
    if (Test-Path $f) { Copy-Item $f $dstTex -Force } else { Write-Host "    !! missing $f" }
  }
}
Get-ChildItem "$W\pack" -Recurse -File | Select-Object @{n='rel';e={$_.FullName.Substring("$W\pack".Length+1)}},Length | Format-Table -AutoSize | Out-String -Width 130

Write-Host "=== 6) retoc"
& "$tools\retoc.exe" to-zen --version UE5_6 "$W\pack" "$W\$PackName.utoc" 2>&1 | Select-Object -Last 3
Copy-Item "$master\stub_999_P.pak" "$W\$PackName.pak" -Force
Get-ChildItem $W -File | Select-Object Name,Length | Format-Table -AutoSize | Out-String -Width 100
Write-Host "BUILD_NUDE_FINAL_DONE"
