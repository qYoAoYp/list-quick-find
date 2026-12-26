param(
    [Parameter(Mandatory = $true)][string]$Installer,
    [Parameter(Mandatory = $true)][string]$SourceExe
)
$ErrorActionPreference = 'Stop'
function Invoke-Setup([string[]]$SetupArgs) {
    $quoted = @()
    foreach ($a in $SetupArgs) {
        if ($a -match '[\s"]') { $quoted += ('"' + $a.Replace('"', '\"') + '"') } else { $quoted += $a }
    }
    $proc = Start-Process -FilePath $Installer -ArgumentList ($quoted -join ' ') -Wait -PassThru -ErrorAction Stop
    return $proc.ExitCode
}
$tmp = Join-Path $env:TEMP ('ListQuickFindInstallerCheck_' + [guid]::NewGuid().ToString('N'))
try {
    $installDir = Join-Path $tmp '自定义 安装位置\清单快找'
    $desktopDir = Join-Path $tmp '桌面快捷方式测试'
    $startDir = Join-Path $tmp '开始菜单测试'
    $log = Join-Path $tmp '安装日志.txt'
    $code = Invoke-Setup @('--install', $installDir, '--desktop-dir', $desktopDir, '--start-menu-dir', $startDir, '--log-file', $log)
    if ($code -ne 0) { if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Raw -Encoding UTF8 }; throw ('静默安装失败，退出码 ' + $code) }
    if (-not (Test-Path -LiteralPath $log)) { throw '安装程序没有写测试日志。' }
    $logLines = @(Get-Content -LiteralPath $log -Encoding UTF8)
    if ($logLines.Count -eq 0 -or $logLines[0] -ne 'OK') { throw ('安装日志状态不是 OK：' + ($logLines -join ' | ')) }
    $installedExe = Join-Path $installDir '清单快找.exe'
    if (-not (Test-Path -LiteralPath $installedExe)) { throw '安装目录里没有清单快找.exe。' }
    $h1 = (Get-FileHash -LiteralPath $SourceExe -Algorithm SHA256).Hash
    $h2 = (Get-FileHash -LiteralPath $installedExe -Algorithm SHA256).Hash
    if ($h1 -ne $h2) { throw '安装后的程序和安装包内嵌的程序内容不一致。' }
    $wsh = New-Object -ComObject WScript.Shell
    $desktopShortcut = Join-Path $desktopDir '清单快找.lnk'
    if (-not (Test-Path -LiteralPath $desktopShortcut)) { throw '没有创建桌面快捷方式。' }
    $sc = $wsh.CreateShortcut($desktopShortcut)
    if (-not [string]::Equals($sc.TargetPath, $installedExe, [System.StringComparison]::OrdinalIgnoreCase)) { throw ('桌面快捷方式目标不正确：' + $sc.TargetPath) }
    if (-not [string]::Equals($sc.WorkingDirectory, $installDir, [System.StringComparison]::OrdinalIgnoreCase)) { throw ('桌面快捷方式工作目录不正确：' + $sc.WorkingDirectory) }
    if (-not $sc.IconLocation.StartsWith($installedExe, [System.StringComparison]::OrdinalIgnoreCase)) { throw ('桌面快捷方式图标位置不正确：' + $sc.IconLocation) }
    $startShortcut = Join-Path $startDir '清单快找\清单快找.lnk'
    if (-not (Test-Path -LiteralPath $startShortcut)) { throw '没有创建开始菜单快捷方式。' }
    $sc2 = $wsh.CreateShortcut($startShortcut)
    if (-not [string]::Equals($sc2.TargetPath, $installedExe, [System.StringComparison]::OrdinalIgnoreCase)) { throw ('开始菜单快捷方式目标不正确：' + $sc2.TargetPath) }
    Write-Output ('installed exe sha256=' + $h2)
    Write-Output ('desktop shortcut=' + $desktopShortcut)
    Write-Output ('start menu shortcut=' + $startShortcut)

    # Run the installer a second time into the same folder to verify overwrite/update works.
    $code = Invoke-Setup @('--install', $installDir, '--desktop-dir', $desktopDir, '--start-menu-dir', $startDir, '--log-file', $log)
    if ($code -ne 0) { throw '重复安装/覆盖安装失败。' }
    $h3 = (Get-FileHash -LiteralPath $installedExe -Algorithm SHA256).Hash
    if ($h3 -ne $h1) { throw '覆盖安装后的程序内容不一致。' }

    # Optional shortcut switches must be honored.
    $noShortcutDir = Join-Path $tmp '无快捷方式安装'
    $noDesktop = Join-Path $tmp '不应存在的桌面'
    $noStart = Join-Path $tmp '不应存在的开始菜单'
    $code = Invoke-Setup @('--install', $noShortcutDir, '--desktop-dir', $noDesktop, '--start-menu-dir', $noStart, '--no-desktop', '--no-start-menu', '--log-file', $log)
    if ($code -ne 0) { throw '关闭快捷方式选项的安装失败。' }
    if ((Test-Path -LiteralPath (Join-Path $noDesktop '清单快找.lnk')) -or (Test-Path -LiteralPath (Join-Path $noStart '清单快找\清单快找.lnk'))) { throw '关闭快捷方式选项后仍然创建了快捷方式。' }
    if (-not (Test-Path -LiteralPath (Join-Path $noShortcutDir '清单快找.exe'))) { throw '关闭快捷方式后程序本体没有安装。' }
    Write-Output 'installer silent check passed'
}
finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
