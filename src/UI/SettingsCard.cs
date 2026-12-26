using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ListQuickFind.Core;

namespace ListQuickFind.UI
{
    internal sealed class SettingsCard : RoundedPanel
    {
        private readonly Label _title;
        private readonly Label _pathLabel;
        private readonly Label _actionLabel;
        private readonly Label _matchLabel;
        private readonly Label _conflictLabel;
        private readonly Label _hintLabel;

        public readonly FieldBox PathField;
        public readonly ModernButton ChooseButton;
        public readonly ModernButton OpenButton;
        public readonly ModernButton StartButton;
        public readonly SwitchCheck ClassifySwitch;
        public readonly OptionGroup ActionGroup;
        public readonly OptionGroup MatchGroup;
        public readonly ComboBox ConflictCombo;

        private bool _editingEnabled = true;
        private bool _busy;

        public event EventHandler ActionChanged;
        public event EventHandler MatchChanged;
        public event EventHandler ConflictChanged;
        public event EventHandler ClassifyChanged;
        public event EventHandler SavePathChanged;

        private const int Pad = 22;
        private const int LabelWidth = 76;

        public SettingsCard()
        {
            FillColor = Theme.Card;
            BorderColor = Theme.Border;
            CornerRadius = 16;
            Height = 296;

            _title = NewLabel("查找参数设定", Theme.Font(12.5f, FontStyle.Bold), Theme.Ink);
            _pathLabel = NewLabel("查找后存放", Theme.Font(9.2f), Theme.Text);
            _actionLabel = NewLabel("操作方式", Theme.Font(9.2f), Theme.Text);
            _matchLabel = NewLabel("匹配方式", Theme.Font(9.2f), Theme.Text);
            _conflictLabel = NewLabel("重名文件", Theme.Font(8.8f), Theme.Muted);
            _hintLabel = NewLabel("", Theme.Font(8.6f), Theme.Muted);
            _hintLabel.AutoEllipsis = true;

            PathField = new FieldBox(false);
            PathField.SetPlaceholder("选择查找后的存放文件夹（也可直接粘贴路径）");
            PathField.Inner.TextChanged += delegate { OnPathTextChanged(); };

            ChooseButton = MakeButton("选择...", ButtonKind.Secondary, "\uE8B7");
            ChooseButton.AccessibleName = "选择保存文件夹";
            OpenButton = MakeButton("打开", ButtonKind.Secondary, "");
            OpenButton.AccessibleName = "打开保存文件夹";

            ClassifySwitch = new SwitchCheck();
            ClassifySwitch.Text = "关键字分类存储";
            ClassifySwitch.CheckedChanged += delegate { if (ClassifyChanged != null) ClassifyChanged(this, EventArgs.Empty); UpdateHint(); };

            ActionGroup = new OptionGroup(
                new string[] { "复制", "剪切", "删除" },
                new string[] { "保留原文件", "移动原文件", "永久删除" });
            ActionGroup.SelectedIndexChanged += delegate
            {
                UpdateDependentControls();
                UpdateHint();
                if (ActionChanged != null) ActionChanged(this, EventArgs.Empty);
            };

            MatchGroup = new OptionGroup(
                new string[] { "文件名相同", "包含文件名", "文件名且格式相同" },
                new string[] { "忽略扩展名", "关键词模糊匹配", "带扩展名精确匹配" });
            MatchGroup.SelectedIndexChanged += delegate { if (MatchChanged != null) MatchChanged(this, EventArgs.Empty); };

            ConflictCombo = new ComboBox();
            ConflictCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            ConflictCombo.FlatStyle = FlatStyle.Flat;
            ConflictCombo.Font = Theme.Font(8.8f, FontStyle.Regular);
            ConflictCombo.BackColor = Color.White;
            ConflictCombo.ForeColor = Theme.Text;
            ConflictCombo.Items.AddRange(new object[] { "自动重命名", "覆盖", "跳过" });
            ConflictCombo.SelectedIndex = 0;
            ConflictCombo.SelectedIndexChanged += delegate { if (ConflictChanged != null) ConflictChanged(this, EventArgs.Empty); };

            StartButton = MakeButton("开始查找", ButtonKind.Primary, "\uE768");
            StartButton.Height = 40;
            StartButton.Width = 128;
            StartButton.Font = Theme.Font(10f, FontStyle.Bold);
            StartButton.AccessibleName = "开始查找";

            Controls.AddRange(new Control[] { _title, _pathLabel, _actionLabel, _matchLabel, _conflictLabel, _hintLabel, PathField, ChooseButton, OpenButton, ClassifySwitch, ActionGroup, MatchGroup, ConflictCombo, StartButton });
            UpdateDependentControls();
            UpdateHint();
        }

        private static Label NewLabel(string text, Font font, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = font;
            label.ForeColor = color;
            label.BackColor = Theme.Card;
            label.AutoSize = false;
            label.AutoEllipsis = true;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.UseMnemonic = false;
            return label;
        }

        private static ModernButton MakeButton(string text, ButtonKind kind, string glyph)
        {
            ModernButton b = new ModernButton();
            b.Text = text;
            b.Kind = kind;
            b.IconGlyph = glyph;
            return b;
        }

        public FileAction ActionMode
        {
            get
            {
                if (ActionGroup.SelectedIndex == 1) return FileAction.Move;
                if (ActionGroup.SelectedIndex == 2) return FileAction.Delete;
                return FileAction.Copy;
            }
        }

        public MatchMode MatchMode
        {
            get
            {
                if (MatchGroup.SelectedIndex == 1) return ListQuickFind.Core.MatchMode.ContainsName;
                if (MatchGroup.SelectedIndex == 2) return ListQuickFind.Core.MatchMode.ExactNameAndExtension;
                return ListQuickFind.Core.MatchMode.ExactName;
            }
        }

        public ConflictPolicy ConflictPolicy
        {
            get
            {
                if (ConflictCombo.SelectedIndex == 1) return ConflictPolicy.Overwrite;
                if (ConflictCombo.SelectedIndex == 2) return ConflictPolicy.Skip;
                return ConflictPolicy.AutoRename;
            }
        }

        public bool ClassifyByKeyword
        {
            get { return ClassifySwitch.Checked; }
        }

        public string SavePath
        {
            get { return PathField.Inner.Text.Trim(); }
            set { PathField.Inner.Text = value ?? ""; }
        }

        public void SetBusy(bool busy)
        {
            _busy = busy;
            if (busy)
            {
                StartButton.Kind = ButtonKind.Danger;
                StartButton.Text = "停止查找";
                StartButton.IconGlyph = "\uE71A";
                StartButton.Enabled = true;
            }
            else
            {
                StartButton.Kind = ButtonKind.Primary;
                StartButton.Text = "开始查找";
                StartButton.IconGlyph = "\uE768";
                StartButton.Enabled = true;
            }
            UpdateDependentControls();
        }

        public void SetStopping()
        {
            StartButton.Enabled = false;
            StartButton.Text = "正在停止...";
        }

        public void SetEditingEnabled(bool enabled)
        {
            _editingEnabled = enabled;
            UpdateDependentControls();
        }

        private void OnPathTextChanged()
        {
            UpdateDependentControls();
            if (SavePathChanged != null) SavePathChanged(this, EventArgs.Empty);
        }

        private void UpdateDependentControls()
        {
            bool editable = _editingEnabled && !_busy;
            ChooseButton.Enabled = editable;
            ActionGroup.Enabled = editable;
            MatchGroup.Enabled = editable;
            bool hasPath = false;
            try { hasPath = PathField.Inner.Text.Trim().Length > 0 && Directory.Exists(PathField.Inner.Text.Trim()); } catch { hasPath = false; }
            OpenButton.Enabled = editable && hasPath;
            PathField.Inner.ReadOnly = !editable;
            bool destructive = ActionMode == FileAction.Delete;
            ClassifySwitch.Enabled = editable && !destructive;
            ConflictCombo.Enabled = editable && !destructive;
            _conflictLabel.ForeColor = editable && !destructive ? Theme.Muted : Theme.Subtle;
            _hintLabel.ForeColor = destructive && editable ? Theme.Danger : Theme.Muted;
        }

        private void UpdateHint()
        {
            string text;
            switch (ActionMode)
            {
                case FileAction.Delete:
                    text = "将永久删除所有匹配文件（不进入回收站），请先确认已备份。";
                    break;
                case FileAction.Move:
                    text = ClassifySwitch.Checked
                        ? "按清单关键词建立子文件夹，把匹配文件剪切到对应文件夹。"
                        : "把匹配文件剪切到保存位置，原文件会从原位置移除。";
                    break;
                default:
                    text = ClassifySwitch.Checked
                        ? "按清单关键词在保存位置下建立子文件夹，并分别复制匹配文件。"
                        : "把匹配文件复制到保存位置，原文件保留不变；重名按右侧规则处理。";
                    break;
            }
            _hintLabel.Text = text;
            _hintLabel.ForeColor = ActionMode == FileAction.Delete ? Theme.Danger : Theme.Muted;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_title == null) return;
            int w = ClientSize.Width;
            if (w < 100) return;

            _title.SetBounds(Pad, 15, 280, 30);
            StartButton.SetBounds(w - Pad - 128, 13, 128, 40);

            int pathY = 62;
            _pathLabel.SetBounds(Pad, pathY + 7, LabelWidth, 22);
            int classW = 164, chooseW = 86, openW = 68, gap = 8;
            int chooseX = w - Pad - chooseW;
            int openX = chooseX - gap - openW;
            int classX = openX - gap - classW;
            int pathX = Pad + LabelWidth;
            int pathW = Math.Max(120, classX - gap - pathX);
            PathField.SetBounds(pathX, pathY, pathW, 36);
            ChooseButton.SetBounds(chooseX, pathY, chooseW, 36);
            OpenButton.SetBounds(openX, pathY, openW, 36);
            ClassifySwitch.SetBounds(classX + 2, pathY + 4, classW - 2, 28);

            int actionY = 111;
            _actionLabel.SetBounds(Pad, actionY + 18, LabelWidth, 22);
            ActionGroup.SetBounds(Pad + LabelWidth, actionY, Math.Max(280, w - 2 * Pad - LabelWidth), 58);

            int matchY = 180;
            _matchLabel.SetBounds(Pad, matchY + 18, LabelWidth, 22);
            MatchGroup.SetBounds(Pad + LabelWidth, matchY, Math.Max(280, w - 2 * Pad - LabelWidth), 58);

            int hintY = 251;
            int conflictW = 108, conflictLabelW = 62;
            ConflictCombo.SetBounds(w - Pad - conflictW, hintY - 3, conflictW, 30);
            _conflictLabel.SetBounds(w - Pad - conflictW - 7 - conflictLabelW, hintY + 1, conflictLabelW, 22);
            int hintW = Math.Max(100, _conflictLabel.Left - 10 - Pad);
            _hintLabel.SetBounds(Pad, hintY, hintW, 28);
        }

        public void FocusStart()
        {
            StartButton.Focus();
        }
    }
}
