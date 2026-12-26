using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ListQuickFind.UI
{
    internal sealed class PillBadge : Control
    {
        private Color _fill = Theme.PrimaryLight;
        private Color _fore = Theme.Primary;
        private Color _border = Color.FromArgb(205, 221, 252);

        public PillBadge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Font = Theme.Font(8.4f, FontStyle.Bold);
            Height = 22;
            Width = 60;
        }

        public Color FillColor { get { return _fill; } set { _fill = value; Invalidate(); } }
        public Color ForeColorCustom { get { return _fore; } set { _fore = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Theme.FillRounded(g, _fill, r, Height / 2f);
            Theme.DrawRounded(g, _border, 1f, r, Height / 2f);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, _fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class KeywordCard : RoundedPanel
    {
        private readonly Label _title;
        private readonly Label _hint;
        private readonly Label _autoHint;
        private readonly Label _footer;
        private readonly PillBadge _badge;
        public readonly FieldBox ListField;
        public readonly ModernButton ImportButton;
        public readonly ModernButton CleanButton;
        public readonly SwitchCheck AutoCleanSwitch;

        public event EventHandler AutoCleanChanged;

        public KeywordCard()
        {
            FillColor = Theme.Card;
            BorderColor = Theme.Border;
            CornerRadius = 16;

            _title = new Label();
            _title.Text = "查找文件名清单";
            _title.Font = Theme.Font(12.5f, FontStyle.Bold);
            _title.ForeColor = Theme.Ink;
            _title.BackColor = Theme.Card;
            _title.AutoSize = false;
            _title.AutoEllipsis = true;
            _title.TextAlign = ContentAlignment.MiddleLeft;
            _title.UseMnemonic = false;

            _badge = new PillBadge();
            _badge.Text = "0 条";

            _hint = new Label();
            _hint.Text = "每行一个文件名";
            _hint.Font = Theme.Font(8.6f, FontStyle.Regular);
            _hint.ForeColor = Theme.Muted;
            _hint.BackColor = Theme.Card;
            _hint.AutoSize = false;
            _hint.AutoEllipsis = true;
            _hint.TextAlign = ContentAlignment.MiddleLeft;
            _hint.UseMnemonic = false;

            ImportButton = new ModernButton();
            ImportButton.Text = "导入清单";
            ImportButton.Kind = ButtonKind.Secondary;
            ImportButton.Font = Theme.Font(8.8f, FontStyle.Regular);
            ImportButton.AccessibleName = "导入文件名清单";

            CleanButton = new ModernButton();
            CleanButton.Text = "整理清单";
            CleanButton.Kind = ButtonKind.Ghost;
            CleanButton.Font = Theme.Font(8.8f, FontStyle.Regular);
            CleanButton.AccessibleName = "整理文件名清单";

            _autoHint = new Label();
            _autoHint.Text = "查找前自动整理";
            _autoHint.Font = Theme.Font(8.3f, FontStyle.Regular);
            _autoHint.ForeColor = Theme.Muted;
            _autoHint.BackColor = Theme.Card;
            _autoHint.AutoSize = false;
            _autoHint.AutoEllipsis = true;
            _autoHint.TextAlign = ContentAlignment.MiddleLeft;
            _autoHint.UseMnemonic = false;

            AutoCleanSwitch = new SwitchCheck();
            AutoCleanSwitch.Text = "自动清理";
            AutoCleanSwitch.Font = Theme.Font(8.7f, FontStyle.Regular);
            AutoCleanSwitch.Width = 96;
            AutoCleanSwitch.Height = 26;
            AutoCleanSwitch.Checked = true;
            AutoCleanSwitch.BackColor = Theme.Card;
            AutoCleanSwitch.AccessibleName = "自动清理文件名清单";
            AutoCleanSwitch.CheckedChanged += delegate { if (AutoCleanChanged != null) AutoCleanChanged(this, EventArgs.Empty); };

            ListField = new FieldBox(true);
            ListField.FieldColor = Color.FromArgb(251, 252, 254);
            ListField.CornerRadius = 10;
            ListField.SetPlaceholder("在此粘贴文件名清单，每行一个文件名或关键词…");
            ListField.Inner.WordWrap = false;
            ListField.Inner.ScrollBars = ScrollBars.Vertical;
            ListField.Inner.AcceptsReturn = true;

            _footer = new Label();
            _footer.Text = "文件清单名 0 行  [重复项、尾部空格已清除]";
            _footer.Font = Theme.Font(8.4f, FontStyle.Regular);
            _footer.ForeColor = Theme.Muted;
            _footer.BackColor = Theme.Card;
            _footer.AutoSize = false;
            _footer.AutoEllipsis = true;
            _footer.TextAlign = ContentAlignment.MiddleLeft;
            _footer.UseMnemonic = false;

            Controls.AddRange(new Control[] { _title, _badge, _hint, ImportButton, CleanButton, AutoCleanSwitch, _autoHint, ListField, _footer });
        }

        public void SetBadge(int count)
        {
            _badge.Text = count.ToString("N0") + " 条";
            _badge.Width = Math.Max(52, TextRenderer.MeasureText(_badge.Text, _badge.Font, new Size(500, 24), TextFormatFlags.NoPadding).Width + 20);
            PerformLayout();
        }

        public void SetFooter(string text)
        {
            _footer.Text = text;
        }

        public void SetFooterColor(Color color)
        {
            _footer.ForeColor = color;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_title == null) return;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < 100 || h < 100) return;
            _badge.SetBounds(w - 22 - _badge.Width, 19, _badge.Width, 22);
            _title.SetBounds(22, 15, Math.Max(80, w - 22 - _badge.Width - 28), 30);

            int smallW = 72;
            CleanButton.SetBounds(w - 22 - smallW, 50, smallW, 28);
            ImportButton.SetBounds(w - 22 - smallW - 6 - smallW, 50, smallW, 28);
            _hint.SetBounds(22, 52, Math.Max(40, ImportButton.Left - 10 - 22), 24);

            AutoCleanSwitch.SetBounds(22, 81, 96, 26);
            _autoHint.SetBounds(122, 83, Math.Max(30, w - 22 - 122), 24);

            int top = 116;
            int bottomReserve = 43;
            ListField.SetBounds(18, top, Math.Max(80, w - 36), Math.Max(80, h - top - bottomReserve));
            _footer.SetBounds(22, h - 35, Math.Max(80, w - 44), 22);
        }
    }
}
