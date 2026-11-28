#requires -Version 5.1
param(
    [Parameter(Mandatory=$true)][string]$Tag,
    [Parameter(Mandatory=$true)][string]$FbxPath
)
$ErrorActionPreference = 'Stop'

$tools   = 'D:\project\mod\tools'
$engine  = "$tools\NTE-UE5.6-custom\Engine\Binaries\Win64\UnrealEditor-Cmd.exe"
$blender = "$tools\blender\blender-4.5.16-windows-x64\blender.exe"
$py      = "$tools\blender\blender-4.5.16-windows-x64\4.5\python\bin\python.exe"
$addon   = "$tools\blender\blender-4.5.16-windows-x64\4.5\scripts\addons_core\io_scene_fbx"
$project = 'D:\project\mod\work\UE_Project\HT\HT.uproject'
$ddc     = 'D:\project\mod\work\UE_DDC'
$sa      = 'D:\project\mod\work\UE_Project\HT\SourceAssets'
$env:TEMP = 'D:\project\mod\work\ue_temp'
$env:TMP  = 'D:\project\mod\work\ue_temp'
$env:DOTNET_CLI_HOME = 'D:\project\mod\tools\dotnet-home10'

$variantWork = "D:\project\mod\work\variant_$Tag"
$patchWork   = "$variantWork\fbxpatch"
New-Item -ItemType Directory -Path $patchWork -Force | Out-Null

Write-Host "[$Tag] step1: patch FBX root node"
$inFbx = "$patchWork\in.fbx"
Copy-Item $FbxPath $inFbx -Force
& $py "$addon\fbx2json.py" $inFbx 2>&1 | Out-Null
& $py "$tools\edit_fbx_json.py" "$patchWork\in.json" 2>&1 | Out-Null
Copy-Item "$patchWork\in.json" "$patchWork\noroot.json" -Force
& $py "$addon\json2fbx.py" "$patchWork\noroot.json" 2>&1 | Out-Null
Copy-Item "$patchWork\noroot.fbx" "$sa\player_057_Akane_fashion3_skin.fbx" -Force
Write-Host "    fbx bytes: $((Get-Item "$sa\player_057_Akane_fashion3_skin.fbx").Length)"

Write-Host "[$Tag] step2: UE import + fixup"
$base = @($project, '-unattended', '-nop4', '-NullRHI', '-DDC=NoZenLocalFallback', "-LocalDataCachePath=$ddc", '-UTF8Output')
& $engine @base -run=pythonscript "-Script=$sa\ImportAkane.py"   *> "$variantWork\ue_import.log"
if ($LASTEXITCODE -ne 0) { throw "import failed $LASTEXITCODE" }
& $engine @base -run=pythonscript "-Script=$sa\FixupAthena.py" *> "$variantWork\ue_fixup1.log"
if ($LASTEXITCODE -ne 0) { throw "fixup1 failed $LASTEXITCODE" }
& $engine @base -run=pythonscript "-Script=$sa\Fixup2.py"      *> "$variantWork\ue_fixup2.log"
if ($LASTEXITCODE -ne 0) { throw "fixup2 failed $LASTEXITCODE" }

Write-Host "[$Tag] step3: cook"
& $engine $project -run=Cook -TargetPlatform=Windows -unversioned -unattended -nop4 -NullRHI -DDC=NoZenLocalFallback "-LocalDataCachePath=$ddc" -UTF8Output *> "$variantWork\ue_cook.log"
if ($LASTEXITCODE -ne 0) { throw "cook failed $LASTEXITCODE" }
$cookDir = "D:\project\mod\work\UE_Project\HT\Saved\Cooked\Windows\HT\Content\Characters\Player\057_Akane_fashion3"
$meshUexp = Get-Item "$cookDir\player_057_Akane_fashion3_skin.uexp"
Write-Host "    cooked mesh uexp MB: $([math]::Round($meshUexp.Length/1MB,2))"

Write-Host "[$Tag] step4: assemble pack input"
$pack = "$variantWork\pack"
if (Test-Path $pack) { Remove-Item $pack -Recurse -Force }
$dstRoot = "$pack\HT\Content\Characters\Player\057_Akane_fashion3"
New-Item -ItemType Directory -Path $dstRoot -Force | Out-Null
$legacy = "D:\project\mod\work\legacy_fullmetal\HT\Content\Characters\Player\057_Akane_fashion3"
& robocopy $legacy $dstRoot /E /XF player_057_Akane_fashion3_skin.uasset player_057_Akane_fashion3_skin.uexp /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed $LASTEXITCODE" }
$whitelist = @(
    'player_057_Akane_fashion3_skin.uasset', 'player_057_Akane_fashion3_skin.uexp',
    'player_057_Akane_fashion3_skin_Skeleton.uasset', 'player_057_Akane_fashion3_skin_Skeleton.uexp',
    'Akane_Straps_Denim_Blue.uasset', 'Akane_Straps_Denim_Blue.uexp',
    'Akane_Straps_Denim_Stitch.uasset', 'Akane_Straps_Denim_Stitch.uexp',
    'Akane_Straps_Black_Webbing.uasset', 'Akane_Straps_Black_Webbing.uexp',
    'Akane_Straps_Buckle_Metal.uasset', 'Akane_Straps_Buckle_Metal.uexp',
    'Akane_Straps_Sneaker_White.uasset', 'Akane_Straps_Sneaker_White.uexp')
foreach ($f in $whitelist) {
    $s = Join-Path $cookDir $f
    if (Test-Path $s) { Copy-Item $s (Join-Path $dstRoot $f) -Force } else { throw "missing cooked file: $f" }
}
Write-Host "    pack files: $((Get-ChildItem $pack -Recurse -File).Count)"

Write-Host "[$Tag] step5: retoc pack"
$outDir = "$variantWork\mod_out"
if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
New-Item -ItemType Directory -Path $outDir | Out-Null
$container = "Akane_StrapsHotpants$($Tag)_P"
& "$tools\retoc.exe" to-zen --version UE5_6 $pack "$outDir\$container.utoc" 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { throw "to-zen failed $LASTEXITCODE" }
Write-Host "    container info:"
& "$tools\retoc.exe" info "$outDir\$container.utoc" 2>&1 | ForEach-Object { "      $_" }

Write-Host "[$Tag] step6: assemble mod dir"
$modDir = "$outDir\AU GRP - 明音凛·全金属摇滚\背带热裤-$Tag"
New-Item -ItemType Directory -Path $modDir -Force | Out-Null
Move-Item "$outDir\$container.utoc" $modDir -Force
Move-Item "$outDir\$container.ucas" $modDir -Force
if (Test-Path "$outDir\$container.pak") { Move-Item "$outDir\$container.pak" "$modDir\$container.pak.disabled" -Force }
$json = "{`n  `"Name`": `"明音凛·背带热裤-$Tag`",`n  `"Version`": `"0.5.0-$Tag`",`n  `"Author`": `"local`",`n  `"Icon`": `"`",`n  `"Optionals`": { `"Support Link`": `"`", `"Custom Image URL`": `"`" }`n}`n"
[IO.File]::WriteAllText("$modDir\mod.json", $json, (New-Object Text.UTF8Encoding($false)))
Write-Host "    mod dir: $modDir"
Get-ChildItem $modDir -File | ForEach-Object { "      {0,10}  {1}" -f $_.Length, $_.Name }
Write-Host "[$Tag] DONE"
