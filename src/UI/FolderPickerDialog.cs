using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using ListQuickFind.Core;

namespace ListQuickFind.UI
{
    /// <summary>An in-app folder browser. Users click folders and locations; no native folder dialog is used.</summary>
    internal sealed class FolderPickerDialog : Form
    {
        private sealed class PlaceItem
        {
            public string Text = "";
            public string Path = "";
            public bool IsHeader;
            public bool IsDrive;
        }

        private sealed class FolderItem
        {
            public string Name = "";
            public string FullPath = "";
            public DateTime Modified;
        }

        // The owner-drawn lists repaint on selection and navigation. Double buffering keeps
        // those repaints from showing a white erase frame on screen.
        private sealed class BufferedListBox : ListBox
        {
            public BufferedListBox()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }

        private readonly RoundedPanel _headerCard;
        private readonly RoundedPanel _sidebarCard;
        private readonly RoundedPanel _listCard;
        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly Label _sidebarTitle;
        private readonly Label _countLabel;
        private readonly Label _emptyLabel;
        private readonly Label _previewLabel;
        private readonly ModernButton _backButton;
        private readonly ModernButton _upButton;
        private readonly ModernButton _refreshButton;
        private readonly ModernButton _goButton;
        private readonly ModernButton _chooseCurrentButton;
        private readonly ModernButton _newFolderButton;
        private readonly ModernButton _cancelButton;
        private readonly ModernButton _selectButton;
        private readonly FieldBox _addressField;
        private readonly OptionGroup _scopeGroup;
        private readonly ListBox _sidebarList;
        private readonly ListBox _folderList;

        private readonly string _dialogTitle;
        private readonly string _initialPath;
        private readonly bool _showScope;
        private readonly List<string> _history = new List<string>();
        private int _historyIndex = -1;
        private string _currentPath = "";
        private string _selectedFolderPath = "";
        private int _activeSidebarIndex = -1;

        public string SelectedPath { get; private set; }
        public bool Recursive { get; private set; }

        public FolderPickerDialog(string title, string subtitle, string initialPath, bool showScope, bool recursive)
        {
            _dialogTitle = title ?? "选择文件夹";
            _initialPath = initialPath;
            _showScope = showScope;
            SelectedPath = "";
            Recursive = recursive;

            Text = _dialogTitle;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = Theme.Background;
            Font = Theme.Font(9f, FontStyle.Regular);
            ClientSize = new Size(960, 640);
            MinimumSize = new Size(840, 560);
            KeyPreview = true;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _headerCard = NewCard();
            _headerCard.Paint += HeaderCard_Paint;
            _sidebarCard = NewCard();
            _listCard = NewCard();

            _titleLabel = MakeLabel(_dialogTitle, Theme.Font(15f, FontStyle.Bold), Theme.Ink);
            _subtitleLabel = MakeLabel(subtitle ?? "", Theme.Font(8.8f, FontStyle.Regular), Theme.Muted);
            _sidebarTitle = MakeLabel("位置", Theme.Font(9f, FontStyle.Bold), Theme.Muted);
            _countLabel = MakeLabel("", Theme.Font(8.8f, FontStyle.Regular), Theme.Muted);
            _emptyLabel = MakeLabel("", Theme.Font(10f, FontStyle.Regular), Theme.Muted);
            _emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
            _emptyLabel.Visible = false;
            _previewLabel = MakeLabel("", Theme.Font(9f, FontStyle.Regular), Theme.Muted);

            _addressField = new FieldBox(false);
            _addressField.BackColor = Theme.Background;
            _addressField.FieldColor = Color.White;
            _addressField.Inner.Font = Theme.Font(9.6f, FontStyle.Regular);
            _addressField.SetPlaceholder("输入或粘贴文件夹路径，按 Enter 转到");
            _addressField.Inner.KeyDown += AddressField_KeyDown;

            _backButton = MakeButton("返回", ButtonKind.Secondary, "\uE72B");
            _upButton = MakeButton("上一级", ButtonKind.Secondary, "\uE74A");
            _refreshButton = MakeButton("刷新", ButtonKind.Secondary, "\uE72C");
            _goButton = MakeButton("转到", ButtonKind.Soft, "");
            _chooseCurrentButton = MakeButton("选择当前文件夹", ButtonKind.Soft, "");
            _chooseCurrentButton.Font = Theme.Font(8.7f, FontStyle.Regular);
            _newFolderButton = MakeButton("新建文件夹", ButtonKind.Soft, "\uE710");
            _cancelButton = MakeButton("取消", ButtonKind.Secondary, "");
            _cancelButton.DialogResult = DialogResult.Cancel;
            _selectButton = MakeButton("选择当前文件夹", ButtonKind.Primary, "\uE73E");
            _selectButton.Font = Theme.Font(9.5f, FontStyle.Bold);

            _scopeGroup = new OptionGroup(
                new string[] { "仅顶层文件", "包含所有子文件夹" },
                new string[] { "不进入子文件夹", "递归加载全部目录" });
            _scopeGroup.SetSelectedSilently(recursive ? 1 : 0);
            _scopeGroup.Visible = showScope;
            _scopeGroup.AccessibleName = "文件库加载范围";
            _scopeGroup.BackColor = Theme.Card;

            // Owner-drawn lists deliberately have no hover-highlight invalidation. Repainting an
            // entire ListBox on every mouse move made the picker flicker; selection and navigation
            // are the only repaint triggers now.
            _sidebarList = new BufferedListBox();
            _sidebarList.DrawMode = DrawMode.OwnerDrawVariable;
            _sidebarList.BorderStyle = BorderStyle.None;
            _sidebarList.BackColor = Theme.Card;
            _sidebarList.IntegralHeight = false;
            _sidebarList.ItemHeight = 38;
            _sidebarList.TabStop = true;
            _sidebarList.AccessibleName = "位置快捷列表";
            _sidebarList.MeasureItem += SidebarList_MeasureItem;
            _sidebarList.DrawItem += SidebarList_DrawItem;
            _sidebarList.Cursor = Cursors.Hand;
            _sidebarList.MouseClick += SidebarList_MouseClick;
            _sidebarList.KeyDown += SidebarList_KeyDown;

            _folderList = new BufferedListBox();
            _folderList.DrawMode = DrawMode.OwnerDrawFixed;
            _folderList.BorderStyle = BorderStyle.None;
            _folderList.BackColor = Theme.Card;
            _folderList.IntegralHeight = false;
            _folderList.ItemHeight = 42;
            _folderList.HorizontalScrollbar = false;
            _folderList.TabStop = true;
            _folderList.AccessibleName = "子文件夹列表";
            _folderList.DrawItem += FolderList_DrawItem;
            _folderList.SelectedIndexChanged += FolderList_SelectedIndexChanged;
            _folderList.MouseDoubleClick += FolderList_MouseDoubleClick;
            _folderList.KeyDown += FolderList_KeyDown;
            _folderList.Cursor = Cursors.Hand;

            _backButton.Click += delegate { GoBack(); };
            _upButton.Click += delegate { GoUp(); };
            _refreshButton.Click += delegate { RefreshCurrent(); };
            _goButton.Click += delegate { GoFromAddress(); };
            _chooseCurrentButton.Click += delegate { AcceptPath(_currentPath); };
            _selectButton.Click += delegate { AcceptSelection(); };
            _newFolderButton.Click += delegate { CreateNewFolder(); };

            _headerCard.Controls.AddRange(new Control[] { _titleLabel, _subtitleLabel, _scopeGroup });
            _sidebarCard.Controls.AddRange(new Control[] { _sidebarTitle, _sidebarList });
            _listCard.Controls.AddRange(new Control[] { _countLabel, _chooseCurrentButton, _folderList, _emptyLabel });
            Controls.AddRange(new Control[] { _headerCard, _backButton, _upButton, _refreshButton, _addressField, _goButton, _sidebarCard, _listCard, _newFolderButton, _previewLabel, _cancelButton, _selectButton });
            CancelButton = _cancelButton;

            Load += delegate { InitializeLocation(); };
            Shown += delegate { _folderList.Focus(); };
        }

        private static RoundedPanel NewCard()
        {
            RoundedPanel p = new RoundedPanel();
            p.FillColor = Theme.Card;
            p.BorderColor = Theme.Border;
            p.CornerRadius = 14;
            p.BackColor = Theme.Background;
            return p;
        }

        private static Label MakeLabel(string text, Font font, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = font;
            l.ForeColor = color;
            l.BackColor = Theme.Card;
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
            b.Height = 36;
            return b;
        }

        private void HeaderCard_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF iconRect = new RectangleF(16, (_headerCard.Height - 40) / 2f, 40, 40);
            Theme.FillRounded(g, Theme.PrimaryLight, iconRect, 11);
            using (Font f = Theme.IconFont(14.5f))
            {
                TextRenderer.DrawText(g, "\uE8B7", f, Rectangle.Round(iconRect), Theme.Primary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_headerCard == null) return;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < 500 || h < 360) return;
            int pad = 18;
            int innerW = w - pad * 2;

            int headerH = 76;
            _headerCard.SetBounds(pad, 14, innerW, headerH);
            int scopeW = 0;
            if (_showScope)
            {
                scopeW = Math.Min(390, Math.Max(330, _headerCard.Width * 40 / 100));
                _scopeGroup.Visible = true;
                _scopeGroup.SetBounds(_headerCard.Width - 14 - scopeW, 9, scopeW, 58);
            }
            else _scopeGroup.Visible = false;
            int titleX = 68;
            int titleW = Math.Max(120, _headerCard.Width - titleX - 16 - (scopeW > 0 ? scopeW + 14 : 0));
            _titleLabel.SetBounds(titleX, 12, titleW, 27);
            _subtitleLabel.SetBounds(titleX, 39, titleW, 24);

            int navY = pad + headerH + 10;
            int x = pad;
            _backButton.SetBounds(x, navY, 78, 36); x += 78 + 6;
            _upButton.SetBounds(x, navY, 88, 36); x += 88 + 6;
            _refreshButton.SetBounds(x, navY, 78, 36); x += 78 + 8;
            _goButton.SetBounds(w - pad - 66, navY, 66, 36);
            _addressField.SetBounds(x, navY, Math.Max(100, _goButton.Left - 8 - x), 36);

            int contentY = navY + 36 + 10;
            int footerH = 40;
            int footerY = h - 14 - footerH;
            int contentH = Math.Max(140, footerY - 10 - contentY);
            int sidebarW = 204;
            _sidebarCard.SetBounds(pad, contentY, sidebarW, contentH);
            _listCard.SetBounds(pad + sidebarW + 10, contentY, innerW - sidebarW - 10, contentH);

            _sidebarTitle.SetBounds(16, 10, sidebarW - 32, 22);
            _sidebarList.SetBounds(8, 37, sidebarW - 16, Math.Max(40, contentH - 45));

            int listW = _listCard.Width;
            int listH = _listCard.Height;
            _chooseCurrentButton.SetBounds(listW - 18 - 126, 8, 126, 32);
            _countLabel.SetBounds(18, 11, Math.Max(60, listW - 18 - 126 - 28), 24);
            int listTop = 48;
            int listHgt = Math.Max(40, listH - listTop - 6);
            _folderList.SetBounds(6, listTop, Math.Max(100, listW - 12), listHgt);
            _emptyLabel.SetBounds(_folderList.Left + 12, _folderList.Top + 8, _folderList.Width - 24, Math.Max(30, _folderList.Height - 16));
            _emptyLabel.BringToFront();

            _newFolderButton.SetBounds(pad, footerY, 106, footerH);
            int selectW = 150;
            _selectButton.SetBounds(w - pad - selectW, footerY, selectW, footerH);
            _cancelButton.SetBounds(_selectButton.Left - 8 - 84, footerY, 84, footerH);
            int previewX = _newFolderButton.Right + 12;
            _previewLabel.SetBounds(previewX, footerY, Math.Max(50, _cancelButton.Left - 10 - previewX), footerH);
        }

        private void InitializeLocation()
        {
            BuildSidebar();
            string start = _initialPath;
            if (!IsExistingDirectory(start))
            {
                start = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!IsExistingDirectory(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!IsExistingDirectory(start)) start = Environment.CurrentDirectory;
                if (!IsExistingDirectory(start))
                {
                    List<string> roots = GetReadyDriveRoots();
                    if (roots.Count > 0) start = roots[0];
                }
            }
            if (!IsExistingDirectory(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            NavigateTo(start, true);
        }

        private static bool IsExistingDirectory(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try { return Directory.Exists(path); } catch { return false; }
        }

        private static List<string> GetReadyDriveRoots()
        {
            List<string> roots = new List<string>();
            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                for (int i = 0; i < drives.Length; i++)
                {
                    try { if (drives[i].IsReady) roots.Add(drives[i].RootDirectory.FullName); } catch { }
                }
            }
            catch { }
            roots.Sort(StringComparer.OrdinalIgnoreCase);
            return roots;
        }

        private void BuildSidebar()
        {
            _sidebarList.BeginUpdate();
            _sidebarList.Items.Clear();
            _sidebarList.Items.Add(new PlaceItem { Text = "快速访问", IsHeader = true });
            AddPlace("桌面", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), false);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (profile.Length > 0) AddPlace("下载", Path.Combine(profile, "Downloads"), false);
            AddPlace("文档", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), false);
            _sidebarList.Items.Add(new PlaceItem { Text = "此电脑", IsHeader = true });
            try
            {
                DriveInfo[] drives = DriveInfo.GetDrives();
                Array.Sort(drives, delegate(DriveInfo a, DriveInfo b) { return StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name); });
                for (int i = 0; i < drives.Length; i++)
                {
                    DriveInfo d = drives[i];
                    try
                    {
                        if (!d.IsReady) continue;
                        string root = d.RootDirectory.FullName;
                        string volume = "";
                        try { volume = d.VolumeLabel; } catch { }
                        string typeName = DriveTypeName(d.DriveType);
                        string label = volume.Length > 0 ? volume + " (" + root.TrimEnd('\\') + ")" : typeName + " (" + root.TrimEnd('\\') + ")";
                        _sidebarList.Items.Add(new PlaceItem { Text = label, Path = root, IsDrive = true });
                    }
                    catch { }
                }
            }
            catch { }
            _sidebarList.EndUpdate();
            _activeSidebarIndex = -1;
        }

        private void AddPlace(string text, string path, bool isDrive)
        {
            if (string.IsNullOrEmpty(path) || !IsExistingDirectory(path)) return;
            for (int i = 0; i < _sidebarList.Items.Count; i++)
            {
                PlaceItem existing = _sidebarList.Items[i] as PlaceItem;
                if (existing != null && !existing.IsHeader && string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase)) return;
            }
            _sidebarList.Items.Add(new PlaceItem { Text = text, Path = path, IsDrive = isDrive });
        }

        private static string DriveTypeName(DriveType type)
        {
            switch (type)
            {
                case DriveType.Fixed: return "本地磁盘";
                case DriveType.Removable: return "可移动磁盘";
                case DriveType.Network: return "网络驱动器";
                case DriveType.CDRom: return "光盘驱动器";
                case DriveType.Ram: return "RAM 磁盘";
                default: return "磁盘";
            }
        }

        private bool TryNormalizeDirectory(string input, out string normalized)
        {
            normalized = "";
            if (string.IsNullOrEmpty(input)) return false;
            string text = input.Trim().Trim('"').Trim();
            if (text.Length == 0) return false;
            try
            {
                if (!Path.IsPathRooted(text)) text = Path.Combine(_currentPath.Length > 0 ? _currentPath : Environment.CurrentDirectory, text);
                normalized = PathUtil.NormalizeDirectory(text);
                return Directory.Exists(normalized);
            }
            catch { return false; }
        }

        private bool NavigateTo(string path, bool addHistory)
        {
            string normalized;
            if (!TryNormalizeDirectory(path, out normalized))
            {
                ShowInlineMessage("找不到文件夹：" + (path ?? ""), true);
                return false;
            }
            if (addHistory)
            {
                if (_historyIndex < _history.Count - 1) _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);
                if (_history.Count == 0 || !string.Equals(_history[_history.Count - 1], normalized, StringComparison.OrdinalIgnoreCase))
                {
                    _history.Add(normalized);
                    _historyIndex = _history.Count - 1;
                }
                else _historyIndex = _history.Count - 1;
            }
            _currentPath = normalized;
            _selectedFolderPath = "";
            _addressField.Inner.Text = normalized;
            LoadFolders();
            SetSidebarActiveByPath();
            UpdateNavigationButtons();
            UpdateSelectionState();
            return true;
        }

        private void LoadFolders()
        {
            _folderList.BeginUpdate();
            _folderList.Items.Clear();
            string error = null;
            try
            {
                DirectoryInfo di = new DirectoryInfo(_currentPath);
                DirectoryInfo[] dirs = di.GetDirectories("*", SearchOption.TopDirectoryOnly);
                Array.Sort(dirs, delegate(DirectoryInfo a, DirectoryInfo b) { return StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name); });
                for (int i = 0; i < dirs.Length; i++)
                {
                    FolderItem item = new FolderItem();
                    item.Name = dirs[i].Name;
                    item.FullPath = dirs[i].FullName;
                    try { item.Modified = dirs[i].LastWriteTime; } catch { item.Modified = DateTime.MinValue; }
                    _folderList.Items.Add(item);
                }
            }
            catch (Exception ex) { error = ex.Message; }
            _folderList.EndUpdate();

            int count = _folderList.Items.Count;
            _countLabel.Text = "子文件夹 · " + count.ToString("N0") + " 个";
            if (count == 0)
            {
                _emptyLabel.Text = error != null ? "无法读取这个文件夹：\n" + error : "这个文件夹下没有子文件夹\n可以点「选择当前文件夹」直接选择它";
                _emptyLabel.ForeColor = error != null ? Theme.Danger : Theme.Muted;
                _emptyLabel.Visible = true;
            }
            else _emptyLabel.Visible = false;
            _folderList.TopIndex = 0;
        }

        private void UpdateNavigationButtons()
        {
            _backButton.Enabled = _historyIndex > 0;
            string parent = "";
            try { parent = Path.GetDirectoryName(_currentPath); } catch { }
            _upButton.Enabled = !string.IsNullOrEmpty(parent) && IsExistingDirectory(parent);
        }

        private void SetSidebarActiveByPath()
        {
            int found = -1;
            for (int i = 0; i < _sidebarList.Items.Count; i++)
            {
                PlaceItem it = _sidebarList.Items[i] as PlaceItem;
                if (it != null && !it.IsHeader && string.Equals(PathUtil.NormalizeDirectory(it.Path), _currentPath, StringComparison.OrdinalIgnoreCase)) { found = i; break; }
            }
            _activeSidebarIndex = found;
            if (found >= 0) _sidebarList.SelectedIndex = found;
            else _sidebarList.ClearSelected();
            _sidebarList.Invalidate();
        }

        private void UpdateSelectionState()
        {
            bool hasSelected = _selectedFolderPath.Length > 0 && IsExistingDirectory(_selectedFolderPath);
            if (hasSelected)
            {
                _previewLabel.Text = "将选择：" + _selectedFolderPath;
                _selectButton.Text = "选择所选文件夹";
            }
            else
            {
                _previewLabel.Text = "将选择当前文件夹：" + _currentPath;
                _selectButton.Text = "选择当前文件夹";
            }
            _previewLabel.ForeColor = Theme.Muted;
        }

        private void ShowInlineMessage(string message, bool error)
        {
            _previewLabel.Text = message;
            _previewLabel.ForeColor = error ? Theme.Danger : Theme.Muted;
        }

        private void GoBack()
        {
            if (_historyIndex <= 0) return;
            _historyIndex--;
            NavigateTo(_history[_historyIndex], false);
        }

        private void GoUp()
        {
            string parent = "";
            try { parent = Path.GetDirectoryName(_currentPath); } catch { }
            if (!string.IsNullOrEmpty(parent)) NavigateTo(parent, true);
        }

        private void GoFromAddress()
        {
            string typed = _addressField.Inner.Text;
            if (!NavigateTo(typed, true)) return;
            _folderList.Focus();
        }

        private void RefreshCurrent()
        {
            // Re-read drives so newly inserted removable media appears, then refresh the folder list.
            BuildSidebar();
            SetSidebarActiveByPath();
            LoadFolders();
            UpdateNavigationButtons();
            UpdateSelectionState();
            _sidebarList.Invalidate();
        }

        private void AddressField_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                GoFromAddress();
            }
        }

        private void SidebarList_MeasureItem(object sender, MeasureItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _sidebarList.Items.Count) { e.ItemHeight = 38; return; }
            PlaceItem it = _sidebarList.Items[e.Index] as PlaceItem;
            e.ItemHeight = (it != null && it.IsHeader) ? 30 : 38;
        }

        private void SidebarList_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _sidebarList.Items.Count) return;
            PlaceItem it = _sidebarList.Items[e.Index] as PlaceItem;
            if (it == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool selected = e.Index == _activeSidebarIndex && !it.IsHeader;
            using (SolidBrush bg = new SolidBrush(selected ? Theme.PrimaryLight : Theme.Card)) g.FillRectangle(bg, e.Bounds);
            if (it.IsHeader)
            {
                using (Font hf = Theme.Font(8.4f, FontStyle.Bold))
                    TextRenderer.DrawText(g, it.Text, hf, new Rectangle(e.Bounds.X + 14, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                return;
            }
            int cy = e.Bounds.Y + e.Bounds.Height / 2;
            if (it.IsDrive)
            {
                RectangleF drive = new RectangleF(e.Bounds.X + 14, cy - 7, 19, 13);
                Theme.DrawRounded(g, selected ? Theme.Primary : Theme.Subtle, 1.4f, drive, 2.5f);
                using (SolidBrush dot = new SolidBrush(selected ? Theme.Primary : Theme.Subtle)) g.FillEllipse(dot, drive.Right - 5, cy - 2.5f, 2.5f, 2.5f);
                using (Pen line = new Pen(selected ? Theme.Primary : Theme.Subtle, 1.2f)) g.DrawLine(line, drive.X + 4, cy + 4, drive.X + 10, cy + 4);
            }
            else
            {
                using (Font f = Theme.IconFont(12f))
                    TextRenderer.DrawText(g, "\uE8B7", f, new Rectangle(e.Bounds.X + 10, e.Bounds.Y, 27, e.Bounds.Height), selected ? Theme.Primary : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
            using (Font tf = Theme.Font(9.2f, selected ? FontStyle.Bold : FontStyle.Regular))
                TextRenderer.DrawText(g, it.Text, tf, new Rectangle(e.Bounds.X + 43, e.Bounds.Y, e.Bounds.Width - 49, e.Bounds.Height), selected ? Theme.PrimaryPressed : Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private void SidebarList_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int i = _sidebarList.IndexFromPoint(e.Location);
            if (i < 0 || i >= _sidebarList.Items.Count) return;
            PlaceItem it = _sidebarList.Items[i] as PlaceItem;
            if (it == null) return;
            if (it.IsHeader)
            {
                if (_activeSidebarIndex >= 0) _sidebarList.SelectedIndex = _activeSidebarIndex; else _sidebarList.ClearSelected();
                return;
            }
            NavigateTo(it.Path, true);
        }

        private void SidebarList_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            int i = _sidebarList.SelectedIndex;
            if (i < 0 || i >= _sidebarList.Items.Count) return;
            PlaceItem it = _sidebarList.Items[i] as PlaceItem;
            e.SuppressKeyPress = true;
            if (it == null) return;
            if (it.IsHeader)
            {
                if (_activeSidebarIndex >= 0) _sidebarList.SelectedIndex = _activeSidebarIndex; else _sidebarList.ClearSelected();
                return;
            }
            NavigateTo(it.Path, true);
        }

        private void FolderList_SelectedIndexChanged(object sender, EventArgs e)
        {
            FolderItem it = _folderList.SelectedItem as FolderItem;
            _selectedFolderPath = it == null ? "" : it.FullPath;
            UpdateSelectionState();
        }

        private void FolderList_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _folderList.Items.Count) return;
            FolderItem it = _folderList.Items[e.Index] as FolderItem;
            if (it == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush bg = new SolidBrush(selected ? Theme.PrimaryLight : Theme.Card)) g.FillRectangle(bg, e.Bounds);

            RectangleF iconRect = new RectangleF(e.Bounds.X + 12, e.Bounds.Y + (e.Bounds.Height - 28) / 2f, 28, 28);
            using (SolidBrush ib = new SolidBrush(selected ? Color.FromArgb(219, 234, 254) : Theme.PrimaryLight)) g.FillEllipse(ib, iconRect);
            using (Font f = Theme.IconFont(11.5f))
                TextRenderer.DrawText(g, "\uE8B7", f, Rectangle.Round(iconRect), Theme.Primary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            int dateW = 142;
            Rectangle dateRect = new Rectangle(e.Bounds.Right - dateW - 12, e.Bounds.Y, dateW, e.Bounds.Height);
            string date = it.Modified.Year > 1900 ? it.Modified.ToString("yyyy-MM-dd HH:mm") : "";
            using (Font dateFont = Theme.Font(8.4f, FontStyle.Regular))
                TextRenderer.DrawText(g, date, dateFont, dateRect, selected ? Color.FromArgb(86, 107, 146) : Theme.Subtle, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            Rectangle nameRect = new Rectangle(e.Bounds.X + 50, e.Bounds.Y, Math.Max(40, dateRect.Left - 10 - e.Bounds.X - 50), e.Bounds.Height);
            using (Font nameFont = Theme.Font(9.7f, selected ? FontStyle.Bold : FontStyle.Regular))
                TextRenderer.DrawText(g, it.Name, nameFont, nameRect, selected ? Theme.PrimaryPressed : Theme.Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private void FolderList_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int index = _folderList.IndexFromPoint(e.Location);
            if (index < 0 || index >= _folderList.Items.Count) return;
            FolderItem it = _folderList.Items[index] as FolderItem;
            if (it != null) NavigateTo(it.FullPath, true);
        }

        private void FolderList_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                FolderItem it = _folderList.SelectedItem as FolderItem;
                if (it != null) { e.SuppressKeyPress = true; NavigateTo(it.FullPath, true); }
            }
            else if (e.KeyCode == Keys.Back && !e.Control && !e.Alt)
            {
                e.SuppressKeyPress = true;
                GoUp();
            }
        }

        private void AcceptSelection()
        {
            string path = _selectedFolderPath.Length > 0 && IsExistingDirectory(_selectedFolderPath) ? _selectedFolderPath : _currentPath;
            AcceptPath(path);
        }

        private void AcceptPath(string path)
        {
            if (!IsExistingDirectory(path))
            {
                ShowInlineMessage("这个文件夹已经不存在，请刷新后重新选择：" + path, true);
                return;
            }
            SelectedPath = path;
            Recursive = _showScope && _scopeGroup.SelectedIndex == 1;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void CreateNewFolder()
        {
            using (Form prompt = new Form())
            {
                prompt.Text = "新建文件夹";
                prompt.FormBorderStyle = FormBorderStyle.FixedDialog;
                prompt.StartPosition = FormStartPosition.CenterParent;
                prompt.MinimizeBox = false;
                prompt.MaximizeBox = false;
                prompt.ShowInTaskbar = false;
                prompt.ClientSize = new Size(410, 154);
                prompt.BackColor = Theme.Background;
                prompt.Font = Theme.Font(9f, FontStyle.Regular);
                prompt.Icon = Icon;

                Label caption = new Label();
                caption.Text = "在当前文件夹中新建一个子文件夹：";
                caption.Font = Theme.Font(9.3f, FontStyle.Regular);
                caption.ForeColor = Theme.Text;
                caption.BackColor = Theme.Background;
                caption.AutoSize = false;
                caption.SetBounds(16, 14, 378, 23);
                caption.UseMnemonic = false;

                FieldBox nameField = new FieldBox(false);
                nameField.BackColor = Theme.Background;
                nameField.SetBounds(16, 43, 378, 36);
                nameField.SetPlaceholder("输入文件夹名称");
                nameField.Inner.Text = "新建文件夹";

                ModernButton ok = MakeButton("创建", ButtonKind.Primary, "");
                ok.SetBounds(226, 100, 80, 36);
                ModernButton cancel = MakeButton("取消", ButtonKind.Secondary, "");
                cancel.SetBounds(314, 100, 80, 36);
                cancel.DialogResult = DialogResult.Cancel;
                prompt.AcceptButton = ok;
                prompt.CancelButton = cancel;
                ok.Click += delegate
                {
                    string name = nameField.Inner.Text.Trim();
                    if (name.Length == 0) { MessageBox.Show(prompt, "请输入文件夹名称。", "新建文件夹", MessageBoxButtons.OK, MessageBoxIcon.Information); nameField.Inner.Focus(); return; }
                    if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith(".") || name.EndsWith(" "))
                    { MessageBox.Show(prompt, "文件夹名称包含无效字符，或以点号/空格结尾。", "新建文件夹", MessageBoxButtons.OK, MessageBoxIcon.Warning); nameField.Inner.Focus(); return; }
                    string target = Path.Combine(_currentPath, name);
                    if (Directory.Exists(target)) { MessageBox.Show(prompt, "已经存在同名文件夹，请换一个名称。", "新建文件夹", MessageBoxButtons.OK, MessageBoxIcon.Information); nameField.Inner.Focus(); return; }
                    if (File.Exists(target)) { MessageBox.Show(prompt, "当前位置已有同名文件，请换一个名称。", "新建文件夹", MessageBoxButtons.OK, MessageBoxIcon.Information); nameField.Inner.Focus(); return; }
                    try { Directory.CreateDirectory(target); }
                    catch (Exception ex) { MessageBox.Show(prompt, "无法创建文件夹：" + ex.Message, "新建文件夹", MessageBoxButtons.OK, MessageBoxIcon.Warning); nameField.Inner.Focus(); return; }
                    prompt.DialogResult = DialogResult.OK;
                };

                prompt.Controls.AddRange(new Control[] { caption, nameField, ok, cancel });
                prompt.Shown += delegate { nameField.Inner.Focus(); nameField.Inner.SelectAll(); };
                if (prompt.ShowDialog(this) == DialogResult.OK)
                {
                    LoadFolders();
                    for (int i = 0; i < _folderList.Items.Count; i++)
                    {
                        FolderItem it = _folderList.Items[i] as FolderItem;
                        if (it != null && string.Equals(it.Name, nameField.Inner.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            _folderList.SelectedIndex = i;
                            _folderList.TopIndex = Math.Max(0, i - 2);
                            break;
                        }
                    }
                    _folderList.Focus();
                }
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.Control) == Keys.Control && (keyData & Keys.KeyCode) == Keys.L)
            {
                _addressField.Inner.Focus();
                _addressField.Inner.SelectAll();
                return true;
            }
            if ((keyData & Keys.Alt) == Keys.Alt && (keyData & Keys.KeyCode) == Keys.Up)
            {
                GoUp();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // Composite the dialog's child windows so navigation, selection changes and
                // resizing are painted bottom-up in one frame instead of flashing child by child.
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
                return cp;
            }
        }
    }
}
