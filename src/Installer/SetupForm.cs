using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using ListQuickFind.UI;

namespace ListQuickFind.Installer
{
    internal sealed class SetupHero : Control
    {
        public SetupHero()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Height = 96;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            RectangleF bounds = new RectangleF(0, 0, Width, Height);
            using (GraphicsPath clip = Theme.RoundedPath(bounds, 18))
            {
                g.SetClip(clip, CombineMode.Intersect);
                using (LinearGradientBrush bg = new LinearGradientBrush(new RectangleF(0, 0, Math.Max(2, Width), Math.Max(2, Height)), Color.FromArgb(12, 34, 68), Color.FromArgb(24, 65, 132), 12f))
                    g.FillRectangle(bg, bounds);
                using (SolidBrush deco = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
                {
                    g.FillEllipse(deco, Width - 320, -160, 390, 390);
                    g.FillEllipse(deco, Width - 470, 30, 260, 260);
                }
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(38, 125, 211, 252))) g.FillEllipse(dot, Width - 580, -20, 72, 72);
                g.ResetClip();
            }

            RectangleF logo = new RectangleF(22, (Height - 46) / 2f, 46, 46);
            using (LinearGradientBrush logoBrush = new LinearGradientBrush(logo, Color.FromArgb(96, 165, 250), Color.FromArgb(37, 99, 235), 55f))
            using (GraphicsPath logoPath = Theme.RoundedPath(logo, 13))
                g.FillPath(logoBrush, logoPath);
            Theme.DrawRounded(g, Color.FromArgb(90, 255, 255, 255), 1f, new RectangleF(logo.X + 0.5f, logo.Y + 0.5f, logo.Width - 1, logo.Height - 1), 12.5f);
            using (Font iconFont = Theme.IconFont(17.5f))
                TextRenderer.DrawText(g, "\uE721", iconFont, Rectangle.Round(logo), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            using (SolidBrush accent = new SolidBrush(Color.FromArgb(250, 204, 21))) g.FillEllipse(accent, logo.Right - 13, logo.Bottom - 13, 9, 9);

            using (Font titleFont = Theme.Font(16.5f, FontStyle.Bold))
            using (Font subFont = Theme.Font(9f, FontStyle.Regular))
            using (Font rightFont = Theme.Font(8.6f, FontStyle.Regular))
            using (SolidBrush white = new SolidBrush(Color.White))
            using (SolidBrush sub = new SolidBrush(Color.FromArgb(188, 214, 248)))
            using (SolidBrush right = new SolidBrush(Color.FromArgb(160, 193, 235)))
            {
                g.DrawString("清单快找 安装程序", titleFont, white, new PointF(82, 18));
                g.DrawString("批量文件查找与移动存储 · 选择安装位置并创建快捷方式", subFont, sub, new PointF(83, 52));
                StringFormat sf = new StringFormat(); sf.Alignment = StringAlignment.Far; sf.LineAlignment = StringAlignment.Center;
                g.DrawString("v1.0.3\r\n本地安装 · 无需联网", rightFont, right, new RectangleF(Width - 242, 0, 222, Height), sf);
                sf.Dispose();
            }
        }
    }

    internal sealed class DoneBadge : Control
    {
        public DoneBadge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Size = new Size(64, 64);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (SolidBrush bg = new SolidBrush(Theme.SuccessLight)) g.FillEllipse(bg, 1, 1, Width - 3, Height - 3);
            using (Font f = Theme.IconFont(24f))
                TextRenderer.DrawText(g, "\uE73E", f, ClientRectangle, Theme.Success, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class SetupForm : Form
    {
        private readonly byte[] _payload;
        private readonly string _desktopDirectory;
        private readonly string _startMenuDirectory;
        private readonly string _defaultInstallDirectory;

        private readonly SetupHero _hero;
        private readonly Label _sectionTitle;
        private readonly Label _pathHint;
        private readonly FieldBox _pathField;
        private readonly ModernButton _browseButton;
        private readonly ModernButton _defaultButton;
        private readonly RoundedPanel _optionsCard;
        private readonly Label _optionsTitle;
        private readonly Label _optionsHint;
        private readonly SwitchCheck _desktopSwitch;
        private readonly SwitchCheck _startMenuSwitch;
        private readonly SwitchCheck _runSwitch;
        private readonly Label _statusLabel;
        private readonly SlimProgressBar _progress;
        private readonly ModernButton _installButton;
        private readonly ModernButton _cancelButton;

        private readonly Panel _donePage;
        private readonly RoundedPanel _doneCard;
        private readonly DoneBadge _doneBadge;
        private readonly Label _doneTitle;
        private readonly Label _doneDetail;
        private readonly Label _doneWarnings;
        private readonly ModernButton _openFolderButton;
        private readonly ModernButton _doneButton;

        private bool _installing;
        private InstallResult _installedResult;

        public SetupForm(byte[] payload, string desktopDirectory = null, string startMenuDirectory = null, string defaultInstallDirectory = null)
        {
            _payload = payload;
            _desktopDirectory = desktopDirectory;
            _startMenuDirectory = startMenuDirectory;
            _defaultInstallDirectory = string.IsNullOrEmpty(defaultInstallDirectory) ? InstallerEngine.DefaultInstallDirectory() : defaultInstallDirectory;

            Text = "安装清单快找";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            BackColor = Theme.Background;
            Font = Theme.Font(9f, FontStyle.Regular);
            ClientSize = new Size(820, 560);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _hero = new SetupHero();
            _sectionTitle = MakeLabel("安装位置", Theme.Font(12f, FontStyle.Bold), Theme.Ink);
            _pathHint = MakeLabel("程序会安装到这个文件夹。默认在当前用户目录，无需管理员权限；也可以选择其他可写位置。", Theme.Font(8.6f), Theme.Muted);

            _pathField = new FieldBox(false);
            _pathField.BackColor = Theme.Background;
            _pathField.FieldColor = Color.White;
            _pathField.Inner.Font = Theme.Font(9.8f, FontStyle.Regular);
            _pathField.SetPlaceholder("选择要安装到的文件夹（可直接粘贴路径）");
            _pathField.Inner.Text = _defaultInstallDirectory;

            _browseButton = MakeButton("浏览...", ButtonKind.Soft, "\uE8B7");
            _browseButton.BackColor = Theme.Background;
            _defaultButton = MakeButton("恢复默认", ButtonKind.Secondary, "");
            _defaultButton.BackColor = Theme.Background;
            _optionsCard = new RoundedPanel();
            _optionsCard.FillColor = Theme.Card;
            _optionsCard.BorderColor = Theme.Border;
            _optionsCard.CornerRadius = 14;
            _optionsTitle = MakeLabel("安装选项", Theme.Font(10f, FontStyle.Bold), Theme.Ink);
            _optionsTitle.BackColor = Theme.Card;
            _optionsHint = MakeLabel("快捷方式会指向安装后的程序位置。", Theme.Font(8.5f), Theme.Muted);
            _optionsHint.BackColor = Theme.Card;

            _desktopSwitch = MakeSwitch("创建桌面快捷方式", 242);
            _desktopSwitch.Checked = true;
            _startMenuSwitch = MakeSwitch("创建开始菜单快捷方式", 270);
            _startMenuSwitch.Checked = true;
            _runSwitch = MakeSwitch("安装完成后运行清单快找", 320);
            _runSwitch.Checked = true;
            _optionsCard.Controls.AddRange(new Control[] { _optionsTitle, _desktopSwitch, _startMenuSwitch, _runSwitch, _optionsHint });

            _statusLabel = MakeLabel("准备安装。确认安装位置后，点击「开始安装」。", Theme.Font(8.8f), Theme.Muted);
            _progress = new SlimProgressBar();
            _progress.Value = 0;
            _installButton = MakeButton("开始安装", ButtonKind.Primary, "\uE73E");
            _installButton.Font = Theme.Font(10f, FontStyle.Bold);
            _installButton.Height = 42;
            _installButton.BackColor = Theme.Background;
            _cancelButton = MakeButton("取消", ButtonKind.Secondary, "");
            _cancelButton.BackColor = Theme.Background;
            _cancelButton.DialogResult = DialogResult.Cancel;

            _donePage = new Panel();
            _donePage.BackColor = Theme.Background;
            _donePage.Visible = false;
            _doneCard = new RoundedPanel();
            _doneCard.FillColor = Theme.Card;
            _doneCard.BorderColor = Theme.Border;
            _doneCard.CornerRadius = 16;
            _doneBadge = new DoneBadge();
            _doneTitle = MakeLabel("安装完成", Theme.Font(19f, FontStyle.Bold), Theme.Ink);
            _doneTitle.BackColor = Theme.Card;
            _doneDetail = MakeLabel("", Theme.Font(9.4f), Theme.Text);
            _doneDetail.BackColor = Theme.Card;
            _doneDetail.AutoEllipsis = true;
            _doneWarnings = MakeLabel("", Theme.Font(8.8f), Theme.Warning);
            _doneWarnings.BackColor = Theme.Card;
            _doneWarnings.Visible = false;
            _openFolderButton = MakeButton("打开安装位置", ButtonKind.Secondary, "\uE8B7");
            _openFolderButton.Height = 40;
            _doneButton = MakeButton("完成", ButtonKind.Primary, "\uE73E");
            _doneButton.Font = Theme.Font(10f, FontStyle.Bold);
            _doneButton.Height = 40;
            _doneCard.Controls.AddRange(new Control[] { _doneBadge, _doneTitle, _doneDetail, _doneWarnings, _openFolderButton, _doneButton });
            _donePage.Controls.Add(_doneCard);

            Controls.AddRange(new Control[] { _hero, _sectionTitle, _pathField, _browseButton, _defaultButton, _pathHint, _optionsCard, _statusLabel, _progress, _installButton, _cancelButton, _donePage });

            _browseButton.Click += delegate { BrowseInstallLocation(); };
            _defaultButton.Click += delegate { _pathField.Inner.Text = _defaultInstallDirectory; _pathField.Inner.Focus(); };
            _installButton.Click += delegate { DoInstall(); };
            _cancelButton.Click += delegate { if (!_installing) Close(); };
            _doneButton.Click += delegate { OnDoneClick(); };
            _openFolderButton.Click += delegate { OpenInstallFolder(); };
            AcceptButton = _installButton;
            CancelButton = _cancelButton;
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (_installing) e.Cancel = true; };
            Shown += delegate { _installButton.Focus(); };
        }

        private static Label MakeLabel(string text, Font font, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = font;
            l.ForeColor = color;
            l.BackColor = Theme.Background;
            l.AutoSize = false;
            l.AutoEllipsis = true;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.UseMnemonic = false;
            return l;
        }

        private static ModernButton MakeButton(string text, ButtonKind kind, string glyph)
        {
            ModernButton b = new ModernButton();
            b.Text = text;
            b.Kind = kind;
            b.IconGlyph = glyph;
            b.Height = 38;
            return b;
        }

        private static SwitchCheck MakeSwitch(string text, int width)
        {
            SwitchCheck c = new SwitchCheck();
            c.Text = text;
            c.Width = width;
            c.BackColor = Theme.Card;
            c.Height = 28;
            return c;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_hero == null) return;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < 500 || h < 300) return;

            _hero.SetBounds(22, 16, w - 44, 96);
            _sectionTitle.SetBounds(30, 122, 240, 26);
            int rowY = 154;
            int fieldH = 38, gap = 8, browseW = 92, defaultW = 94;
            int fieldW = w - 56 - browseW - gap - defaultW - gap;
            _pathField.SetBounds(28, rowY, fieldW, fieldH);
            _browseButton.SetBounds(_pathField.Right + gap, rowY, browseW, fieldH);
            _defaultButton.SetBounds(_browseButton.Right + gap, rowY, defaultW, fieldH);
            _pathHint.SetBounds(30, rowY + 44, w - 60, 22);

            _optionsCard.SetBounds(24, 232, w - 48, 130);
            _optionsTitle.SetBounds(18, 11, 200, 24);
            _desktopSwitch.SetBounds(20, 43, 250, 28);
            _startMenuSwitch.SetBounds(20, 79, 270, 28);
            _runSwitch.SetBounds(360, 43, 330, 28);
            _optionsHint.SetBounds(360, 79, Math.Max(120, _optionsCard.Width - 380), 22);

            _statusLabel.SetBounds(30, 376, w - 60, 24);
            _progress.SetBounds(30, 408, w - 60, 6);
            int buttonW = 146, cancelW = 88, buttonY = h - 24 - 42;
            _installButton.SetBounds(w - 24 - buttonW, buttonY, buttonW, 42);
            _cancelButton.SetBounds(_installButton.Left - 10 - cancelW, buttonY, cancelW, 42);

            _donePage.SetBounds(22, 120, w - 44, h - 138);
            int dw = _donePage.Width, dh = _donePage.Height;
            _doneCard.SetBounds(0, 0, dw, dh);
            _doneBadge.SetBounds(32, 34, 64, 64);
            _doneTitle.SetBounds(112, 28, Math.Max(100, dw - 144), 44);
            _doneDetail.SetBounds(112, 76, Math.Max(100, dw - 144), 116);
            _doneWarnings.SetBounds(34, 206, Math.Max(100, dw - 68), 58);
            int doneBtnY = dh - 24 - 40;
            _doneButton.SetBounds(dw - 26 - 132, doneBtnY, 132, 40);
            _openFolderButton.SetBounds(28, doneBtnY, 152, 40);
        }

        private string FindExistingFolder(string path)
        {
            try
            {
                string current = path;
                while (!string.IsNullOrEmpty(current) && !Directory.Exists(current))
                {
                    string parent = Path.GetDirectoryName(current);
                    if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase)) break;
                    current = parent;
                }
                if (!string.IsNullOrEmpty(current) && Directory.Exists(current)) return current;
            }
            catch { }
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!string.IsNullOrEmpty(desktop) && Directory.Exists(desktop)) return desktop;
            return Environment.CurrentDirectory;
        }

        private void BrowseInstallLocation()
        {
            if (_installing) return;
            string start = FindExistingFolder(_pathField.Inner.Text.Trim().Trim('"'));
            using (FolderPickerDialog picker = new FolderPickerDialog(
                "选择安装位置",
                "点击进入文件夹，选择程序安装到哪里；也可以新建文件夹。",
                start, false, false))
            {
                if (picker.ShowDialog(this) == DialogResult.OK) _pathField.Inner.Text = picker.SelectedPath;
            }
        }

        private void SetBusy(bool busy)
        {
            _pathField.Inner.ReadOnly = busy;
            _browseButton.Enabled = !busy;
            _defaultButton.Enabled = !busy;
            _desktopSwitch.Enabled = !busy;
            _startMenuSwitch.Enabled = !busy;
            _runSwitch.Enabled = !busy;
            _installButton.Enabled = !busy;
            _installButton.Text = busy ? "正在安装..." : "开始安装";
            _cancelButton.Enabled = !busy;
        }

        private void ShowError(string message)
        {
            _statusLabel.Text = message;
            _statusLabel.ForeColor = Theme.Danger;
        }

        private void DoInstall()
        {
            if (_installing) return;
            string full, error;
            if (!InstallerEngine.TryNormalizeInstallDirectory(_pathField.Inner.Text, out full, out error))
            {
                ShowError(error);
                MessageBox.Show(this, error, "安装位置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _pathField.Inner.Focus();
                return;
            }
            _pathField.Inner.Text = full;
            InstallOptions options = new InstallOptions();
            options.InstallDirectory = full;
            options.DesktopDirectory = _desktopDirectory ?? "";
            options.StartMenuDirectory = _startMenuDirectory ?? "";
            options.CreateDesktopShortcut = _desktopSwitch.Checked;
            options.CreateStartMenuShortcut = _startMenuSwitch.Checked;

            _installing = true;
            SetBusy(true);
            _statusLabel.Text = "正在复制程序文件并创建快捷方式...";
            _statusLabel.ForeColor = Theme.Primary;
            _progress.Value = 30;
            Application.DoEvents();

            InstallResult result = InstallerEngine.Install(_payload, options);
            if (!result.Success)
            {
                _installing = false;
                SetBusy(false);
                _progress.Value = 0;
                ShowError(result.Error);
                MessageBox.Show(this, result.Error, "安装未完成", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _installedResult = result;
            _installing = false;
            _progress.Value = 100;
            _statusLabel.Text = "安装完成";
            _statusLabel.ForeColor = Theme.Success;
            ShowDonePage(result);
        }

        private void ShowDonePage(InstallResult result)
        {
            string shortcuts = "";
            if (result.DesktopShortcutPath.Length > 0) shortcuts += "已创建桌面快捷方式。\r\n";
            if (result.StartMenuShortcutPath.Length > 0) shortcuts += "已创建开始菜单快捷方式。\r\n";
            if (shortcuts.Length == 0) shortcuts = "未创建快捷方式。";
            _doneDetail.Text = "「清单快找」已安装到：\r\n" + result.InstallDirectory + "\r\n\r\n" + shortcuts.TrimEnd();
            if (result.Warnings.Count > 0)
            {
                _doneWarnings.Text = "部分快捷方式未能创建：\r\n" + string.Join("\r\n", result.Warnings.ToArray());
                _doneWarnings.Visible = true;
            }
            else _doneWarnings.Visible = false;
            // Hide rather than merely cover the setup controls. This keeps the completion page
            // cleanly readable for both real on-screen rendering and accessibility navigation.
            _sectionTitle.Visible = false;
            _pathField.Visible = false;
            _browseButton.Visible = false;
            _defaultButton.Visible = false;
            _pathHint.Visible = false;
            _optionsCard.Visible = false;
            _statusLabel.Visible = false;
            _progress.Visible = false;
            _installButton.Visible = false;
            _cancelButton.Visible = false;
            _donePage.Visible = true;
            _donePage.BringToFront();
            AcceptButton = _doneButton;
            CancelButton = null;
            _doneButton.Focus();
        }

        private void OnDoneClick()
        {
            if (_installedResult != null && _installedResult.Success && _runSwitch.Checked) LaunchInstalledApp();
            Close();
        }

        private void LaunchInstalledApp()
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(_installedResult.ExecutablePath);
                info.WorkingDirectory = _installedResult.InstallDirectory;
                info.UseShellExecute = true;
                Process.Start(info);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "已安装成功，但无法自动启动程序：" + ex.Message, "启动清单快找", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OpenInstallFolder()
        {
            if (_installedResult == null) return;
            try { Process.Start("explorer.exe", "\"" + _installedResult.InstallDirectory + "\""); }
            catch (Exception ex) { MessageBox.Show(this, "无法打开安装位置：" + ex.Message, "打开安装位置", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        }
    }
}
