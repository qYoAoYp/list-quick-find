using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ListQuickFind.Installer
{
    internal sealed class InstallOptions
    {
        public string InstallDirectory = "";
        public string DesktopDirectory = "";
        public string StartMenuDirectory = "";
        public bool CreateDesktopShortcut = true;
        public bool CreateStartMenuShortcut = true;
    }

    internal sealed class InstallResult
    {
        public bool Success;
        public string Error = "";
        public string InstallDirectory = "";
        public string ExecutablePath = "";
        public string DesktopShortcutPath = "";
        public string StartMenuShortcutPath = "";
        public List<string> Warnings = new List<string>();
    }

    /// <summary>Copies the bundled application to the chosen folder and creates shortcuts.</summary>
    internal static class InstallerEngine
    {
        public const string AppExeName = "清单快找.exe";
        public const string ShortcutName = "清单快找.lnk";
        public const string ShortcutDescription = "清单快找 · 批量文件查找与移动存储";

        public static string DefaultInstallDirectory()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) local = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(Path.Combine(local, "Programs"), "清单快找");
        }

        public static bool TryNormalizeInstallDirectory(string input, out string fullPath, out string error)
        {
            fullPath = "";
            error = "";
            if (string.IsNullOrEmpty(input)) { error = "请选择安装位置。"; return false; }
            string text = input.Trim().Trim('"').Trim();
            if (text.Length == 0) { error = "请选择安装位置。"; return false; }
            if (!Path.IsPathRooted(text))
            {
                error = "安装位置需要填写完整路径，例如 D:\\Apps\\清单快找。";
                return false;
            }
            try
            {
                fullPath = Path.GetFullPath(text);
                if (fullPath.Length > 3) fullPath = fullPath.TrimEnd('\\', '/');
            }
            catch (Exception ex)
            {
                error = "安装位置路径无效：" + ex.Message;
                return false;
            }
            string root = Path.GetPathRoot(fullPath) ?? "";
            if (string.Equals(fullPath, root.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
            {
                error = "请不要直接安装到磁盘根目录，请选择一个具体的文件夹。";
                return false;
            }
            return true;
        }

        public static InstallResult Install(byte[] payload, InstallOptions options)
        {
            InstallResult result = new InstallResult();
            string full;
            string validationError;
            if (!TryNormalizeInstallDirectory(options.InstallDirectory, out full, out validationError))
            {
                result.Error = validationError;
                return result;
            }

            try
            {
                if (payload == null || payload.Length == 0) throw new InvalidOperationException("安装包中的程序内容为空。");
                Directory.CreateDirectory(full);
                string exePath = Path.Combine(full, AppExeName);

                if (IsProcessRunningFrom(exePath))
                {
                    result.Error = "这个安装位置中的「清单快找」正在运行。请先关闭它，再重试安装。";
                    return result;
                }

                string tempPath = exePath + ".installing";
                try
                {
                    File.WriteAllBytes(tempPath, payload);
                    if (File.Exists(exePath)) File.Copy(tempPath, exePath, true);
                    else File.Move(tempPath, exePath);
                }
                finally
                {
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                }

                result.InstallDirectory = full;
                result.ExecutablePath = exePath;

                if (options.CreateDesktopShortcut)
                {
                    string desktopDir = options.DesktopDirectory;
                    if (string.IsNullOrEmpty(desktopDir)) desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    string link = Path.Combine(desktopDir, ShortcutName);
                    try
                    {
                        Directory.CreateDirectory(desktopDir);
                        CreateShortcut(link, exePath, full, exePath + ",0", ShortcutDescription);
                        result.DesktopShortcutPath = link;
                    }
                    catch (Exception ex) { result.Warnings.Add("创建桌面快捷方式失败：" + ex.Message); }
                }

                if (options.CreateStartMenuShortcut)
                {
                    string startDir = options.StartMenuDirectory;
                    if (string.IsNullOrEmpty(startDir)) startDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                    string folder = Path.Combine(startDir, "清单快找");
                    string link = Path.Combine(folder, ShortcutName);
                    try
                    {
                        Directory.CreateDirectory(folder);
                        CreateShortcut(link, exePath, full, exePath + ",0", ShortcutDescription);
                        result.StartMenuShortcutPath = link;
                    }
                    catch (Exception ex) { result.Warnings.Add("创建开始菜单快捷方式失败：" + ex.Message); }
                }

                result.Success = true;
                return result;
            }
            catch (UnauthorizedAccessException)
            {
                result.Error = "没有权限写入这个安装位置。请选择当前用户可写的文件夹，或右键以管理员身份运行安装程序。";
                return result;
            }
            catch (IOException ex)
            {
                result.Error = "复制程序文件失败：" + ex.Message;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = "安装失败：" + ex.Message;
                return result;
            }
        }

        private static bool IsProcessRunningFrom(string exePath)
        {
            try
            {
                Process[] processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exePath));
                for (int i = 0; i < processes.Length; i++)
                {
                    try
                    {
                        string runningPath = processes[i].MainModule.FileName;
                        if (string.Equals(Path.GetFullPath(runningPath), Path.GetFullPath(exePath), StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        private static void CreateShortcut(string linkPath, string targetPath, string workingDirectory, string iconLocation, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("系统里找不到 WScript.Shell，无法创建快捷方式。");
            object shell = null;
            object shortcut = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
                Type shortcutType = shortcut.GetType();
                shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDirectory });
                shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconLocation });
                shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                if (shortcut != null) Marshal.FinalReleaseComObject(shortcut);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
        }
    }
}
