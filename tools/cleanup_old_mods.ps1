# cleanup_old_mods.ps1 -- Remove obsolete self-made mod versions from AuroraMods and out/.
# Keeps current MD denim skirt v0.3.0, nude baseline, and third-party community mods.
# ASCII only on purpose.
$ErrorActionPreference = 'Stop'

$groupName = "AU GRP - " + [char]0x660E + [char]0x97F3 + [char]0x51DB
$akane = [char]0x660E + [char]0x97F3 + [char]0x51DB
$jacket = [char]0x6821 + [char]0x670D + [char]0x5916 + [char]0x5957
$f5wrap = "fashion5" + [char]0x53BB + [char]0x88F9 + [char]0x80F8
$skirt = "MD" + [char]0x725B + [char]0x4ED4 + [char]0x77ED + [char]0x88D9

$gameGroup = Join-Path "G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks\AuroraMods" $groupName
$outGroup  = Join-Path "D:\project\mod\out" $groupName

$dropGame = @(
    "$akane-$f5wrap",
    "$akane-$jacket(fashion2)-v1.5.0",
    "$akane-$jacket(fashion2)-v1.6.0",
    "$akane-$jacket(fashion2)-v1.7.0",
    "$akane-$skirt(fashion2)-v0.1.0",
    "$akane-$skirt(fashion2)-v0.2.0"
)

Write-Host "=== Cleaning obsolete self-made mods in AuroraMods ==="
$freedGame = 0
foreach ($nm in $dropGame) {
    $p = Join-Path $gameGroup $nm
    if (Test-Path $p) {
        $sz = (Get-ChildItem $p -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum
        Remove-Item $p -Recurse -Force
        $freedGame += $sz
        Write-Host ("  REMOVED game: {0} ({1:N1} MB)" -f $nm, ($sz / 1MB))
    }
}

Write-Host "=== Cleaning obsolete versions in out/ ==="
$freedOut = 0
foreach ($nm in @("$akane-$skirt(fashion2)-v0.1.0", "$akane-$skirt(fashion2)-v0.2.0")) {
    $p = Join-Path $outGroup $nm
    if (Test-Path $p) {
        $sz = (Get-ChildItem $p -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum
        Remove-Item $p -Recurse -Force
        $freedOut += $sz
        Write-Host ("  REMOVED out : {0} ({1:N1} MB)" -f $nm, ($sz / 1MB))
    }
}

Write-Host ("Total freed: game={0:N1} MB, out={1:N1} MB" -f ($freedGame / 1MB), ($freedOut / 1MB))

Write-Host "=== Remaining AuroraMods ==="
Get-ChildItem $gameGroup -Directory | ForEach-Object {
    $paks = Get-ChildItem $_.FullName -File | Where-Object { $_.Name -match '\.pak(\.disabled)?$' } | Select-Object -ExpandProperty Name
    $status = if ($paks -match '\.pak$') { 'ENABLED' } else { 'disabled' }
    [PSCustomObject]@{ Status = $status; ModDir = $_.Name }
} | Format-Table -AutoSize

Write-Host "=== Remaining out/ ==="
Get-ChildItem $outGroup -Directory | Select-Object Name | Format-Table -AutoSize
Write-Host "CLEANUP_OLD_MODS_DONE"
