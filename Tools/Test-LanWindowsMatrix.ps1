[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $PlayerPath,
    [ValidateSet(2, 3, 4)] [int[]] $HumanCounts = @(2, 3, 4),
    [switch] $Score,
    [switch] $ReplaceDisconnected,
    [switch] $Timeout,
    [switch] $Permissions,
    [switch] $BufferViews
)

$ErrorActionPreference = 'Stop'
if ((@($Score, $ReplaceDisconnected, $Timeout, $Permissions, $BufferViews) | Where-Object { $_.IsPresent }).Count -gt 1) { throw '一次只运行一个专项场景。' }
if ($Timeout -or $Permissions -or $BufferViews) {
    if ($PSBoundParameters.ContainsKey('HumanCounts') -and ($HumanCounts.Count -ne 1 -or $HumanCounts[0] -ne 2)) { throw '超时、权限和视图积压场景固定为两名真人。' }
    $HumanCounts = @(2)
}
if ($ReplaceDisconnected) {
    if ($PSBoundParameters.ContainsKey('HumanCounts') -and ($HumanCounts.Count -ne 1 -or $HumanCounts[0] -ne 3)) { throw '掉线换人场景固定为三名真人起局。' }
    $HumanCounts = @(3)
}
if ($Score -and -not $PSBoundParameters.ContainsKey('HumanCounts')) { $HumanCounts = @(4) }
$player = (Resolve-Path -LiteralPath $PlayerPath).Path
$root = Join-Path ([IO.Path]::GetTempPath()) "ColdHerLanValidation\matrix-$([guid]::NewGuid().ToString('N'))"
Write-Host "同机矩阵日志目录：$root"

function Start-SmokePlayer([string] $role, [string] $nickname, [string] $runDirectory, [string] $roomTag, [int] $count) {
    $log = Join-Path $runDirectory "$nickname.log"
    $pictures = Join-Path $runDirectory $nickname
    $arguments = '--coldher-lan-smoke {0} {1} "{2}" --coldher-lan-smoke-count {3} --coldher-lan-smoke-nickname {4} --coldher-lan-id {5} -logFile "{6}" -screen-fullscreen 0 -screen-width 1280 -screen-height 800' -f $role,$roomTag,$pictures,$count,$nickname,([guid]::NewGuid()),$log
    if ($Score) { $arguments += ' --coldher-lan-smoke-score' }
    if ($ReplaceDisconnected) { $arguments += ' --coldher-lan-smoke-replace' }
    if ($Timeout) { $arguments += ' --coldher-lan-smoke-timeout' }
    if ($Permissions) { $arguments += ' --coldher-lan-smoke-permissions' }
    if ($BufferViews -and $role -eq 'guest') { $arguments += ' --coldher-lan-smoke-buffer-views' }
    $process = Start-Process -FilePath $player -ArgumentList $arguments -WindowStyle Hidden -PassThru
    [pscustomobject]@{ Process = $process; Log = $log; Nickname = $nickname }
}

foreach ($count in $HumanCounts) {
    $directory = Join-Path $root "$count-humans"
    New-Item -Path $directory -ItemType Directory -Force | Out-Null
    $tag = 'matrix-' + [guid]::NewGuid().ToString('N').Substring(0, 10)
    $players = @()
    $departing = $null
    $replacement = $null
    try {
        for ($i = 0; $i -lt $count; $i++) {
            $role = if ($i -eq 0) { 'host' } else { 'guest' }
            $nickname = if ($ReplaceDisconnected -and $i -eq 2) { 'departing-player' } else { "contestant-$i" }
            $entry = Start-SmokePlayer $role $nickname $directory $tag $count
            $players += $entry
            if ($nickname -eq 'departing-player') { $departing = $entry }
        }

        $seconds = if ($Score) { 285 } elseif ($Permissions) { 45 } else { 185 }
        $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
        do {
            $remaining = 0
            foreach ($entry in $players) {
                $entry.Process.Refresh()
                if (-not $entry.Process.HasExited) { $remaining++; continue }
                if ($entry.Process.ExitCode -ne 0) { throw "玩家退出码 $($entry.Process.ExitCode)，查看 $($entry.Log)。" }
            }
            if ($ReplaceDisconnected -and $null -eq $replacement -and $departing.Process.HasExited) {
                if (-not (Select-String -LiteralPath $departing.Log -Pattern '^LAN_SMOKE_DISCONNECT ' -Quiet)) {
                    throw '客机退出时没有待处理的牌局决策。'
                }
                if (Select-String -LiteralPath $players[0].Log -Pattern '^LAN_SMOKE_ROUND host 1 ' -Quiet) {
                    $replacement = Start-SmokePlayer 'guest' 'replacement-player' $directory $tag $count
                    $players += $replacement
                    $remaining++
                }
            }
            if ($remaining -gt 0) { Start-Sleep -Milliseconds 400 }
        } while ($remaining -gt 0 -and [DateTime]::UtcNow -lt $deadline)
        if ($remaining -gt 0) { throw "等待 $count 真人席位的对战验收超时。" }
        if ($ReplaceDisconnected -and $null -eq $replacement) { throw '掉线后没有完成第一局并接纳新客机。' }

        if ($Permissions) {
            $hostLog = @(Get-Content -LiteralPath $players[0].Log)
            $guestLog = @(Get-Content -LiteralPath $players[1].Log)
            if ('LAN_SMOKE_PERMISSION_KICK' -notin $hostLog -or 'LAN_SMOKE_PERMISSION_BAN' -notin $hostLog -or
                'LAN_SMOKE_PERMISSION_REJECTED' -notin $guestLog -or 'LAN_SMOKE_PERMISSION_RECREATED' -notin $guestLog -or
                -not ($hostLog -match '^LAN_SMOKE_OK host ') -or -not ($guestLog -match '^LAN_SMOKE_OK guest ')) {
                throw '缺少踢出、拉黑拒绝或重建房的实测记录。'
            }
            Write-Output '权限验证通过：未勾选允许改名重进，勾选拉黑仅当前房拒绝，重建后相同身份加入成功。'
            continue
        }

        $reference = $null
        $takeover = $null
        $championLine = $null
        $timeoutLine = $null
        $seats = @()
        $ai = 4 - $count
        foreach ($entry in $players) {
            if ($entry -eq $departing) { continue }
            $lines = @(Get-Content -LiteralPath $entry.Log)
            $rounds = @($lines | Where-Object { $_ -match '^LAN_SMOKE_ROUND ' } | ForEach-Object { $_ -replace '^LAN_SMOKE_ROUND (host|guest) ', '' })
            $rosters = @($lines | Where-Object { $_ -match '^LAN_SMOKE_ROSTER ' })
            $success = @($lines | Where-Object { $_ -match '^LAN_SMOKE_OK ' })
            $expectedRounds = if ($entry -eq $replacement) { 1 } else { 2 }
            if ($rounds.Count -lt $expectedRounds -or (-not $Score -and $rounds.Count -ne $expectedRounds) -or $rosters.Count -ne $rounds.Count -or $success.Count -ne 1) {
                throw "缺少结算、补位或退房记录，查看 $($entry.Log)。"
            }
            for ($r = 0; $r -lt $rosters.Count; $r++) {
                $humans = if ($ReplaceDisconnected -and $entry -ne $replacement -and $r -eq 0) { 2 } else { $count }
                if ($rosters[$r] -notmatch "^LAN_SMOKE_ROSTER local=\d humans=$humans ai=$(4 - $humans)$") { throw '真人和 AI 的数量与预期不一致。' }
            }
            if ($null -eq $reference) { $reference = $rounds }
            else {
                $expected = if ($entry -eq $replacement) { @($reference[1]) } else { $reference }
                if (Compare-Object $expected $rounds -SyncWindow 0) { throw "$count 真人席位的各端结算不一致。" }
            }
            if ($ReplaceDisconnected) {
                if ($entry -ne $replacement) {
                    $reports = @($lines | Where-Object { $_ -match '^LAN_SMOKE_TAKEOVER seat=\d avatar=\S+$' })
                    if ($reports.Count -ne 1) { throw "缺少同座位同角色接管记录，查看 $($entry.Log)。" }
                    if ($null -eq $takeover) { $takeover = $reports[0] }
                    elseif ($takeover -ne $reports[0]) { throw '各端接管的座位或角色不一致。' }
                }
                $replaced = $takeover -replace '^LAN_SMOKE_TAKEOVER seat=(\d) .*', 'LAN_SMOKE_REPLACED seat=$1'
                if ($replaced -notin $lines) { throw "新客机未占用空出座位，查看 $($entry.Log)。" }
            }
            if ($Score) {
                $champions = @($lines | Where-Object { $_ -match '^LAN_SMOKE_SCORE_DONE ' })
                if ($champions.Count -ne 1) { throw "积分赛没有验证最终榜单，查看 $($entry.Log)。" }
                if ($null -eq $championLine) { $championLine = $champions[0] }
                elseif ($championLine -ne $champions[0]) { throw '各端最终冠军榜不一致。' }
            }
            if ($Timeout -and $entry.Nickname -eq 'contestant-1') {
                $waits = @($lines | Where-Object { $_ -match '^LAN_SMOKE_TIMEOUT_WAIT ' })
                $plays = @($lines | Where-Object { $_ -match '^LAN_SMOKE_TIMEOUT_PLAY ' })
                $recoveries = @($lines | Where-Object { $_ -match '^LAN_SMOKE_TIMEOUT_RECOVERED ' })
                if ($waits.Count -ne 1 -or $plays.Count -ne 1 -or $recoveries.Count -ne 1) { throw '缺少一次超时代选与下一回合真人操作的证据。' }
                $timeoutLine = $plays[0]
            }
            if ($BufferViews -and $entry.Nickname -eq 'contestant-1') {
                $buffers = @($lines -eq 'LAN_SMOKE_BUFFER_VIEWS')
                $targets = @($lines -match '^LAN_SMOKE_TARGET ')
                if ($buffers.Count -ne 2 -or $targets.Count -ne 2 -or
                    $targets[0] -ne 'LAN_SMOKE_TARGET round=1 local=1 target=0' -or
                    $targets[1] -ne 'LAN_SMOKE_TARGET round=2 local=1 target=0') {
                    throw "缺少视图积压后两局三维怀疑的房主裁定，查看 $($entry.Log)。"
                }
            }
            $local = @($rosters | ForEach-Object { [int]($_ -replace '^LAN_SMOKE_ROSTER local=(\d) .*', '$1') } | Select-Object -Unique)
            if ($local.Count -ne 1) { throw "两局之间本机逻辑座位变化，查看 $($entry.Log)。" }
            $seats += $local[0]
        }
        if (Compare-Object @(0..($count - 1)) @($seats | Sort-Object)) { throw '真人席位重复或缺失。' }
        $mode = if ($Score) { '积分模式' } else { '自由模式' }
        if ($ReplaceDisconnected) {
            Write-Output '自由模式掉线换人：第一局剩余两端、第二局三端结算均一致，房主关闭后客机回列表。'
        } else {
            Write-Output "$mode，$count 真人 + $ai AI：$($reference.Count) 局，$count 端结算一致，房主关闭后客机回列表。"
        }
        $reference | Write-Output
        if ($Score) { $championLine | Write-Output }
        if ($ReplaceDisconnected) { $takeover | Write-Output; Write-Output '新客机以零分身份加入第二局。' }
        if ($Timeout) { $timeoutLine | Write-Output; Write-Output '超时代选后真人下一回合正常提交，两局均完成。' }
        if ($BufferViews) { Write-Output '两局均模拟了客机长帧，并核对了房主裁定的三维怀疑目标。' }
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
