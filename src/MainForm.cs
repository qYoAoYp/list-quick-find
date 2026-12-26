using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;
using ListQuickFind.Core;
using ListQuickFind.UI;

namespace ListQuickFind
{
    internal sealed class MainForm : Form
    {
        private const string DefaultFooter = "就绪 · 请先点击「选择文件库」，再填写文件名清单";

        private readonly HeroBanner _hero;
        private readonly RoundedPanel _libraryCard;
        private readonly Label _libraryPathLabel;
        private readonly Label _libraryMetaLabel;
        private readonly ModernButton _openFolderButton;
        private readonly ModernButton _exportButton;
        private readonly ModernButton _clearButton;
        private readonly ModernButton _helpButton;
        private readonly KeywordCard _keywordCard;
        private readonly SettingsCard _settings;
        private readonly ResultsCard _results;
        private readonly Panel _footerPanel;
        private readonly Label _footerStatus;
        private readonly Label _footerTimeLabel;
        private readonly ToolTip _tips;
        private readonly Timer _clockTimer;
        private readonly Timer _keywordDebounce;
        private readonly bool _autoPromptForLibrary;
        private readonly LibraryMemoryStore _memory;
        private readonly SaveDirectoryMemoryStore _saveMemory;
        private readonly ConflictPolicyMemoryStore _conflictMemory;

        private List<FileEntry> _libraryFiles = new List<FileEntry>();
        private List<string> _libraryWarnings = new List<string>();
        private string _libraryRoot = "";
        private bool _libraryRecursive;
        private bool _libraryLoaded;
        private bool _loading;
        private bool _busy;
        private bool _stopping;
        private bool _suppressKeywordEvents;
        private BackgroundWorker _libraryWorker;
        private int _libraryLoadRequestId;
        private BackgroundWorker _searchWorker;
        private TaskSummary _lastSummary;
        private DateTime _runStart;
        private int _lastKeywordCount;
        private double _displayMatched;
        private double _displaySuccess;
        private int _lastUiRowNumber;
        private HashSet<int> _uiAddedRows = new HashSet<int>();
        private int _liveSuccess, _liveNotFound, _liveSkipped, _liveFailed, _liveRows;
        private int _liveKeywordsDone, _liveTotalKeywords;
        private List<string> _loadingWarnings = new List<string>();
        private bool _lastPickerRecursive = true;
        private bool _libraryRemembered;

        public MainForm(bool autoPromptForLibrary = true, string memoryFilePath = null, string saveMemoryFilePath = null, string conflictMemoryFilePath = null)
        {
            _autoPromptForLibrary = autoPromptForLibrary;
            _memory = new LibraryMemoryStore(string.IsNullOrEmpty(memoryFilePath) ? LibraryMemoryStore.GetDefaultFilePath() : memoryFilePath);
            _saveMemory = new SaveDirectoryMemoryStore(string.IsNullOrEmpty(saveMemoryFilePath) ? SaveDirectoryMemoryStore.GetDefaultFilePath() : saveMemoryFilePath);
            _conflictMemory = new ConflictPolicyMemoryStore(string.IsNullOrEmpty(conflictMemoryFilePath) ? ConflictPolicyMemoryStore.GetDefaultFilePath() : conflictMemoryFilePath);
            Text = "清单快找 · 批量文件查找与移动存储";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Background;
            Font = Theme.Font(9f, FontStyle.Regular);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1400, 900);
            MinimumSize = new Size(1120, 760);
            DoubleBuffered = true;
            KeyPreview = true;
            AllowDrop = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _tips = new ToolTip();
            _tips.AutoPopDelay = 12000;
            _tips.InitialDelay = 350;
            _tips.ReshowDelay = 150;
            _tips.ShowAlways = true;

            _hero = new HeroBanner();
            _hero.Dock = DockStyle.Fill;
            _hero.Margin = new Padding(0);

            _libraryCard = new RoundedPanel();
            _libraryCard.Dock = DockStyle.Fill;
            _libraryCard.Margin = new Padding(0);
            _libraryCard.FillColor = Theme.Card;
            _libraryCard.BorderColor = Theme.Border;
            _libraryCard.CornerRadius = 16;
            _libraryCard.Paint += LibraryCard_Paint;

            _libraryPathLabel = new Label();
            _libraryPathLabel.Text = "尚未加载文件库";
            _libraryPathLabel.Font = Theme.Font(11.2f, FontStyle.Bold);
            _libraryPathLabel.ForeColor = Theme.Ink;
            _libraryPathLabel.BackColor = Theme.Card;
            _libraryPathLabel.AutoSize = false;
            _libraryPathLabel.AutoEllipsis = true;
            _libraryPathLabel.TextAlign = ContentAlignment.MiddleLeft;
            _libraryPathLabel.UseMnemonic = false;

            _libraryMetaLabel = new Label();
            _libraryMetaLabel.Text = "点击「选择文件库」，在界面中挑选文件夹";
            _libraryMetaLabel.Font = Theme.Font(8.6f, FontStyle.Regular);
            _libraryMetaLabel.ForeColor = Theme.Muted;
            _libraryMetaLabel.BackColor = Theme.Card;
            _libraryMetaLabel.AutoSize = false;
            _libraryMetaLabel.AutoEllipsis = true;
            _libraryMetaLabel.TextAlign = ContentAlignment.MiddleLeft;
            _libraryMetaLabel.UseMnemonic = false;

            _openFolderButton = new ModernButton();
            _openFolderButton.Text = "选择文件库";
            _openFolderButton.Kind = ButtonKind.Soft;
            _openFolderButton.IconGlyph = "\uE8B7";
            _openFolderButton.Font = Theme.Font(9.2f, FontStyle.Bold);
            _openFolderButton.AccessibleName = "选择文件库，打开内置文件夹选择器";

            _exportButton = new ModernButton();
            _exportButton.Text = "导出日志";
            _exportButton.Kind = ButtonKind.Ghost;
            _exportButton.IconGlyph = "\uE74E";
            _exportButton.AccessibleName = "导出日志";

            _clearButton = new ModernButton();
            _clearButton.Text = "清空数据";
            _clearButton.Kind = ButtonKind.DangerOutline;
            _clearButton.IconGlyph = "\uE74D";
            _clearButton.AccessibleName = "清空数据";

            _helpButton = new ModernButton();
            _helpButton.Text = "使用帮助";
            _helpButton.Kind = ButtonKind.Ghost;
            _helpButton.IconGlyph = "\uE897";
            _helpButton.AccessibleName = "使用帮助";

            _libraryCard.Controls.AddRange(new Control[] { _libraryPathLabel, _libraryMetaLabel, _openFolderButton, _exportButton, _clearButton, _helpButton });

            _keywordCard = new KeywordCard();
            _keywordCard.Dock = DockStyle.Fill;
            _keywordCard.Margin = new Padding(0);

            _settings = new SettingsCard();
            _settings.Dock = DockStyle.Fill;
            _settings.Margin = new Padding(0);
            string rememberedSavePath = _saveMemory.Load();
            if (rememberedSavePath.Length > 0) _settings.SavePath = rememberedSavePath;
            ConflictPolicy? rememberedConflict = _conflictMemory.Load();
            if (rememberedConflict.HasValue) _settings.ConflictCombo.SelectedIndex = (int)rememberedConflict.Value;

            _results = new ResultsCard();
            _results.Dock = DockStyle.Fill;
            _results.Margin = new Padding(0);

            _footerPanel = new Panel();
            _footerPanel.Dock = DockStyle.Fill;
            _footerPanel.Margin = new Padding(0);
            _footerPanel.BackColor = Theme.Background;

            _footerStatus = new Label();
            _footerStatus.Text = DefaultFooter;
            _footerStatus.Font = Theme.Font(8.8f, FontStyle.Regular);
            _footerStatus.ForeColor = Theme.Muted;
            _footerStatus.BackColor = Theme.Background;
            _footerStatus.AutoSize = false;
            _footerStatus.AutoEllipsis = true;
            _footerStatus.TextAlign = ContentAlignment.MiddleLeft;
            _footerStatus.UseMnemonic = false;

            _footerTimeLabel = new Label();
            _footerTimeLabel.Text = "尚未开始";
            _footerTimeLabel.Font = Theme.Font(8.8f, FontStyle.Regular);
            _footerTimeLabel.ForeColor = Theme.Muted;
            _footerTimeLabel.BackColor = Theme.Background;
            _footerTimeLabel.AutoSize = false;
            _footerTimeLabel.AutoEllipsis = true;
            _footerTimeLabel.TextAlign = ContentAlignment.MiddleRight;
            _footerTimeLabel.UseMnemonic = false;

            _footerPanel.Controls.Add(_footerStatus);
            _footerPanel.Controls.Add(_footerTimeLabel);
            _footerPanel.Resize += delegate { LayoutFooter(); };

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.Background;
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.Padding = new Padding(20, 14, 20, 8);
            root.Margin = new Padding(0);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 98f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 12f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 12f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26f));
            root.Controls.Add(_hero, 0, 0);
            root.Controls.Add(_libraryCard, 0, 2);
            root.Controls.Add(_footerPanel, 0, 5);

            TableLayoutPanel mainLayout = new TableLayoutPanel();
            mainLayout.Dock = DockStyle.Fill;
            mainLayout.BackColor = Theme.Background;
            mainLayout.ColumnCount = 3;
            mainLayout.RowCount = 1;
            mainLayout.Margin = new Padding(0);
            mainLayout.Padding = new Padding(0);
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300f));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 14f));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            mainLayout.Controls.Add(_keywordCard, 0, 0);

            TableLayoutPanel rightLayout = new TableLayoutPanel();
            rightLayout.Dock = DockStyle.Fill;
            rightLayout.BackColor = Theme.Background;
            rightLayout.ColumnCount = 1;
            rightLayout.RowCount = 3;
            rightLayout.Margin = new Padding(0);
            rightLayout.Padding = new Padding(0);
            rightLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 296f));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 12f));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            rightLayout.Controls.Add(_settings, 0, 0);
            rightLayout.Controls.Add(_results, 0, 2);
            mainLayout.Controls.Add(rightLayout, 2, 0);
            root.Controls.Add(mainLayout, 0, 4);

            Controls.Add(root);

            _clockTimer = new Timer();
            _clockTimer.Interval = 200;
            _keywordDebounce = new Timer();
            _keywordDebounce.Interval = 180;

            HookEvents();
            LayoutFooter();
            LayoutLibraryCard();
            Resize += delegate { PerformLayout(); };
            ApplyUiState();
            UpdateLibraryLabels();
            RefreshKeywordMeta(true);
        }

        private void HookEvents()
        {
            _openFolderButton.Click += delegate { ChooseLibrary(_lastPickerRecursive); };
            _exportButton.Click += delegate { ExportLog(); };
            _clearButton.Click += delegate { ClearAll(); };
            _helpButton.Click += delegate { ShowHelp(); };

            _settings.ChooseButton.Click += delegate { ChooseSaveDirectory(); };
            _settings.OpenButton.Click += delegate { OpenSaveDirectory(); };
            _settings.StartButton.Click += delegate { if (_busy) StopSearch(); else StartSearch(); };
            _settings.ActionChanged += delegate { UpdateSettingsDependentForPath(); };
            _settings.SavePathChanged += OnSavePathChanged;
            _settings.ConflictChanged += OnConflictPolicyChanged;

            _keywordCard.ImportButton.Click += delegate { ImportKeywords(); };
            _keywordCard.CleanButton.Click += delegate { CleanKeywordsManually(); };
            _keywordCard.AutoCleanChanged += delegate { RefreshKeywordMeta(false); };
            _keywordCard.ListField.Inner.TextChanged += OnKeywordTextChanged;
            _keywordCard.ListField.Inner.KeyDown += KeywordList_KeyDown;

            _clockTimer.Tick += delegate { UpdateClock(); };
            _keywordDebounce.Tick += delegate { _keywordDebounce.Stop(); RefreshKeywordMeta(false); };

            _tips.SetToolTip(_openFolderButton, "打开内置文件夹选择器，选择文件库并设置是否包含子文件夹");
            _tips.SetToolTip(_exportButton, "将最近一次运行日志导出为 TXT，或把结果导出为 CSV");
            _tips.SetToolTip(_clearButton, "清空界面数据并忘记已记住的文件库、存放位置和重名设置（不会删除磁盘文件）");
            _tips.SetToolTip(_helpButton, "查看使用步骤与匹配方式说明");
            _tips.SetToolTip(_settings.ChooseButton, "选择查找后的存放文件夹（会记住上次位置）");
            _tips.SetToolTip(_settings.OpenButton, "在资源管理器中打开保存位置");
            _tips.SetToolTip(_settings.StartButton, "开始查找并处理（F5）");
            _tips.SetToolTip(_settings.ClassifySwitch, "按清单项在保存位置下建立同名子文件夹，并把匹配文件放入对应文件夹");
            _tips.SetToolTip(_settings.ConflictCombo, "目标位置已有同名文件时的处理方式（会记住上次选择）");
            _tips.SetToolTip(_keywordCard.ImportButton, "从 TXT 文本文件导入文件名清单，一行一个");
            _tips.SetToolTip(_keywordCard.CleanButton, "去掉空行、重复项和首尾空格，整理清单");
            _tips.SetToolTip(_keywordCard.AutoCleanSwitch, "开启：开始查找前自动清理清单；关闭：按左侧原样内容查找，仍可点「整理清单」手动整理");

            _libraryCard.Resize += delegate { LayoutLibraryCard(); };

            Shown += delegate
            {
                _keywordCard.ListField.Inner.Focus();
                if (_autoPromptForLibrary)
                {
                    BeginInvoke(new MethodInvoker(delegate
                    {
                        BeginAutoLibraryFlow();
                    }));
                }
            };
            FormClosing += MainForm_FormClosing;
            DragEnter += MainForm_DragEnter;
            DragDrop += MainForm_DragDrop;
        }

        private void LibraryCard_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF iconRect = new RectangleF(20, 16, 44, 44);
            Theme.FillRounded(g, Theme.PrimaryLight, iconRect, 12);
            using (Font f = Theme.IconFont(15.5f))
            {
                TextRenderer.DrawText(g, "\uE8B7", f, Rectangle.Round(iconRect), Theme.Primary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }

        private void LayoutLibraryCard()
        {
            int w = _libraryCard.ClientSize.Width;
            if (w < 200) return;
            int wOpen = 144, wExport = 102, wClear = 100, wHelp = 100, gap = 8;
            int total = wOpen + wExport + wClear + wHelp + gap * 3;
            int x = w - 20 - total;
            int buttonsStartX = x;
            int y = 20;
            _openFolderButton.SetBounds(x, y, wOpen, 36); x += wOpen + gap;
            _exportButton.SetBounds(x, y, wExport, 36); x += wExport + gap;
            _clearButton.SetBounds(x, y, wClear, 36); x += wClear + gap;
            _helpButton.SetBounds(x, y, wHelp, 36);
            // Keep both lines inside the free area to the left of the button group.
            // (Letting the label span behind the buttons can cover their text on real screen paints.)
            int labelW = Math.Max(100, buttonsStartX - 12 - 78);
            _libraryPathLabel.SetBounds(78, 13, labelW, 27);
            _libraryMetaLabel.SetBounds(78, 40, labelW, 22);
        }

        private void LayoutFooter()
        {
            int w = _footerPanel.ClientSize.Width;
            if (w <= 0) return;
            int timeW = Math.Min(460, Math.Max(210, w / 2));
            _footerTimeLabel.SetBounds(w - timeW - 4, 0, timeW, 24);
            _footerStatus.SetBounds(4, 0, Math.Max(60, w - timeW - 18), 24);
        }

        private string GetDialogStartPath()
        {
            string candidate = _loading ? _libraryPathLabel.Text : _libraryRoot;
            if (candidate.Length > 0 && Directory.Exists(candidate)) return candidate;
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (desktop.Length > 0 && Directory.Exists(desktop)) return desktop;
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (docs.Length > 0 && Directory.Exists(docs)) return docs;
            return Environment.CurrentDirectory;
        }

        private string GetSaveDialogStartPath()
        {
            string current = _settings.SavePath.Trim().Trim('"');
            if (current.Length > 0 && Directory.Exists(current)) return current;
            if (_libraryRoot.Length > 0)
            {
                string parent = null;
                try { parent = Path.GetDirectoryName(_libraryRoot); } catch { }
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) return parent;
            }
            return GetDialogStartPath();
        }

        private void ChooseLibrary(bool recursive)
        {
            if (_busy) return;
            using (FolderPickerDialog dialog = new FolderPickerDialog(
                "选择文件库",
                "点击进入文件夹；在右上角选择加载范围，再点击下方按钮确认。",
                GetDialogStartPath(), true, recursive))
            {
                DialogResult result = dialog.ShowDialog(this);
                _lastPickerRecursive = dialog.Recursive;
                if (result == DialogResult.OK) LoadLibraryAsync(dialog.SelectedPath, dialog.Recursive);
            }
        }

        /// <summary>Called once after startup: restore the remembered library, or show the picker when there is none.</summary>
        private void BeginAutoLibraryFlow()
        {
            if (_libraryLoaded || _busy || _loading || IsDisposed) return;
            LibraryMemory memory = _memory.Load();
            if (memory != null && !string.IsNullOrEmpty(memory.Path) && Directory.Exists(memory.Path))
            {
                _lastPickerRecursive = memory.Recursive;
                SetFooterStatus("正在恢复上次使用的文件库：" + memory.Path, Theme.Primary);
                LoadLibraryAsync(memory.Path, memory.Recursive);
                return;
            }
            if (memory != null && !string.IsNullOrEmpty(memory.Path))
            {
                _lastPickerRecursive = memory.Recursive;
                SetFooterStatus("上次的文件库当前不可用：" + memory.Path + "；请重新选择。", Theme.Warning);
                ChooseLibrary(_lastPickerRecursive);
                return;
            }
            ChooseLibrary(_lastPickerRecursive);
        }

        private void LoadLibraryAsync(string root, bool recursive)
        {
            if (_busy) return;
            // A new selection made while an older scan is still running replaces that scan.
            // Its late events carry an older request id and are ignored.
            int requestId = ++_libraryLoadRequestId;
            if (_libraryWorker != null && _libraryWorker.IsBusy) _libraryWorker.CancelAsync();
            _loading = true;
            _loadingWarnings = new List<string>();
            ApplyUiState();
            _libraryPathLabel.Text = root;
            _libraryMetaLabel.Text = "正在扫描文件夹，请稍候...";
            _libraryMetaLabel.ForeColor = Theme.Primary;
            SetFooterStatus("正在加载文件库...", Theme.Primary);
            _footerTimeLabel.Text = "";

            BackgroundWorker worker = new BackgroundWorker();
            worker.WorkerReportsProgress = true;
            worker.WorkerSupportsCancellation = true;
            worker.DoWork += delegate(object sender, DoWorkEventArgs e)
            {
                LoadLibraryArgs args = (LoadLibraryArgs)e.Argument;
                BackgroundWorker bw = (BackgroundWorker)sender;
                e.Result = LibraryScanner.Scan(args.Root, args.Recursive,
                    delegate { return bw.CancellationPending; },
                    delegate(string message) { bw.ReportProgress(0, message); },
                    delegate(int count) { bw.ReportProgress(1, count); });
            };
            worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
            {
                if (requestId != _libraryLoadRequestId) return;
                if (e.ProgressPercentage == 0)
                {
                    string message = Convert.ToString(e.UserState);
                    if (message.Length > 0) _loadingWarnings.Add(message);
                }
                else
                {
                    _libraryMetaLabel.Text = "正在扫描文件夹... 已找到 " + Convert.ToInt32(e.UserState).ToString("N0") + " 个文件";
                }
            };
            worker.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e)
            {
                if (requestId != _libraryLoadRequestId) { worker.Dispose(); return; }
                _loading = false;
                _libraryWorker = null;
                worker.Dispose();
                if (e.Error != null)
                {
                    UpdateLibraryLabels();
                    ApplyUiState();
                    SetFooterStatus("加载文件库失败：" + e.Error.Message, Theme.Danger);
                    return;
                }
                LibraryScanResult result = e.Result as LibraryScanResult;
                if (result == null)
                {
                    UpdateLibraryLabels();
                    ApplyUiState();
                    SetFooterStatus("文件库加载已取消。", Theme.Warning);
                    return;
                }
                _libraryRoot = result.Root;
                _libraryRecursive = result.Recursive;
                _libraryFiles = result.Files;
                _libraryWarnings = result.Warnings;
                if (_loadingWarnings.Count > 0) _libraryWarnings = new List<string>(_loadingWarnings);
                _libraryLoaded = true;
                _libraryRemembered = _memory.Save(result.Root, result.Recursive);
                _lastSummary = null;
                _results.ResetResults();
                _results.ResetFilter();
                _displayMatched = 0;
                _displaySuccess = 0;
                UpdateLibraryLabels();
                UpdateHeroStats();
                ApplyUiState();
                _footerTimeLabel.Text = "";
                if (_libraryFiles.Count == 0)
                {
                    SetFooterStatus("文件库中没有可读取的文件，请重新选择文件夹。", Theme.Warning);
                }
                else
                {
                    SetFooterStatus("已加载文件库：" + _libraryFiles.Count.ToString("N0") + " 个文件" + (_libraryWarnings.Count > 0 ? "，" + _libraryWarnings.Count + " 条提示" : ""), _libraryWarnings.Count > 0 ? Theme.Warning : Theme.Success);
                }
            };
            _libraryWorker = worker;
            worker.RunWorkerAsync(new LoadLibraryArgs { Root = root, Recursive = recursive });
        }

        private void UpdateLibraryLabels()
        {
            if (!_libraryLoaded)
            {
                _libraryPathLabel.Text = "尚未加载文件库";
                _libraryPathLabel.ForeColor = Theme.Ink;
                _libraryMetaLabel.Text = "点击「选择文件库」，在界面中挑选文件夹";
                _libraryMetaLabel.ForeColor = Theme.Muted;
                _tips.SetToolTip(_libraryPathLabel, "");
                _tips.SetToolTip(_libraryMetaLabel, "");
                return;
            }
            _libraryPathLabel.Text = _libraryRoot;
            _libraryPathLabel.ForeColor = Theme.Ink;
            string meta = _libraryFiles.Count.ToString("N0") + " 个文件 · " + (_libraryRecursive ? "包含所有子文件夹" : "仅顶层文件");
            if (_libraryRemembered) meta += " · 已记住 · Ctrl+O 重选";
            if (_libraryWarnings.Count > 0) meta += " · " + _libraryWarnings.Count + " 条加载提示";
            _libraryMetaLabel.Text = meta;
            _libraryMetaLabel.ForeColor = _libraryWarnings.Count > 0 ? Theme.Warning : Theme.Muted;
            _tips.SetToolTip(_libraryPathLabel, _libraryRoot);
            string metaTip = _libraryRemembered ? "已记住上次文件库；按 Ctrl+O 或点击「选择文件库」可重新选择。" : "";
            if (_libraryWarnings.Count > 0)
            {
                int take = Math.Min(_libraryWarnings.Count, 8);
                metaTip += (metaTip.Length > 0 ? "\n" : "") + string.Join("\n", _libraryWarnings.GetRange(0, take).ToArray()) + (_libraryWarnings.Count > take ? "\n..." : "");
            }
            _tips.SetToolTip(_libraryMetaLabel, metaTip);
        }

        private void ChooseSaveDirectory()
        {
            if (_busy) return;
            using (FolderPickerDialog dialog = new FolderPickerDialog(
                "选择保存位置",
                "点击进入文件夹，选择查找后存放文件的位置；也可以新建文件夹。",
                GetSaveDialogStartPath(), false, false))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _settings.SavePath = dialog.SelectedPath;
                    SetFooterStatus("已设置保存位置：" + dialog.SelectedPath, Theme.Muted);
                }
            }
        }

        private void OnSavePathChanged(object sender, EventArgs e)
        {
            string typed = NormalizeTypedPath(_settings.SavePath);
            if (typed.Length == 0 || !IsFullyQualifiedPath(typed)) return;
            try
            {
                string full = PathUtil.NormalizeDirectory(typed);
                if (!Directory.Exists(full)) return;
                string previous = _saveMemory.Load();
                if (!PathUtil.PathEquals(previous, full)) _saveMemory.Save(full);
            }
            catch { }
        }

        private void OnConflictPolicyChanged(object sender, EventArgs e)
        {
            ConflictPolicy policy = _settings.ConflictPolicy;
            ConflictPolicy? previous = _conflictMemory.Load();
            if (!previous.HasValue || previous.Value != policy) _conflictMemory.Save(policy);
        }

        private void OpenSaveDirectory()
        {
            string path = NormalizeTypedPath(_settings.SavePath);
            if (path.Length == 0 || !Directory.Exists(path))
            {
                SetFooterStatus("保存位置不存在，请先选择或创建文件夹。", Theme.Warning);
                return;
            }
            try { Process.Start("explorer.exe", "\"" + path + "\""); }
            catch (Exception ex) { MessageBox.Show(this, "无法打开保存位置：" + ex.Message, "打开", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void UpdateSettingsDependentForPath()
        {
            // Action changes are handled inside SettingsCard; re-run the full UI state so
            // open/classify controls reflect the new action plus the current folder existence.
            ApplyUiState();
        }

        private static string NormalizeTypedPath(string value)
        {
            if (value == null) return "";
            return value.Trim().Trim('"').Trim();
        }

        private void OnKeywordTextChanged(object sender, EventArgs e)
        {
            if (_suppressKeywordEvents) return;
            _keywordDebounce.Stop();
            _keywordDebounce.Start();
        }

        private void KeywordList_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                StartSearch();
            }
        }

        private KeywordNormalization RefreshKeywordMeta(bool cleaned)
        {
            bool autoClean = _keywordCard.AutoCleanSwitch.Checked;
            KeywordNormalization n = KeywordCleaner.ForSearch(_keywordCard.ListField.Inner.Text, autoClean);
            _lastKeywordCount = n.Keywords.Length;
            _keywordCard.SetBadge(n.Keywords.Length);
            if (!autoClean)
            {
                _keywordCard.SetFooter("文件清单名 " + n.Keywords.Length + " 行 · 自动清理已关闭，按原样查找");
                _keywordCard.SetFooterColor(Theme.Muted);
            }
            else if (cleaned)
            {
                _keywordCard.SetFooter("文件清单名 " + n.Keywords.Length + " 行  [重复项、尾部空格已清除]");
                _keywordCard.SetFooterColor(Theme.Muted);
            }
            else if (n.Keywords.Length == 0)
            {
                _keywordCard.SetFooter("文件清单名 0 行");
                _keywordCard.SetFooterColor(Theme.Muted);
            }
            else
            {
                _keywordCard.SetFooter("文件清单名 " + n.Keywords.Length + " 行 · 查找前自动去重/去空格");
                _keywordCard.SetFooterColor(Theme.Muted);
            }
            UpdateHeroStats();
            return n;
        }

        private KeywordNormalization NormalizeKeywordsInPlace()
        {
            KeywordNormalization n = KeywordCleaner.Normalize(_keywordCard.ListField.Inner.Text);
            if (!string.Equals(n.CleanedText, _keywordCard.ListField.Inner.Text, StringComparison.Ordinal))
            {
                _keywordDebounce.Stop();
                _suppressKeywordEvents = true;
                _keywordCard.ListField.Inner.Text = n.CleanedText;
                _suppressKeywordEvents = false;
                _keywordDebounce.Stop();
            }
            return n;
        }

        private KeywordNormalization PrepareKeywords()
        {
            if (!_keywordCard.AutoCleanSwitch.Checked)
            {
                KeywordNormalization raw = KeywordCleaner.SplitRaw(_keywordCard.ListField.Inner.Text);
                _lastKeywordCount = raw.Keywords.Length;
                _keywordCard.SetBadge(raw.Keywords.Length);
                _keywordCard.SetFooter("文件清单名 " + raw.Keywords.Length + " 行 · 自动清理已关闭，按原样查找");
                _keywordCard.SetFooterColor(Theme.Muted);
                UpdateHeroStats();
                return raw;
            }

            KeywordNormalization n = NormalizeKeywordsInPlace();
            RefreshKeywordMeta(true);
            return n;
        }

        private void CleanKeywordsManually()
        {
            if (_busy) return;
            KeywordNormalization n = NormalizeKeywordsInPlace();
            _lastKeywordCount = n.Keywords.Length;
            _keywordCard.SetBadge(n.Keywords.Length);
            _keywordCard.SetFooter("文件清单名 " + n.Keywords.Length + " 行  [重复项、尾部空格已清除]");
            _keywordCard.SetFooterColor(Theme.Muted);
            UpdateHeroStats();
            if (n.Keywords.Length == 0)
            {
                SetFooterStatus("清单为空：请在左侧每行输入一个文件名或关键词。", Theme.Warning);
                _keywordCard.ListField.Inner.Focus();
            }
            else
            {
                SetFooterStatus("清单已整理：" + n.Keywords.Length + " 行，已去掉空行、重复项和首尾空格。", Theme.Muted);
            }
        }

        private void ImportKeywords()
        {
            if (_busy) return;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "导入文件名清单";
                dialog.Filter = "文本文件 (*.txt;*.csv)|*.txt;*.csv|所有文件 (*.*)|*.*";
                dialog.CheckFileExists = true;
                dialog.Multiselect = false;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                ImportKeywordsFromFile(dialog.FileName, true);
            }
        }

        private void ImportKeywordsFromFile(string path, bool confirmReplace)
        {
            string text;
            try { text = ReadTextSmart(path); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法读取清单文件：" + ex.Message, "导入清单", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (confirmReplace && _keywordCard.ListField.Inner.Text.Trim().Length > 0)
            {
                DialogResult answer = MessageBox.Show(this, "导入清单会替换当前左侧的清单内容。\n\n是否继续？", "导入清单", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes) return;
            }
            _keywordDebounce.Stop();
            _suppressKeywordEvents = true;
            _keywordCard.ListField.Inner.Text = text;
            _keywordCard.ListField.Inner.SelectionStart = 0;
            _keywordCard.ListField.Inner.SelectionLength = 0;
            _suppressKeywordEvents = false;
            KeywordNormalization n;
            if (_keywordCard.AutoCleanSwitch.Checked) n = PrepareKeywords();
            else n = RefreshKeywordMeta(false);
            SetFooterStatus("已导入清单：" + n.Keywords.Length.ToString("N0") + " 条" + (_keywordCard.AutoCleanSwitch.Checked ? "（已自动整理）" : "（自动清理已关闭，按原样保留）") + "（来自 " + path + "）", Theme.Muted);
        }

        private static string ReadTextSmart(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            try { return new UTF8Encoding(false, true).GetString(bytes); }
            catch
            {
                try { return Encoding.GetEncoding(936).GetString(bytes); }
                catch { return Encoding.Default.GetString(bytes); }
            }
        }

        private void UpdateHeroStats()
        {
            _hero.UpdateStats(_libraryFiles.Count, _lastKeywordCount, (int)Math.Round(_displayMatched), (int)Math.Round(_displaySuccess));
        }

        private void SetFooterStatus(string text, Color color)
        {
            _footerStatus.Text = text;
            _footerStatus.ForeColor = color;
        }

        private void ApplyUiState()
        {
            // While a library is scanning in the background, keep editing available and let the
            // user reselect another library at any time. Only an active find/copy task pauses editing.
            bool interactive = !_busy;
            _settings.SetEditingEnabled(interactive);
            if (_busy)
            {
                _settings.SetBusy(true);
            }
            else
            {
                _settings.SetBusy(false);
                _settings.StartButton.Enabled = interactive && !_loading;
            }
            _openFolderButton.Enabled = interactive;
            _clearButton.Enabled = interactive && !_loading;
            _keywordCard.ImportButton.Enabled = interactive;
            _keywordCard.CleanButton.Enabled = interactive;
            _keywordCard.AutoCleanSwitch.Enabled = interactive;
            _keywordCard.ListField.Inner.ReadOnly = !interactive;
            _exportButton.Enabled = interactive && !_loading && _lastSummary != null && _results.TotalCount > 0;
            _helpButton.Enabled = true;
        }

        private void StartSearch()
        {
            if (_busy || _loading) return;
            if (!_libraryLoaded)
            {
                SetFooterStatus("请先在界面中选择文件库文件夹。", Theme.Danger);
                _openFolderButton.Focus();
                ChooseLibrary(_lastPickerRecursive);
                return;
            }
            if (_libraryFiles.Count == 0)
            {
                SetFooterStatus("文件库为空，请重新选择包含文件的文件夹。", Theme.Danger);
                _openFolderButton.Focus();
                return;
            }
            KeywordNormalization normalized = PrepareKeywords();
            if (normalized.Keywords.Length == 0)
            {
                SetFooterStatus("请先在左侧输入文件名清单，每行一个文件名或关键词。", Theme.Danger);
                _keywordCard.ListField.Inner.Focus();
                return;
            }

            FileAction action = _settings.ActionMode;
            string saveFull = "";
            if (action != FileAction.Delete)
            {
                string typed = NormalizeTypedPath(_settings.SavePath);
                if (typed.Length == 0)
                {
                    SetFooterStatus("请先选择「查找后存放」的保存位置。", Theme.Danger);
                    _settings.PathField.Inner.Focus();
                    return;
                }
                if (!IsFullyQualifiedPath(typed))
                {
                    SetFooterStatus("保存位置需要填写完整路径，例如 D:\\整理结果。", Theme.Danger);
                    _settings.PathField.Inner.Focus();
                    return;
                }
                try { saveFull = PathUtil.NormalizeDirectory(typed); }
                catch (Exception ex)
                {
                    SetFooterStatus("保存位置路径无效：" + ex.Message, Theme.Danger);
                    _settings.PathField.Inner.Focus();
                    return;
                }
                if (!Directory.Exists(saveFull))
                {
                    DialogResult create = MessageBox.Show(this, "保存位置尚不存在：\n" + saveFull + "\n\n是否立即创建这个文件夹？", "创建保存位置", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (create != DialogResult.Yes) return;
                    try { Directory.CreateDirectory(saveFull); }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "无法创建保存位置：" + ex.Message, "创建保存位置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
                if (PathUtil.PathEquals(saveFull, _libraryRoot))
                {
                    SetFooterStatus("保存位置不能与文件库相同，请选择另一个文件夹。", Theme.Danger);
                    _settings.PathField.Inner.Focus();
                    return;
                }
                if (PathUtil.IsStrictlyUnder(saveFull, _libraryRoot))
                {
                    DialogResult inside = MessageBox.Show(this, "保存位置位于文件库内部：\n" + saveFull + "\n\n下次重新加载文件库时，这些保存结果也可能被当作源文件。\n是否仍然继续？", "保存位置在文件库内", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                    if (inside != DialogResult.Yes) return;
                }
                _settings.SavePath = saveFull;
            }

            if (action == FileAction.Move)
            {
                string msg = "即将剪切 " + normalized.Keywords.Length + " 个清单项匹配到的文件。\n\n剪切会把源文件从原位置移除，无法自动还原。\n请确认文件库中的这些文件已备份。\n\n是否继续？";
                if (MessageBox.Show(this, msg, "确认剪切", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            }
            else if (action == FileAction.Delete)
            {
                string msg = "即将永久删除 " + normalized.Keywords.Length + " 个清单项匹配到的文件。\n\n删除的文件不会进入回收站，且无法恢复。\n\n是否继续？";
                if (MessageBox.Show(this, msg, "确认永久删除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            }

            TaskOptions options = new TaskOptions();
            options.LibraryRoot = _libraryRoot;
            options.Recursive = _libraryRecursive;
            options.SaveDirectory = action == FileAction.Delete ? "" : saveFull;
            options.ClassifyByKeyword = action != FileAction.Delete && _settings.ClassifyByKeyword;
            options.Action = action;
            options.Match = settings_MatchModeForTask();
            options.Conflict = settings_ConflictForTask();
            options.Keywords = normalized.Keywords;

            _busy = true;
            _stopping = false;
            _lastSummary = null;
            _lastUiRowNumber = 0;
            _uiAddedRows = new HashSet<int>();
            _liveSuccess = _liveNotFound = _liveSkipped = _liveFailed = _liveRows = 0;
            _liveKeywordsDone = 0;
            _liveTotalKeywords = normalized.Keywords.Length;
            _displayMatched = 0;
            _displaySuccess = 0;
            _runStart = DateTime.Now;

            _results.ResetResults();
            _results.ResetFilter();
            _results.SetProgress(0);
            UpdateHeroStats();
            ApplyUiState();
            SetFooterStatus("正在查找并处理 " + _liveTotalKeywords.ToString("N0") + " 条清单项...", Theme.Primary);
            _footerTimeLabel.Text = "0 / " + _liveTotalKeywords.ToString("N0") + " 条 · 耗时 0.0 秒";
            _clockTimer.Start();

            BackgroundWorker worker = new BackgroundWorker();
            worker.WorkerReportsProgress = true;
            worker.WorkerSupportsCancellation = true;
            worker.DoWork += delegate(object sender, DoWorkEventArgs e)
            {
                SearchTask task = (SearchTask)e.Argument;
                BackgroundWorker bw = (BackgroundWorker)sender;
                e.Result = task.Run(
                    delegate { return bw.CancellationPending; },
                    delegate(ResultRow row) { bw.ReportProgress(0, row); },
                    delegate(int done, int total) { bw.ReportProgress(1, new int[] { done, total }); });
            };
            worker.ProgressChanged += SearchWorker_ProgressChanged;
            worker.RunWorkerCompleted += SearchWorker_RunWorkerCompleted;
            _searchWorker = worker;
            SearchTask searchTask = new SearchTask(options, new List<FileEntry>(_libraryFiles));
            worker.RunWorkerAsync(searchTask);
        }

        private bool IsFullyQualifiedPath(string path)
        {
            try { return Path.IsPathRooted(path); }
            catch { return false; }
        }

        private MatchMode settings_MatchModeForTask()
        {
            return _settings.MatchMode;
        }

        private ConflictPolicy settings_ConflictForTask()
        {
            return _settings.ConflictPolicy;
        }

        private void SearchWorker_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            if (e.ProgressPercentage == 0)
            {
                ResultRow row = e.UserState as ResultRow;
                if (row == null) return;
                if (_uiAddedRows.Add(row.Number))
                {
                    if (row.Number > _lastUiRowNumber) _lastUiRowNumber = row.Number;
                    _results.AddResult(row);
                    _liveRows++;
                    if (row.Kind == ResultKind.NotFound) _liveNotFound++;
                    else if (row.Kind == ResultKind.Skipped) _liveSkipped++;
                    else if (row.Kind == ResultKind.Failed) _liveFailed++;
                    else _liveSuccess++;
                }
            }
            else if (e.ProgressPercentage == 1)
            {
                int[] pair = e.UserState as int[];
                if (pair == null || pair.Length < 2) return;
                _liveKeywordsDone = pair[0];
                _liveTotalKeywords = pair[1];
                double pct = _liveTotalKeywords <= 0 ? 0 : 100.0 * _liveKeywordsDone / _liveTotalKeywords;
                _results.SetProgress(pct);
                _displayMatched = _liveRows - _liveNotFound;
                _displaySuccess = _liveSuccess;
                UpdateHeroStats();
                SetFooterStatus("正在查找并处理... 成功 " + _liveSuccess + " · 未找到 " + _liveNotFound + " · 跳过 " + _liveSkipped + " · 失败 " + _liveFailed, Theme.Primary);
                _footerTimeLabel.Text = _liveKeywordsDone.ToString("N0") + " / " + _liveTotalKeywords.ToString("N0") + " 条 · 耗时 " + FormatElapsed(DateTime.Now - _runStart);
            }
        }

        private void SearchWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            _clockTimer.Stop();
            _stopping = false;
            _busy = false;
            if (_searchWorker == sender) _searchWorker = null;
            BackgroundWorker worker = sender as BackgroundWorker;
            if (worker != null) worker.Dispose();
            if (e.Error != null)
            {
                ApplyUiState();
                _footerTimeLabel.Text = "耗时 " + FormatElapsed(DateTime.Now - _runStart);
                SetFooterStatus("处理失败：" + e.Error.Message, Theme.Danger);
                MessageBox.Show(this, "查找过程中发生错误：\n" + e.Error.Message, "处理失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            TaskSummary summary = e.Result as TaskSummary;
            if (summary == null)
            {
                ApplyUiState();
                SetFooterStatus("查找已取消。", Theme.Warning);
                return;
            }
            for (int i = 0; i < summary.Rows.Count; i++)
            {
                ResultRow row = summary.Rows[i];
                if (_uiAddedRows.Add(row.Number))
                {
                    _lastUiRowNumber = Math.Max(_lastUiRowNumber, row.Number);
                    _results.AddResult(row);
                }
            }
            _lastSummary = summary;
            _displayMatched = summary.Rows.Count - summary.NotFoundCount;
            _displaySuccess = summary.SuccessCount;
            UpdateHeroStats();
            _results.SetProgress(summary.Cancelled ? (summary.TotalKeywords <= 0 ? 0 : 100.0 * summary.ProcessedKeywords / summary.TotalKeywords) : 100);
            _settings.SetBusy(false);
            ApplyUiState();
            _results.ScrollToTop();
            _footerTimeLabel.Text = "耗时 " + FormatElapsed(TimeSpan.FromSeconds(summary.DurationSeconds));
            string state = summary.Cancelled ? "已停止" : "完成";
            string resultText = state + "：成功 " + summary.SuccessCount + " · 未找到 " + summary.NotFoundCount + " · 跳过 " + summary.SkippedCount + " · 失败 " + summary.FailedCount;
            Color color = summary.FailedCount > 0 ? Theme.Danger : (summary.Cancelled ? Theme.Warning : Theme.Success);
            SetFooterStatus(resultText, color);
        }

        private void StopSearch()
        {
            if (!_busy || _stopping) return;
            _stopping = true;
            _settings.SetStopping();
            SetFooterStatus("正在停止：当前文件处理完成后结束...", Theme.Warning);
            if (_searchWorker != null && _searchWorker.WorkerSupportsCancellation) _searchWorker.CancelAsync();
        }

        private void UpdateClock()
        {
            if (!_busy) { _clockTimer.Stop(); return; }
            TimeSpan elapsed = DateTime.Now - _runStart;
            _footerTimeLabel.Text = _liveKeywordsDone.ToString("N0") + " / " + _liveTotalKeywords.ToString("N0") + " 条 · 耗时 " + FormatElapsed(elapsed);
        }

        private static string FormatElapsed(TimeSpan elapsed)
        {
            if (elapsed.TotalSeconds < 60) return elapsed.TotalSeconds.ToString("0.0") + " 秒";
            return ((int)elapsed.TotalMinutes) + " 分 " + elapsed.Seconds.ToString("00") + " 秒";
        }

        private void ExportLog()
        {
            if (_busy || _loading) return;
            if (_lastSummary == null || _lastSummary.Rows.Count == 0)
            {
                MessageBox.Show(this, "暂无可导出的记录。请先完成一次查找。", "导出日志", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "导出运行日志";
                dialog.Filter = "文本运行日志 (*.txt)|*.txt|结果表格 CSV (*.csv)|*.csv";
                dialog.FilterIndex = 1;
                dialog.AddExtension = true;
                dialog.OverwritePrompt = true;
                dialog.FileName = "清单快找_运行日志_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (dialog.FilterIndex == 2 || string.Equals(Path.GetExtension(dialog.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
                    {
                        LogExporter.WriteCsv(dialog.FileName, _lastSummary);
                    }
                    else
                    {
                        LogExporter.WriteLog(dialog.FileName, _lastSummary);
                    }
                    SetFooterStatus("日志已导出：" + dialog.FileName, Theme.Success);
                    MessageBox.Show(this, "日志已导出到：\n" + dialog.FileName, "导出日志", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "导出日志失败：" + ex.Message, "导出日志", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void ClearAll()
        {
            if (_busy || _loading) return;
            DialogResult answer = MessageBox.Show(this, "将清空文件库、文件名清单、保存位置和全部处理结果，并忘记已记住的上次文件库、存放位置和重名处理方式。\n\n此操作不会删除磁盘上的任何文件。\n\n是否继续？", "清空数据", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;

            ClearAllCore();
        }

        private void ClearAllCore()
        {
            _keywordDebounce.Stop();
            _clockTimer.Stop();
            _libraryLoaded = false;
            _libraryFiles.Clear();
            _libraryWarnings.Clear();
            _libraryRoot = "";
            _libraryRecursive = false;
            _libraryRemembered = false;
            _lastPickerRecursive = true;
            _memory.Clear();
            _saveMemory.Clear();
            _lastSummary = null;
            _displayMatched = 0;
            _displaySuccess = 0;
            _results.ResetResults();
            _results.ResetFilter();

            _suppressKeywordEvents = true;
            _keywordCard.ListField.Inner.Text = "";
            _suppressKeywordEvents = false;
            _settings.ActionGroup.SelectedIndex = 0;
            _settings.MatchGroup.SelectedIndex = 0;
            _settings.ConflictCombo.SelectedIndex = 0;
            _settings.ClassifySwitch.Checked = false;
            _keywordCard.AutoCleanSwitch.Checked = true;
            _settings.SavePath = "";
            _conflictMemory.Clear();

            UpdateLibraryLabels();
            RefreshKeywordMeta(true);
            UpdateHeroStats();
            ApplyUiState();
            _footerTimeLabel.Text = "尚未开始";
            SetFooterStatus("已清空数据并忘记文件库、存放位置和重名设置 · 未删除磁盘上的任何文件", Theme.Muted);
            _keywordCard.ListField.Inner.Focus();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int newWidth = Math.Min(Width, area.Width);
            int newHeight = Math.Min(Height, area.Height);
            if (newWidth != Width || newHeight != Height) Size = new Size(newWidth, newHeight);
            if (Left < area.Left) Left = area.Left;
            if (Top < area.Top) Top = area.Top;
            if (Right > area.Right) Left = Math.Max(area.Left, area.Right - Width);
            if (Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
        }

        private void ShowHelp()
        {
            string text = "使用步骤\n"
                + "1. 启动时若上次的文件库还在，会自动加载；否则直接显示内置文件夹选择界面。也可随时点「选择文件库」更换文件夹和加载范围（仅顶层或包含所有子文件夹）。\n"
                + "2. 在左侧粘贴文件名清单，每行一个文件名或关键词；也可以使用「导入清单」。左侧的「自动清理」开关默认开启（查找前自动去空行、重复项和首尾空格）；关闭后按清单原样查找，仍可点「整理清单」手动整理。\n"
                + "3. 选择「查找后存放」文件夹，再选择操作方式和匹配方式。\n"
                + "4. 点击「开始查找」。任务可随时停止，已处理的文件不会回滚。\n"
                + "5. 在结果表双击一行可打开文件所在位置；右键可复制路径或打开保存位置。\n\n"
                + "匹配方式说明\n"
                + "· 文件名相同：不比较扩展名，例如清单项「报告」可匹配「报告.pdf」「报告.docx」。\n"
                + "· 包含文件名：只要文件名（不含扩展名）包含清单项即可匹配，适合模糊筛选。\n"
                + "· 文件名且格式相同：文件名连同扩展名一起比较，例如「报告.pdf」只匹配 .pdf。\n\n"
                + "要点\n"
                + "· 关键字分类存储：在每个清单项对应的子文件夹中存放它的匹配文件。\n"
                + "· 复制不会影响原文件；剪切会把源文件移走；删除不进入回收站，无法恢复。\n"
                + "· 「剪切」或「删除」时，同一文件若命中多个关键词，只由清单中靠前的关键词处理。\n"
                + "· 开启「自动清理」时，清单会在查找前自动去掉空行、重复项和首尾空格；关闭后按清单原样查找。匹配不区分英文大小写。\n"
                + "· 目标重名时，默认自动重命名（如「报告 (1).pdf」），也可选择覆盖或跳过。\n\n"
                + "· 成功加载的文件库、选择的存放位置和重名处理方式会被记住；「清空数据」会同时忘记它们。\n\n"
                + "· 「清空数据」是顶部文件库栏右侧的红色按钮；点击并确认后会清空界面数据并忘记记忆，但不会删除磁盘上的文件。\n\n"
                + "以上操作都可以直接点击界面完成。快捷键为可选：Ctrl+O 随时重新选择文件库（加载中也可以），F5 开始查找，Esc 停止，Ctrl+E 导出日志，Ctrl+F 搜索结果。";
            MessageBox.Show(this, text, "使用帮助", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_busy)
            {
                DialogResult answer = MessageBox.Show(this, "查找任务仍在进行。\n\n是否停止任务并退出？", "正在查找", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) { e.Cancel = true; return; }
                if (_searchWorker != null) _searchWorker.CancelAsync();
            }
            if (_loading && _libraryWorker != null) _libraryWorker.CancelAsync();
        }

        private void MainForm_DragEnter(object sender, DragEventArgs e)
        {
            if (_busy) { e.Effect = DragDropEffects.None; return; }
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0 && File.Exists(files[0]) && string.Equals(Path.GetExtension(files[0]), ".txt", StringComparison.OrdinalIgnoreCase))
                e.Effect = DragDropEffects.Copy;
            else e.Effect = DragDropEffects.None;
        }

        private void MainForm_DragDrop(object sender, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0 && File.Exists(files[0]) && string.Equals(Path.GetExtension(files[0]), ".txt", StringComparison.OrdinalIgnoreCase))
                ImportKeywordsFromFile(files[0], true);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            Keys mods = keyData & Keys.Modifiers;
            if (key == Keys.F5) { if (!_busy && !_loading) StartSearch(); return true; }
            if (key == Keys.Escape && _busy) { StopSearch(); return true; }
            if (mods == Keys.Control && key == Keys.O) { if (!_busy) ChooseLibrary(_lastPickerRecursive); return true; }
            if (mods == (Keys.Control | Keys.Shift) && key == Keys.O) { if (!_busy) ChooseLibrary(true); return true; }
            if (mods == Keys.Control && key == Keys.E) { if (_exportButton.Enabled) ExportLog(); return true; }
            if (mods == Keys.Control && key == Keys.F) { _results.FocusSearch(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private sealed class LoadLibraryArgs
        {
            public string Root;
            public bool Recursive;
        }
    }
}
