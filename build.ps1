param(
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw '找不到 .NET Framework 4.x C# 编译器（csc.exe）。' }

$srcDir = Join-Path $root 'src'
$testsDir = Join-Path $root 'tests'
$buildDir = Join-Path $root 'build'
$distDir = Join-Path $root 'dist'
$icon = Join-Path $root 'assets\app.ico'
$manifest = Join-Path $srcDir 'app.manifest'
$exe = Join-Path $distDir '清单快找.exe'
$installerExe = Join-Path $distDir '清单快找-安装程序.exe'

New-Item -ItemType Directory -Force -Path $buildDir, $distDir | Out-Null
if (-not (Test-Path $icon)) { & (Join-Path $root 'tools\make-icon.ps1') }

$mainFiles = @((Join-Path $srcDir 'MainForm.cs'), (Join-Path $srcDir 'Program.cs'))
$mainFiles += @(Get-ChildItem (Join-Path $srcDir 'Core'), (Join-Path $srcDir 'UI'), (Join-Path $srcDir 'Properties') -Filter *.cs | ForEach-Object { $_.FullName })
$installerFiles = @(Get-ChildItem (Join-Path $srcDir 'Installer') -Filter *.cs | ForEach-Object { $_.FullName })
$installerFiles += @((Join-Path $srcDir 'Core\PathUtil.cs'), (Join-Path $srcDir 'UI\Theme.cs'), (Join-Path $srcDir 'UI\Controls.cs'), (Join-Path $srcDir 'UI\FolderPickerDialog.cs'))
$common = @('/nologo', '/platform:anycpu', '/optimize+', '/codepage:65001', '/utf8output')
$refs = @('/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Data.dll', '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll')

Write-Host '[1/6] 编译桌面程序和安装程序...'
& $csc @common /target:winexe /out:$exe /win32icon:$icon /win32manifest:$manifest @refs @mainFiles
if ($LASTEXITCODE -ne 0) { throw '桌面程序编译失败。' }
Write-Host ('    输出：' + $exe + ' (' + (Get-Item $exe).Length + ' 字节)')
& $csc @common /target:winexe /main:ListQuickFind.Installer.InstallerProgram /out:$installerExe /win32icon:$icon /win32manifest:$manifest "/resource:$exe,Payload.exe,private" @refs @installerFiles
if ($LASTEXITCODE -ne 0) { throw '安装程序编译失败。' }
Write-Host ('    输出：' + $installerExe + ' (' + (Get-Item $installerExe).Length + ' 字节)')

if ($Test) {
    Write-Host '[2/6] 编译并运行核心逻辑测试...'
    $coreTestExe = Join-Path $buildDir 'ListQuickFindTests.exe'
    $coreFiles = @(Get-ChildItem (Join-Path $srcDir 'Core') -Filter *.cs | ForEach-Object { $_.FullName })
    & $csc @common /target:exe /out:$coreTestExe @refs (Join-Path $testsDir 'SelfTest.cs') @coreFiles
    if ($LASTEXITCODE -ne 0) { throw '核心测试编译失败。' }
    & $coreTestExe
    if ($LASTEXITCODE -ne 0) { throw '核心逻辑测试未通过。' }

    Write-Host '[3/6] 编译并运行界面与选择器测试...'
    $uiTestExe = Join-Path $buildDir 'ListQuickFindUiSmoke.exe'
    Remove-Item (Join-Path $buildDir 'ui-*exception.log') -ErrorAction SilentlyContinue
    & $csc @common /target:exe /main:ListQuickFind.Tests.UiSmoke /out:$uiTestExe @refs @mainFiles (Join-Path $testsDir 'UiSmoke.cs')
    if ($LASTEXITCODE -ne 0) { throw '界面冒烟测试编译失败。' }
    & $uiTestExe
    if ($LASTEXITCODE -ne 0) { throw '界面冒烟测试未通过。' }

    Write-Host '[4/6] 验证首次启动选择器与文件库记忆恢复...'
    $startupCheck = Join-Path $testsDir 'StartupCheck.ps1'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $startupCheck -Exe $exe -MainTitle '清单快找 · 批量文件查找与移动存储' -PickerTitle '选择文件库'
    if ($LASTEXITCODE -ne 0) { throw '启动选择器检查未通过。' }

    Write-Host '[5/6] 验证安装程序静默安装和快捷方式...'
    $installerCheck = Join-Path $testsDir 'InstallerCheck.ps1'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $installerCheck -Installer $installerExe -SourceExe $exe
    if ($LASTEXITCODE -ne 0) { throw '安装程序检查未通过。' }

    Write-Host '[6/6] 编译并运行安装程序界面测试...'
    $setupUiTestExe = Join-Path $buildDir 'ListQuickFindSetupUiSmoke.exe'
    & $csc @common /target:exe /main:ListQuickFind.Tests.SetupUiSmoke /out:$setupUiTestExe @refs @installerFiles (Join-Path $testsDir 'SetupUiSmoke.cs')
    if ($LASTEXITCODE -ne 0) { throw '安装程序界面测试编译失败。' }
    & $setupUiTestExe
    if ($LASTEXITCODE -ne 0) { throw '安装程序界面测试未通过。' }
    Write-Host '全部测试通过。'
}

Write-Host '构建完成。'
