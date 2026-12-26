param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$MainTitle,
    [Parameter(Mandatory = $true)][string]$PickerTitle
)
$ErrorActionPreference = 'Stop'
$code = @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class QuickFindWindowCheck
{
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    public static string[] Titles(uint pid)
    {
        List<string> result = new List<string>();
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            uint wp; GetWindowThreadProcessId(h, out wp);
            if (wp == pid && IsWindowVisible(h))
            {
                StringBuilder sb = new StringBuilder(512);
                GetWindowText(h, sb, sb.Capacity);
                if (sb.Length > 0) result.Add(sb.ToString());
            }
            return true;
        }, IntPtr.Zero);
        return result.ToArray();
    }
    public static IntPtr Find(uint pid, string title)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            uint wp; GetWindowThreadProcessId(h, out wp);
            if (wp == pid && IsWindowVisible(h))
            {
                StringBuilder sb = new StringBuilder(512);
                GetWindowText(h, sb, sb.Capacity);
                if (sb.ToString() == title) { found = h; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
    public static void Close(IntPtr h) { PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); }
}
'@
Add-Type -TypeDefinition $code

$testRoot = Join-Path $env:TEMP ('ListQuickFindStartupCheck_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot | Out-Null
$memoryFile = Join-Path $testRoot 'last-library.txt'
$saveMemoryFile = Join-Path $testRoot 'last-save-directory.txt'
$conflictMemoryFile = Join-Path $testRoot 'conflict-policy.txt'
$libraryRoot = Join-Path $testRoot '记忆文件库'
New-Item -ItemType Directory -Path $libraryRoot | Out-Null
Set-Content -LiteralPath (Join-Path $libraryRoot '示例.txt') -Value 'remembered library' -Encoding UTF8
$oldMemoryEnv = [Environment]::GetEnvironmentVariable('LISTQUICKFIND_MEMORY_FILE', 'Process')
$oldSaveMemoryEnv = [Environment]::GetEnvironmentVariable('LISTQUICKFIND_SAVE_MEMORY_FILE', 'Process')
$oldConflictMemoryEnv = [Environment]::GetEnvironmentVariable('LISTQUICKFIND_CONFLICT_MEMORY_FILE', 'Process')
$spawned = @()
try {
    # Keep tests away from the real per-user memory file.
    [Environment]::SetEnvironmentVariable('LISTQUICKFIND_MEMORY_FILE', $memoryFile, 'Process')
    [Environment]::SetEnvironmentVariable('LISTQUICKFIND_SAVE_MEMORY_FILE', $saveMemoryFile, 'Process')
    [Environment]::SetEnvironmentVariable('LISTQUICKFIND_CONFLICT_MEMORY_FILE', $conflictMemoryFile, 'Process')
    if (Test-Path -LiteralPath $memoryFile) { Remove-Item -LiteralPath $memoryFile -Force }

    Write-Output '--- startup without memory: picker should appear automatically'
    $p = Start-Process -FilePath $Exe -PassThru
    $spawned += $p
    Start-Sleep -Milliseconds 1800
    $titles = [QuickFindWindowCheck]::Titles([uint32]$p.Id)
    Write-Output ('windows: ' + ($titles -join ' | '))
    if ($titles -notcontains $MainTitle) { throw 'Main window title not found.' }
    if ($titles -notcontains $PickerTitle) { throw 'The built-in library picker did not open automatically.' }
    $picker = [QuickFindWindowCheck]::Find([uint32]$p.Id, $PickerTitle)
    [QuickFindWindowCheck]::Close($picker)
    Start-Sleep -Milliseconds 700
    $titles2 = [QuickFindWindowCheck]::Titles([uint32]$p.Id)
    if ($titles2 -contains $PickerTitle) { throw 'Picker did not close after WM_CLOSE.' }
    if ($titles2 -notcontains $MainTitle) { throw 'Main window disappeared after closing picker.' }
    $main = [QuickFindWindowCheck]::Find([uint32]$p.Id, $MainTitle)
    [QuickFindWindowCheck]::Close($main)
    if (-not $p.WaitForExit(5000)) { throw 'Application did not exit after WM_CLOSE.' }
    if (Test-Path -LiteralPath $memoryFile) { throw 'A cancelled picker must not create library memory.' }
    Write-Output ('picker check passed; exit=' + $p.ExitCode)

    Write-Output '--- startup with memory: last library should load without showing the picker'
    $memoryText = "version=1`r`nrecursive=1`r`nroot=$libraryRoot`r`n"
    [IO.File]::WriteAllText($memoryFile, $memoryText, (New-Object Text.UTF8Encoding($false)))
    $oldTimestamp = (Get-Date).ToUniversalTime().AddMinutes(-2)
    (Get-Item -LiteralPath $memoryFile).LastWriteTimeUtc = $oldTimestamp

    $p2 = Start-Process -FilePath $Exe -PassThru
    $spawned += $p2
    Start-Sleep -Milliseconds 2200
    $titles2 = [QuickFindWindowCheck]::Titles([uint32]$p2.Id)
    Write-Output ('windows: ' + ($titles2 -join ' | '))
    if ($titles2 -contains $PickerTitle) { throw 'The picker opened even though a remembered library exists.' }
    if ($titles2 -notcontains $MainTitle) { throw 'Main window not found while restoring remembered library.' }

    $deadline = (Get-Date).AddSeconds(6)
    while ((Get-Item -LiteralPath $memoryFile).LastWriteTimeUtc -le $oldTimestamp -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 150
    }
    if ((Get-Item -LiteralPath $memoryFile).LastWriteTimeUtc -le $oldTimestamp) { throw 'Remembered library was not loaded and saved again on startup.' }

    $main2 = [QuickFindWindowCheck]::Find([uint32]$p2.Id, $MainTitle)
    [QuickFindWindowCheck]::Close($main2)
    if (-not $p2.WaitForExit(5000)) { throw 'Application did not exit after restoring the remembered library.' }
    Write-Output ('memory restore check passed; exit=' + $p2.ExitCode)
}
finally {
    foreach ($proc in $spawned) {
        if ($proc -and -not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
    }
    if ($null -eq $oldMemoryEnv) { Remove-Item Env:\LISTQUICKFIND_MEMORY_FILE -ErrorAction SilentlyContinue }
    else { [Environment]::SetEnvironmentVariable('LISTQUICKFIND_MEMORY_FILE', $oldMemoryEnv, 'Process') }
    if ($null -eq $oldSaveMemoryEnv) { Remove-Item Env:\LISTQUICKFIND_SAVE_MEMORY_FILE -ErrorAction SilentlyContinue }
    else { [Environment]::SetEnvironmentVariable('LISTQUICKFIND_SAVE_MEMORY_FILE', $oldSaveMemoryEnv, 'Process') }
    if ($null -eq $oldConflictMemoryEnv) { Remove-Item Env:\LISTQUICKFIND_CONFLICT_MEMORY_FILE -ErrorAction SilentlyContinue }
    else { [Environment]::SetEnvironmentVariable('LISTQUICKFIND_CONFLICT_MEMORY_FILE', $oldConflictMemoryEnv, 'Process') }
    Remove-Item -LiteralPath $testRoot -Recurse -Force -ErrorAction SilentlyContinue
}
