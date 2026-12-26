using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using ListQuickFind.Installer;
using ListQuickFind.UI;

namespace ListQuickFind.Tests
{
    internal static class SetupUiSmoke
    {
        private static string _workspace;
        [STAThread]
        private static int Main(string[] args)
        {
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            _workspace = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            string temp = Path.Combine(Path.GetTempPath(), "ListQuickFindSetupUiSmoke_" + Guid.NewGuid().ToString("N"));
            string payloadPath = Path.Combine(_workspace, "dist", "清单快找.exe");
            string defaultDir = Path.Combine(temp, "默认 安装位置", "清单快找");
            string chosenDir = Path.Combine(temp, "自定义 安装位置", "清单快找");
            string desktopDir = Path.Combine(temp, "桌面");
            string startDir = Path.Combine(temp, "开始菜单");
            string shotDir = Path.Combine(_workspace, "screenshots");
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                byte[] payload = File.ReadAllBytes(payloadPath);
                using (SetupForm form = new SetupForm(payload, desktopDir, startDir, defaultDir))
                {
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(40, 40);
                    form.Show();
                    Pump(500);
                    Shot(form, Path.Combine(shotDir, "11-installer.png"));
                    FieldBox pathField = (FieldBox)GetField(form, "_pathField");
                    if (!string.Equals(pathField.Inner.Text, defaultDir, StringComparison.OrdinalIgnoreCase)) throw new Exception("Installer did not prefill the default install folder");
                    pathField.Inner.Text = chosenDir;
                    SwitchCheck runSwitch = (SwitchCheck)GetField(form, "_runSwitch");
                    runSwitch.Checked = false;
                    InvokePrivate(form, "DoInstall");
                    Pump(450);
                    InstallResult result = (InstallResult)GetField(form, "_installedResult");
                    if (result == null || !result.Success) throw new Exception("SetupForm install failed: " + (result == null ? "null" : result.Error));
                    Panel donePage = (Panel)GetField(form, "_donePage");
                    if (!donePage.Visible) throw new Exception("Installer did not show the completion page");
                    Console.WriteLine("donePage visible=" + donePage.Visible + " bounds=" + donePage.Bounds + " zindex=" + form.Controls.GetChildIndex(donePage) + " childCount=" + form.Controls.Count);
                    RoundedPanel doneCard = (RoundedPanel)GetField(form, "_doneCard");
                    Console.WriteLine("doneCard bounds=" + doneCard.Bounds + " visible=" + doneCard.Visible + " fill=" + doneCard.FillColor);
                    Shot(form, Path.Combine(shotDir, "12-installer-done.png"));
                    string installedExe = Path.Combine(chosenDir, "清单快找.exe");
                    if (!File.Exists(installedExe)) throw new Exception("Installer did not copy the application to the chosen folder");
                    if (new FileInfo(installedExe).Length != payload.Length) throw new Exception("Installed application size differs from payload");
                    if (!File.Exists(Path.Combine(desktopDir, "清单快找.lnk"))) throw new Exception("SetupForm did not create the desktop shortcut");
                    if (!File.Exists(Path.Combine(startDir, "清单快找", "清单快找.lnk"))) throw new Exception("SetupForm did not create the start menu shortcut");
                    Console.WriteLine("installer UI smoke passed; installed=" + installedExe);
                    form.Close();
                    Pump(200);
                }
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch { }
            }
            return 0;
        }

        private static void Pump(int ms)
        {
            DateTime end = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(10); }
        }

        private static void Shot(Form form, string path)
        {
            using (Bitmap bitmap = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
                bitmap.Save(path, ImageFormat.Png);
            }
        }

        private static object GetField(object instance, string name)
        {
            Type t = instance.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null) return f.GetValue(instance);
                t = t.BaseType;
            }
            throw new MissingFieldException(instance.GetType().FullName, name);
        }

        private static object InvokePrivate(object instance, string name, params object[] args)
        {
            Type t = instance.GetType();
            while (t != null)
            {
                MethodInfo m = t.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (m != null) return m.Invoke(instance, args);
                t = t.BaseType;
            }
            throw new MissingMethodException(instance.GetType().FullName, name);
        }
    }
}
