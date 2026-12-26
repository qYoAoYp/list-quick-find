using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace ListQuickFind.Installer
{
    internal static class InstallerProgram
    {
        [STAThread]
        private static int Main(string[] args)
        {
            byte[] payload;
            try { payload = ReadPayload(); }
            catch (Exception ex)
            {
                try { MessageBox.Show("安装程序损坏，找不到内嵌的程序文件：\n" + ex.Message, "清单快找 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
                return 1;
            }

            if (args != null && args.Length > 0 && string.Equals(args[0], "--install", StringComparison.OrdinalIgnoreCase))
                return RunSilent(args, payload);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                MessageBox.Show("安装程序发生错误：\n" + e.Exception.Message, "清单快找 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            try { Application.Run(new SetupForm(payload)); }
            catch (Exception ex)
            {
                MessageBox.Show("安装程序发生错误：\n" + ex.Message, "清单快找 安装程序", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            return 0;
        }

        private static byte[] ReadPayload()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.exe"))
            {
                if (stream == null) throw new InvalidOperationException("缺少内嵌的 Payload.exe 资源。");
                using (MemoryStream memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    return memory.ToArray();
                }
            }
        }

        /// <summary>Unattended install: --install <dir> [--desktop-dir <dir>] [--start-menu-dir <dir>] [--log-file <file>] [--no-desktop] [--no-start-menu] [--launch]</summary>
        private static int RunSilent(string[] args, byte[] payload)
        {
            string installDir = "";
            string desktopDir = "";
            string startMenuDir = "";
            string logFile = "";
            bool createDesktop = true;
            bool createStartMenu = true;
            bool launch = false;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();
                if (arg == "--no-desktop") { createDesktop = false; continue; }
                if (arg == "--no-start-menu") { createStartMenu = false; continue; }
                if (arg == "--launch") { launch = true; continue; }
                if (arg == "--no-launch") { launch = false; continue; }
                if (arg == "--install" || arg == "--desktop-dir" || arg == "--start-menu-dir" || arg == "--log-file")
                {
                    if (i + 1 >= args.Length) return 2;
                    string value = args[++i];
                    if (arg == "--install") installDir = value;
                    else if (arg == "--desktop-dir") desktopDir = value;
                    else if (arg == "--start-menu-dir") startMenuDir = value;
                    else logFile = value;
                    continue;
                }
                return 2;
            }
            if (installDir.Length == 0) return 2;

            InstallOptions options = new InstallOptions();
            options.InstallDirectory = installDir;
            options.DesktopDirectory = desktopDir;
            options.StartMenuDirectory = startMenuDir;
            options.CreateDesktopShortcut = createDesktop;
            options.CreateStartMenuShortcut = createStartMenu;
            InstallResult result = InstallerEngine.Install(payload, options);

            if (logFile.Length > 0)
            {
                try
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine(result.Success ? "OK" : "ERROR");
                    sb.AppendLine(result.Error);
                    sb.AppendLine(result.InstallDirectory);
                    sb.AppendLine(result.DesktopShortcutPath);
                    sb.AppendLine(result.StartMenuShortcutPath);
                    sb.AppendLine(string.Join("\r\n", result.Warnings.ToArray()));
                    File.WriteAllText(logFile, sb.ToString(), new UTF8Encoding(false));
                }
                catch { }
            }
            if (!result.Success) return 1;
            if (launch)
            {
                try
                {
                    ProcessStartInfo info = new ProcessStartInfo(result.ExecutablePath);
                    info.WorkingDirectory = result.InstallDirectory;
                    info.UseShellExecute = true;
                    Process.Start(info);
                }
                catch { return 3; }
            }
            return 0;
        }
    }
}
