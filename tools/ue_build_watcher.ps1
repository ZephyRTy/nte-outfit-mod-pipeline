# ue_build_watcher.ps1 -- Local interactive-desktop job runner for Blender/UE packaging.
# Keep this window minimized in the background; the AI drops JSON jobs into work\ue_queue\pending\
# and reads logs/results from work\ue_queue\done\.
# ASCII only on purpose (safe under Windows PowerShell 5.1).

$ErrorActionPreference = 'Continue'
$Host.UI.RawUI.WindowTitle = 'NTE Mod Local Build Watcher (Keep Running)'

$qRoot   = 'D:\project\mod\work\ue_queue'
$pending = Join-Path $qRoot 'pending'
$running = Join-Path $qRoot 'running'
$done    = Join-Path $qRoot 'done'
New-Item -ItemType Directory -Force -Path $pending, $running, $done | Out-Null

# Write heartbeat so the agent knows the watcher is alive
$hbFile = Join-Path $qRoot 'watcher_alive.txt'
function Update-Heartbeat {
    $ts = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
    [System.IO.File]::WriteAllText($hbFile, "PID=$PID`r`nTIME=$ts`r`n", (New-Object System.Text.UTF8Encoding($false)))
}

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " NTE Mod Local Build Watcher is READY" -ForegroundColor Green
Write-Host " Watching : $pending"
Write-Host " Results  : $done"
Write-Host " Tip      : You can minimize this window and leave it running."
Write-Host "============================================================" -ForegroundColor Cyan

Update-Heartbeat
$tick = 0

while ($true) {
    $tick++
    if ($tick % 5 -eq 0) { Update-Heartbeat }

    $jobs = Get-ChildItem $pending -File -Filter '*.json' -ErrorAction SilentlyContinue | Sort-Object Name
    foreach ($jf in $jobs) {
        $jobId = [System.IO.Path]::GetFileNameWithoutExtension($jf.Name)
        $runPath = Join-Path $running $jf.Name
        try {
            Move-Item $jf.FullName $runPath -Force
        } catch {
            continue
        }

        $startTime = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
        $logPath = Join-Path $done "$jobId.log"
        $resPath = Join-Path $done "$jobId.result.json"

        Write-Host ""
        Write-Host "[$startTime] >>> PICKED JOB: $jobId" -ForegroundColor Yellow

        $exitCode = -1
        $errMsg = ''
        try {
            $spec = Get-Content $runPath -Raw -Encoding UTF8 | ConvertFrom-Json
            $scriptPath = [string]$spec.script
            if (-not (Test-Path $scriptPath)) {
                throw "Script not found: $scriptPath"
            }
            $psArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $scriptPath)
            if ($spec.args) {
                foreach ($a in $spec.args) { $psArgs += [string]$a }
            }
            Write-Host "    cmd: powershell $($psArgs -join ' ')"
            & powershell @psArgs 2>&1 | Tee-Object -FilePath $logPath
            $exitCode = $LASTEXITCODE
        } catch {
            $errMsg = $_.Exception.Message
            Write-Host "    ERROR: $errMsg" -ForegroundColor Red
            Add-Content -Path $logPath -Value "WATCHER_ERROR: $errMsg" -Encoding UTF8
            if ($exitCode -eq 0 -or $exitCode -eq -1) { $exitCode = 1 }
        }

        $endTime = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
        $status = if ($exitCode -eq 0) { 'OK' } else { 'FAILED' }
        $color = if ($exitCode -eq 0) { 'Green' } else { 'Red' }
        Write-Host "[$endTime] <<< JOB $status (exit=$exitCode): $jobId" -ForegroundColor $color

        $resultObj = [PSCustomObject]@{
            id        = $jobId
            status    = $status
            exitCode  = $exitCode
            startedAt = $startTime
            endedAt   = $endTime
            logPath   = $logPath
            error     = $errMsg
        }
        $resJson = $resultObj | ConvertTo-Json -Depth 4
        [System.IO.File]::WriteAllText($resPath, $resJson, (New-Object System.Text.UTF8Encoding($false)))
        Move-Item $runPath (Join-Path $done $jf.Name) -Force -ErrorAction SilentlyContinue
        Update-Heartbeat
    }

    Start-Sleep -Seconds 1
}
