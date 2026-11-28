# new_build.ps1 -- start a fresh build from the read-only nude master.
# ASCII only on purpose: safe to run under Windows PowerShell 5.1 and pwsh 7.
#
#   pwsh -File D:\project\mod\tools\new_build.ps1 -Name jacket_test
#
# Creates work\builds\<Name>\ with:
#   base.fbx        copy of work\base_master\nude_master.fbx (hash verified)
#   README.txt      the build checklist for this run
# Never touches the master.

param(
    [Parameter(Mandatory = $true)][string]$Name,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

$master  = 'D:\project\mod\work\base_master'
$srcFbx  = Join-Path $master 'nude_master.fbx'
$check   = Join-Path $master 'BUILD_CHECKLIST.txt'
$buildsRoot = 'D:\project\mod\work\builds'
$dest    = Join-Path $buildsRoot $Name

if (-not (Test-Path $srcFbx)) { throw "master not found: $srcFbx" }

if (Test-Path $dest) {
    if (-not $Force) { throw "build dir already exists: $dest  (use -Force to overwrite base.fbx only)" }
} else {
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
}

$dstFbx = Join-Path $dest 'base.fbx'

# copy while clearing the read-only attribute on the copy only
Copy-Item $srcFbx $dstFbx -Force
Set-ItemProperty -Path $dstFbx -Name IsReadOnly -Value $false

$hSrc = (Get-FileHash $srcFbx -Algorithm SHA256).Hash
$hDst = (Get-FileHash $dstFbx -Algorithm SHA256).Hash
if ($hSrc -ne $hDst) { throw "hash mismatch after copy: $hSrc vs $hDst" }

$sizeMb = [math]::Round((Get-Item $dstFbx).Length / 1MB, 2)
Write-Host "OK  base.fbx copied, $sizeMb MB, sha256 $hDst"
Write-Host "OK  build dir: $dest"

$readme = Join-Path $dest 'README.txt'
Copy-Item $check $readme -Force
$stamp = "build name : $Name`r`ncreated    : $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')`r`nmaster sha : $hDst`r`n`r`n"
# prepend the header without re-encoding the existing Chinese body
$body = [System.IO.File]::ReadAllText($readme, [System.Text.Encoding]::UTF8)
[System.IO.File]::WriteAllText($readme, $stamp + $body, (New-Object System.Text.UTF8Encoding($false)))

Write-Host ""
Write-Host "next steps (see README.txt in the build dir):"
Write-Host "  1) garment geometry   tools\build_*.py  $dstFbx  <garment>  $dest\out_raw.fbx ..."
Write-Host "  2) prune morphs       tools\prune_morphs.py  $dest\out_raw.fbx  $dest\out_pruned.fbx"
Write-Host "  3) fbx node patch -> import -> fixup -> cook -unversioned -> retoc to-zen"
Write-Host "  4) self checks: meshverify validate / poses / ver / mic, morphchk, renders"
