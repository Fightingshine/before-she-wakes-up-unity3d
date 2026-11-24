[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $PlayerPath,
    [ValidateSet(2, 3, 4)] [int[]] $HumanCounts = @(2, 3, 4),
    [switch] $Score
)

$ErrorActionPreference = 'Stop'
if ($Score -and -not $PSBoundParameters.ContainsKey('HumanCounts')) { $HumanCounts = @(4) }
$player = (Resolve-Path -LiteralPath $PlayerPath).Path
$root = Join-Path ([IO.Path]::GetTempPath()) "ColdHerLanValidation\matrix-$([guid]::NewGuid().ToString('N'))"
Write-Host "同机矩阵日志目录：$root"

foreach ($count in $HumanCounts) {
    $directory = Join-Path $root "$count-humans"
    New-Item -Path $directory -ItemType Directory -Force | Out-Null
    $tag = 'matrix-' + [guid]::NewGuid().ToString('N').Substring(0, 10)
    $players = @()
    try {
        for ($i = 0; $i -lt $count; $i++) {
            $role = if ($i -eq 0) { 'host' } else { 'guest' }
            $log = Join-Path $directory "player-$i.log"
            $pictures = Join-Path $directory "player-$i"
            $arguments = '--coldher-lan-smoke {0} {1} "{2}" --coldher-lan-smoke-count {3} --coldher-lan-smoke-nickname contestant-{4} --coldher-lan-id {5} -logFile "{6}" -screen-fullscreen 0 -screen-width 1280 -screen-height 800' -f $role,$tag,$pictures,$count,$i,([guid]::NewGuid()),$log
            if ($Score) { $arguments += ' --coldher-lan-smoke-score' }
            $process = Start-Process -FilePath $player -ArgumentList $arguments -WindowStyle Hidden -PassThru
            $players += [pscustomobject]@{ Process = $process; Log = $log }
        }

        $seconds = if ($Score) { 285 } else { 185 }
        $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
        do {
            $remaining = 0
            foreach ($entry in $players) {
                $entry.Process.Refresh()
                if (-not $entry.Process.HasExited) { $remaining++; continue }
                if ($entry.Process.ExitCode -ne 0) { throw "玩家退出码 $($entry.Process.ExitCode)，查看 $($entry.Log)。" }
            }
            if ($remaining -gt 0) { Start-Sleep -Milliseconds 400 }
        } while ($remaining -gt 0 -and [DateTime]::UtcNow -lt $deadline)
        if ($remaining -gt 0) { throw "等待 $count 真人席位的对战验收超时。" }

        $reference = $null
        $championLine = $null
        $seats = @()
        $ai = 4 - $count
        foreach ($entry in $players) {
            $lines = @(Get-Content -LiteralPath $entry.Log)
            $rounds = @($lines | Where-Object { $_ -match '^LAN_SMOKE_ROUND ' } | ForEach-Object { $_ -replace '^LAN_SMOKE_ROUND (host|guest) ', '' })
            $rosters = @($lines | Where-Object { $_ -match "^LAN_SMOKE_ROSTER local=\d humans=$count ai=$ai$" })
            $success = @($lines | Where-Object { $_ -match '^LAN_SMOKE_OK ' })
            if ($rounds.Count -lt 2 -or (-not $Score -and $rounds.Count -ne 2) -or $rosters.Count -ne $rounds.Count -or $success.Count -ne 1) {
                throw "缺少结算、补位或退房记录，查看 $($entry.Log)。"
            }
            if ($null -eq $reference) { $reference = $rounds }
            elseif (Compare-Object $reference $rounds -SyncWindow 0) { throw "$count 真人席位的各端结算不一致。" }
            if ($Score) {
                $champions = @($lines | Where-Object { $_ -match '^LAN_SMOKE_SCORE_DONE ' })
                if ($champions.Count -ne 1) { throw "积分赛没有验证最终榜单，查看 $($entry.Log)。" }
                if ($null -eq $championLine) { $championLine = $champions[0] }
                elseif ($championLine -ne $champions[0]) { throw '各端最终冠军榜不一致。' }
            }
            $local = @($rosters | ForEach-Object { [int]($_ -replace '^LAN_SMOKE_ROSTER local=(\d) .*', '$1') } | Select-Object -Unique)
            if ($local.Count -ne 1) { throw "两局之间本机逻辑座位变化，查看 $($entry.Log)。" }
            $seats += $local[0]
        }
        if (Compare-Object @(0..($count - 1)) @($seats | Sort-Object)) { throw '真人席位重复或缺失。' }
        $mode = if ($Score) { '积分模式' } else { '自由模式' }
        Write-Output "$mode，$count 真人 + $ai AI：$($reference.Count) 局，$count 端结算一致，房主关闭后客机回列表。"
        $reference | Write-Output
        if ($Score) { $championLine | Write-Output }
    } finally {
        foreach ($entry in $players) {
            $proc = $entry.Process
            $proc.Refresh()
            if (-not $proc.HasExited) {
                Stop-Process -InputObject $proc
                Wait-Process -InputObject $proc -ErrorAction SilentlyContinue
            }
        }
    }
}
