[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $EditorPath,
    [ValidateSet('Windows', 'Android')] [string] $Platform = 'Windows',
    [switch] $WithoutUos
)

$ErrorActionPreference = 'Stop'
$Platform = if ($Platform -eq 'Android') { 'Android' } else { 'Windows' }
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$editor = (Resolve-Path -LiteralPath $EditorPath).Path
if (Test-Path -LiteralPath (Join-Path $project 'Temp/UnityLockfile')) {
    throw '本项目已被团结编辑器锁定，请关闭打开本项目的编辑器后再构建。'
}
if ($Platform -eq 'Android') {
    $module = Join-Path (Split-Path -Parent $editor) 'Data/PlaybackEngines/AndroidPlayer'
    if (-not (Test-Path -LiteralPath $module -PathType Container)) {
        throw '当前团结编辑器缺少 Android Build Support，请安装与项目版本匹配的模块。'
    }
}
$output = Join-Path ([IO.Path]::GetTempPath()) "ColdHerLanValidation\$([guid]::NewGuid().ToString('N'))"
New-Item -Path $output -ItemType Directory | Out-Null
$extension = if ($Platform -eq 'Android') { 'apk' } else { 'exe' }
$player = Join-Path $output "ColdHerLanSmoke.$extension"
$log = Join-Path $output 'editor.log'

$protectedPaths = @(
    'Packages/manifest.json',
    'Packages/packages-lock.json',
    'ProjectSettings/ProjectSettings.asset',
    'ProjectSettings/Packages/com.unity.testtools.codecoverage/Settings.json'
)
$backups = @{}
foreach ($relative in $protectedPaths) {
    $path = Join-Path $project $relative
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
    $backup = Join-Path $output ([IO.Path]::GetFileName($path) + '.before')
    Copy-Item -LiteralPath $path -Destination $backup
    $backups[$path] = $backup
}

Write-Host "验证目录：$output"
try {
    if ($WithoutUos) {
        if (Test-Path -LiteralPath (Join-Path $project 'Assets/UOSLauncherEncrypt')) {
            throw '发现本地 UOS 加密资源，禁止使用排除 UOS 的验收模式。'
        }
        $manifest = Join-Path $project 'Packages/manifest.json'
        $config = Get-Content -Raw -LiteralPath $manifest | ConvertFrom-Json
        $config.dependencies.PSObject.Properties.Remove('cn.unity.uos.launcher')
        [IO.File]::WriteAllText($manifest, ($config | ConvertTo-Json -Depth 20) + [Environment]::NewLine)
    }

    $buildTarget = if ($Platform -eq 'Android') { 'Android' } else { 'Win64' }
    $arguments = '-batchmode -quit -projectPath "{0}" -buildTarget {1} -executeMethod ColdHer.Editor.LanDevelopmentBuild.Build{2}Smoke --coldher-output-player "{3}" -logFile "{4}"' -f $project, $buildTarget, $Platform, $player, $log
    $process = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $player) -or
        -not (Select-String -LiteralPath $log -SimpleMatch "LAN_$($Platform.ToUpperInvariant())_BUILD_OK" -Quiet)) {
        throw "$Platform 开发构建未通过，退出码 $($process.ExitCode)，检查 $log。"
    }
} finally {
    foreach ($path in $backups.Keys) {
        $backup = $backups[$path]
        if ((Get-FileHash -LiteralPath $path -ErrorAction SilentlyContinue).Hash -ne (Get-FileHash -LiteralPath $backup).Hash) {
            Copy-Item -LiteralPath $backup -Destination $path -Force
        }
        if ((Get-FileHash -LiteralPath $path).Hash -ne (Get-FileHash -LiteralPath $backup).Hash) {
            throw "文件恢复后哈希不一致：$path。备份位于 $backup。"
        }
    }
}

[pscustomobject]@{ Directory = $output; Player = $player; Log = $log }
