[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $EditorPath,
    [switch] $WithoutUos
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$editor = (Resolve-Path -LiteralPath $EditorPath).Path
if (Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($editor)) -ErrorAction SilentlyContinue) {
    throw '请先关闭正在运行的团结编辑器，避免覆盖编辑器写入的项目设置。'
}
$output = Join-Path ([IO.Path]::GetTempPath()) "ColdHerLanValidation\$([guid]::NewGuid().ToString('N'))"
New-Item -Path $output -ItemType Directory | Out-Null
$player = Join-Path $output 'ColdHerLanSmoke.exe'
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

    $arguments = '-batchmode -quit -projectPath "{0}" -executeMethod ColdHer.Editor.LanDevelopmentBuild.BuildWindowsSmoke --coldher-output-player "{1}" -logFile "{2}"' -f $project, $player, $log
    $process = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $player) -or
        -not (Select-String -LiteralPath $log -SimpleMatch 'LAN_WINDOWS_BUILD_OK' -Quiet)) {
        throw "Windows 开发构建未通过，退出码 $($process.ExitCode)，检查 $log。"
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
