using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ListQuickFind.UI
{
    internal class RoundedPanel : Panel
    {
        private Color _fillColor = Theme.Card;
        private Color _borderColor = Theme.Border;
        private int _cornerRadius = 16;
        private int _borderThickness = 1;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Background;
        }

        public Color FillColor { get { return _fillColor; } set { _fillColor = value; Invalidate(); } }
        public Color BorderColor { get { return _borderColor; } set { _borderColor = value; Invalidate(); } }
        public int CornerRadius { get { return _cornerRadius; } set { _cornerRadius = value; Invalidate(); } }
        public int BorderThickness { get { return _borderThickness; } set { _borderThickness = value; Invalidate(); } }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            RectangleF outer = new RectangleF(0, 0, Width, Height);
            Theme.FillRounded(g, _fillColor, outer, _cornerRadius);
            if (_borderThickness > 0)
            {
                RectangleF inner = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                Theme.DrawRounded(g, _borderColor, _borderThickness, inner, _cornerRadius - 0.5f);
            }
        }
    }

    internal enum ButtonKind
    {
        Primary,
        Secondary,
        Soft,
        Ghost,
        Danger,
        DangerGhost,
        DangerOutline,
        Link
    }

    internal sealed class ModernButton : Button
    {
        private ButtonKind _kind = ButtonKind.Secondary;
        private string _iconGlyph = "";
        private bool _leftAlign;
        private int _cornerRadius = 8;
        private bool _hover;
        private bool _pressed;

        public ModernButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            UseMnemonic = false;
            BackColor = Theme.Card;
            ForeColor = Theme.Ink;
            Font = Theme.Font(9.2f, FontStyle.Regular);
            Cursor = Cursors.Hand;
            TabStop = true;
            Height = 34;
        }

        public ButtonKind Kind { get { return _kind; } set { _kind = value; Invalidate(); } }
        public string IconGlyph { get { return _iconGlyph; } set { _iconGlyph = value ?? ""; Invalidate(); } }
        public bool LeftAlign { get { return _leftAlign; } set { _leftAlign = value; Invalidate(); } }
        public int CornerRadius { get { return _cornerRadius; } set { _cornerRadius = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            Color fill;
            Color border;
            Color fore;
            ResolveColors(out fill, out border, out fore);

            RectangleF rect = new RectangleF(0, 0, Width, Height);
            if (fill.A > 0) Theme.FillRounded(g, fill, rect, _cornerRadius);
            if (border.A > 0) Theme.DrawRounded(g, border, 1f, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), _cornerRadius - 0.5f);

            int textWidth;
            int iconWidth = 0;
            using (Font iconFont = Theme.IconFont(10.5f))
            {
                if (_iconGlyph.Length > 0)
                {
                    Size isz = TextRenderer.MeasureText(_iconGlyph, iconFont, new Size(500, Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    iconWidth = isz.Width + 7;
                }
                textWidth = TextRenderer.MeasureText(Text, Font, new Size(1000, Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                int total = iconWidth + textWidth;
                int x = _leftAlign ? 13 : Math.Max(6, (Width - total) / 2);
                if (_iconGlyph.Length > 0)
                {
                    Rectangle iconRect = new Rectangle(x, 0, iconWidth, Height);
                    TextRenderer.DrawText(g, _iconGlyph, iconFont, iconRect, fore, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    x += iconWidth;
                }
                Rectangle textRect = new Rectangle(x, 0, Math.Max(10, Width - x - 4), Height);
                TextRenderer.DrawText(g, Text, Font, textRect, fore, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                using (Pen pen = new Pen(Theme.Alpha(fore, 140), 1f))
                {
                    pen.DashStyle = DashStyle.Dot;
                    g.DrawRectangle(pen, 3, 3, Width - 7, Height - 7);
                }
            }
        }

        private void ResolveColors(out Color fill, out Color border, out Color fore)
        {
            fill = Color.Empty; border = Color.Empty; fore = Theme.Ink;
            if (!Enabled)
            {
                if (_kind == ButtonKind.Primary) { fill = Color.FromArgb(183, 203, 248); fore = Color.White; }
                else if (_kind == ButtonKind.Danger) { fill = Color.FromArgb(238, 198, 193); fore = Color.White; }
                else if (_kind == ButtonKind.Soft) { fill = Color.FromArgb(245, 248, 253); border = Color.FromArgb(232, 237, 245); fore = Theme.Subtle; }
                else if (_kind == ButtonKind.Secondary) { fill = Color.FromArgb(250, 251, 253); border = Theme.Border; fore = Theme.Subtle; }
                else if (_kind == ButtonKind.DangerOutline) { fill = Color.FromArgb(250, 251, 253); border = Theme.Border; fore = Theme.Subtle; }
                else { fore = Theme.Subtle; }
                return;
            }

            switch (_kind)
            {
                case ButtonKind.Primary:
                    fill = _pressed ? Theme.PrimaryPressed : (_hover ? Theme.PrimaryHover : Theme.Primary);
                    fore = Color.White;
                    break;
                case ButtonKind.Danger:
                    fill = _pressed ? Color.FromArgb(145, 32, 24) : (_hover ? Color.FromArgb(220, 38, 38) : Color.FromArgb(217, 45, 32));
                    fore = Color.White;
                    break;
                case ButtonKind.Secondary:
                    fill = _pressed ? Theme.PrimaryLight : (_hover ? Color.FromArgb(247, 249, 252) : Color.White);
                    border = _hover ? Theme.Subtle : Theme.BorderStrong;
                    fore = Theme.Ink;
                    break;
                case ButtonKind.Soft:
                    fill = _pressed ? Color.FromArgb(213, 227, 255) : (_hover ? Theme.PrimarySoft : Theme.PrimaryLight);
                    border = _hover ? Theme.Primary : Color.FromArgb(199, 215, 254);
                    fore = Theme.Primary;
                    break;
                case ButtonKind.Ghost:
                    fill = _pressed ? Color.FromArgb(226, 232, 240) : (_hover ? Color.FromArgb(241, 245, 249) : Color.Empty);
                    fore = Theme.Text;
                    break;
                case ButtonKind.DangerGhost:
                    fill = _pressed ? Color.FromArgb(254, 228, 226) : (_hover ? Theme.DangerLight : Color.Empty);
                    fore = Theme.Danger;
                    break;
                case ButtonKind.DangerOutline:
                    fill = _pressed ? Color.FromArgb(254, 228, 226) : (_hover ? Theme.DangerLight : Color.White);
                    border = _hover ? Theme.Danger : Color.FromArgb(248, 170, 165);
                    fore = Theme.Danger;
                    break;
                default:
                    fill = Color.Empty;
                    fore = Theme.Primary;
                    break;
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs mevent) { _pressed = true; Invalidate(); base.OnMouseDown(mevent); }
        protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }
        protected override void OnEnabledChanged(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }

    internal sealed class FieldBox : Panel
    {
        private const int EM_SETCUEBANNER = 0x1501;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private readonly TextBox _inner;
        private readonly bool _multiline;
        private Color _fieldColor = Color.White;
        private Color _borderColor = Theme.BorderStrong;
        private Color _focusBorderColor = Theme.Primary;
        private int _cornerRadius = 8;
        private string _placeholder = "";
        private bool _focused;
        private bool _hover;

        public FieldBox(bool multiline)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Card;
            _multiline = multiline;

            _inner = new TextBox();
            _inner.BorderStyle = BorderStyle.None;
            _inner.BackColor = _fieldColor;
            _inner.ForeColor = Theme.Ink;
            _inner.Font = Theme.Font(multiline ? 10f : 9.8f, FontStyle.Regular);
            _inner.Multiline = multiline;
            if (multiline)
            {
                _inner.AcceptsReturn = true;
                _inner.AcceptsTab = false;
                _inner.ScrollBars = ScrollBars.Vertical;
                _inner.WordWrap = false;
            }
            else
            {
                _inner.AutoSize = false;
            }
            _inner.Enter += delegate { _focused = true; Invalidate(); };
            _inner.Leave += delegate { _focused = false; Invalidate(); };
            _inner.MouseEnter += delegate { _hover = true; Invalidate(); };
            _inner.MouseLeave += delegate { _hover = false; Invalidate(); };
            _inner.HandleCreated += delegate { ApplyPlaceholder(); };
            Controls.Add(_inner);
        }

        public TextBox Inner { get { return _inner; } }
        public bool IsMultiline { get { return _multiline; } }
        public Color FieldColor { get { return _fieldColor; } set { _fieldColor = value; _inner.BackColor = value; Invalidate(); } }
        public Color BorderColor { get { return _borderColor; } set { _borderColor = value; Invalidate(); } }
        public Color FocusBorderColor { get { return _focusBorderColor; } set { _focusBorderColor = value; Invalidate(); } }
        public int CornerRadius { get { return _cornerRadius; } set { _cornerRadius = value; Invalidate(); } }

        public void SetPlaceholder(string text)
        {
            _placeholder = text ?? "";
            ApplyPlaceholder();
        }

        private void ApplyPlaceholder()
        {
            if (_inner.IsHandleCreated) SendMessage(_inner.Handle, EM_SETCUEBANNER, (IntPtr)1, _placeholder);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            RectangleF rect = new RectangleF(0, 0, Width, Height);
            Theme.FillRounded(g, _fieldColor, rect, _cornerRadius);
            Color border = _focused ? _focusBorderColor : (_hover ? Theme.Subtle : _borderColor);
            float bw = _focused ? 1.5f : 1f;
            Theme.DrawRounded(g, border, bw, new RectangleF(bw / 2f, bw / 2f, Width - bw, Height - bw), _cornerRadius - bw / 2f);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_inner == null) return;
            if (_multiline)
            {
                int margin = 11;
                _inner.SetBounds(margin, 10, Math.Max(10, Width - margin * 2), Math.Max(10, Height - 20));
            }
            else
            {
                int preferred = _inner.PreferredHeight;
                if (preferred <= 0) preferred = Font.Height + 6;
                int h = Math.Min(preferred, Math.Max(10, Height - 4));
                _inner.SetBounds(11, Math.Max(1, (Height - h) / 2), Math.Max(10, Width - 22), h);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { _hover = false; Invalidate(); base.OnEnabledChanged(e); }
    }

    internal sealed class SwitchCheck : CheckBox
    {
        private bool _hover;

        public SwitchCheck()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            Height = 28;
            Width = 170;
            Font = Theme.Font(9.2f, FontStyle.Regular);
            BackColor = Theme.Card;
            ForeColor = Theme.Ink;
            Cursor = Cursors.Hand;
            UseMnemonic = false;
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            int trackW = 36, trackH = 20;
            int x = 1, y = (Height - trackH) / 2;
            Color track = Checked ? (Enabled ? Theme.Primary : Color.FromArgb(183, 203, 248)) : (_hover && Enabled ? Color.FromArgb(148, 163, 184) : Color.FromArgb(203, 213, 225));
            Theme.FillRounded(g, track, new RectangleF(x, y, trackW, trackH), trackH / 2f);
            int knobX = Checked ? x + trackW - 18 : x + 2;
            using (SolidBrush white = new SolidBrush(Color.White)) g.FillEllipse(white, knobX, y + 2, 16, 16);
            Color fore = Enabled ? (Checked ? Theme.Ink : Theme.Text) : Theme.Subtle;
            Rectangle textRect = new Rectangle(x + trackW + 9, 0, Math.Max(10, Width - trackW - 10), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, fore, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, textRect, fore, BackColor);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    }

    internal sealed class OptionGroup : Control
    {
        private string[] _titles = new string[0];
        private string[] _hints = new string[0];
        private int _selectedIndex;
        private int _hoverIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public OptionGroup(string[] titles, string[] hints)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetChoices(titles, hints);
            BackColor = Theme.Card;
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public void SetChoices(string[] titles, string[] hints)
        {
            _titles = titles ?? new string[0];
            _hints = hints ?? new string[0];
            _selectedIndex = 0;
            Invalidate();
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int v = Math.Max(0, Math.Min(_titles.Length - 1, value));
                if (v == _selectedIndex) return;
                _selectedIndex = v;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public void SetSelectedSilently(int value)
        {
            _selectedIndex = Math.Max(0, Math.Min(_titles.Length - 1, value));
            Invalidate();
        }

        private RectangleF GetItemRect(int index)
        {
            int n = Math.Max(1, _titles.Length);
            float gap = 8f;
            float w = (Width - gap * (n - 1)) / n;
            return new RectangleF(index * (w + gap), 0, w, Height);
        }

        private int HitIndex(int x)
        {
            for (int i = 0; i < _titles.Length; i++)
            {
                RectangleF r = GetItemRect(i);
                if (x >= r.Left && x <= r.Right) return i;
            }
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (Font titleFont = Theme.Font(9.6f, FontStyle.Bold))
            using (Font hintFont = Theme.Font(8.2f, FontStyle.Regular))
            {
                for (int i = 0; i < _titles.Length; i++)
                {
                    RectangleF r = GetItemRect(i);
                    bool selected = i == _selectedIndex;
                    bool hover = i == _hoverIndex && Enabled;
                    Color fill = selected ? Theme.PrimaryLight : (hover ? Color.FromArgb(248, 250, 253) : Color.White);
                    Color border = selected ? Theme.Primary : (hover ? Theme.Subtle : Color.FromArgb(217, 225, 236));
                    Color titleColor = selected ? Theme.PrimaryPressed : Theme.Ink;
                    Color hintColor = selected ? Color.FromArgb(75, 105, 173) : Theme.Muted;
                    if (!Enabled)
                    {
                        fill = selected ? Color.FromArgb(244, 247, 252) : Color.White;
                        border = Color.FromArgb(228, 234, 243);
                        titleColor = Theme.Subtle;
                        hintColor = Theme.Subtle;
                    }
                    Theme.FillRounded(g, fill, r, 10);
                    Theme.DrawRounded(g, border, selected && Enabled ? 1.35f : 1f, new RectangleF(r.X + 0.6f, r.Y + 0.6f, r.Width - 1.2f, r.Height - 1.2f), 9.4f);

                    float cy = r.Y + r.Height / 2f;
                    float cx = r.X + 19f;
                    using (Pen circle = new Pen(selected && Enabled ? Theme.Primary : Color.FromArgb(160, 176, 198), 1.6f))
                    {
                        g.DrawEllipse(circle, cx - 7.5f, cy - 7.5f, 15f, 15f);
                    }
                    if (selected)
                    {
                        using (SolidBrush dot = new SolidBrush(Enabled ? Theme.Primary : Theme.Subtle)) g.FillEllipse(dot, cx - 4f, cy - 4f, 8f, 8f);
                    }

                    int tx = (int)Math.Round(r.X + 35f);
                    int tw = (int)Math.Round(r.Right - tx - 8f);
                    int titleY = (int)Math.Round(r.Y + (r.Height - 48f) / 2f + 3f);
                    Rectangle titleRect = new Rectangle(tx, titleY, Math.Max(10, tw), 24);
                    Rectangle hintRect = new Rectangle(tx, titleY + 23, Math.Max(10, tw), 20);
                    TextRenderer.DrawText(g, _titles[i], titleFont, titleRect, titleColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    if (i < _hints.Length && _hints[i] != null)
                    {
                        TextRenderer.DrawText(g, _hints[i], hintFont, hintRect, hintColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    }

                    if (Focused && ShowFocusCues && selected)
                    {
                        using (Pen pen = new Pen(Theme.Alpha(Theme.Primary, 120), 1f)) { pen.DashStyle = DashStyle.Dot; g.DrawRectangle(pen, r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8); }
                    }
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitIndex(e.X);
            if (h != _hoverIndex) { _hoverIndex = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverIndex = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            Focus();
            int h = HitIndex(e.X);
            if (h >= 0) SelectedIndex = h;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Up) SelectedIndex = Math.Max(0, _selectedIndex - 1);
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Down) SelectedIndex = Math.Min(_titles.Length - 1, _selectedIndex + 1);
            else if (e.KeyCode == Keys.Home) SelectedIndex = 0;
            else if (e.KeyCode == Keys.End) SelectedIndex = _titles.Length - 1;
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnEnabledChanged(e); }
    }

    internal sealed class SlimProgressBar : Control
    {
        private double _value;
        private Color _trackColor = Color.FromArgb(232, 238, 247);
        private Color _barColor = Theme.Primary;

        public SlimProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Height = 6;
        }

        public double Value
        {
            get { return _value; }
            set { _value = Math.Max(0, Math.Min(100, value)); Invalidate(); }
        }

        public Color BarColor { get { return _barColor; } set { _barColor = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            if (Width <= 0 || Height <= 0) return;
            Theme.FillRounded(g, _trackColor, new RectangleF(0, 0, Width, Height), Height / 2f);
            float w = (float)(Width * _value / 100.0);
            if (w >= 2f) Theme.FillRounded(g, _barColor, new RectangleF(0, 0, Math.Max(Height, w), Height), Height / 2f);
        }
    }

    internal sealed class HeroBanner : Control
    {
        private int _fileCount;
        private int _keywordCount;
        private int _matchedCount;
        private int _successCount;

        public HeroBanner()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Height = 98;
            MinimumSize = new Size(850, 96);
        }

        public void UpdateStats(int fileCount, int keywordCount, int matchedCount, int successCount)
        {
            _fileCount = fileCount; _keywordCount = keywordCount; _matchedCount = matchedCount; _successCount = successCount;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            RectangleF bounds = new RectangleF(0, 0, Width, Height);
            using (GraphicsPath clip = Theme.RoundedPath(bounds, 18))
            {
                g.SetClip(clip, CombineMode.Intersect);
                using (LinearGradientBrush bg = new LinearGradientBrush(new RectangleF(0, 0, Math.Max(2, Width), Math.Max(2, Height)), Color.FromArgb(12, 34, 68), Color.FromArgb(24, 65, 132), 12f))
                {
                    g.FillRectangle(bg, bounds);
                }
                using (SolidBrush deco = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
                {
                    g.FillEllipse(deco, Width - 380, -190, 460, 460);
                    g.FillEllipse(deco, Width - 520, 35, 300, 300);
                }
                using (SolidBrush dot1 = new SolidBrush(Color.FromArgb(38, 125, 211, 252)))
                {
                    g.FillEllipse(dot1, Width - 690, 12, 70, 70);
                }
                g.ResetClip();
            }

            RectangleF logo = new RectangleF(22, (Height - 56) / 2f, 56, 56);
            using (LinearGradientBrush logoBrush = new LinearGradientBrush(logo, Color.FromArgb(96, 165, 250), Color.FromArgb(37, 99, 235), 55f))
            using (GraphicsPath logoPath = Theme.RoundedPath(logo, 15))
            {
                g.FillPath(logoBrush, logoPath);
            }
            Theme.DrawRounded(g, Color.FromArgb(90, 255, 255, 255), 1f, new RectangleF(logo.X + 0.5f, logo.Y + 0.5f, logo.Width - 1, logo.Height - 1), 14.5f);
            using (Font iconFont = Theme.IconFont(21f))
            {
                TextRenderer.DrawText(g, "\uE721", iconFont, Rectangle.Round(logo), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
            using (SolidBrush accent = new SolidBrush(Color.FromArgb(250, 204, 21))) g.FillEllipse(accent, logo.Right - 15, logo.Bottom - 15, 10, 10);

            using (Font titleFont = Theme.Font(19.5f, FontStyle.Bold))
            using (Font subFont = Theme.Font(9.2f, FontStyle.Regular))
            using (Font badgeFont = Theme.Font(8.2f, FontStyle.Bold))
            using (Font labelFont = Theme.Font(8.2f, FontStyle.Regular))
            using (Font valueFont = Theme.Font(17.5f, FontStyle.Bold))
            {
                string title = "清单快找 · 批量文件查找与移动存储";
                g.DrawString(title, titleFont, Brushes.White, new PointF(92, 13));
                SizeF titleSize = g.MeasureString(title, titleFont);
                using (SolidBrush subBrush = new SolidBrush(Color.FromArgb(188, 214, 248)))
                {
                    g.DrawString("按清单批量查找 · 复制 / 剪切 / 删除 · 支持多级文件夹", subFont, subBrush, new PointF(93, 55));
                }

                int statsWidth = 4 * 112;
                int statsX = Width - 22 - statsWidth;
                float badgeX = 92 + titleSize.Width + 8;
                if (badgeX + 62 < statsX - 8)
                {
                    RectangleF br = new RectangleF(badgeX, 23, 54, 23);
                    Theme.FillRounded(g, Color.FromArgb(34, 255, 255, 255), br, 11.5f);
                    Theme.DrawRounded(g, Color.FromArgb(56, 255, 255, 255), 1f, new RectangleF(br.X + 0.5f, br.Y + 0.5f, br.Width - 1, br.Height - 1), 11f);
                    StringFormat sf = new StringFormat(); sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
                    using (SolidBrush badgeBrush = new SolidBrush(Color.FromArgb(226, 238, 255)))
                    {
                        g.DrawString("v1.0.3", badgeFont, badgeBrush, br, sf);
                    }
                    sf.Dispose();
                }

                string[] labels = new string[] { "文件库", "清单关键词", "已匹配", "成功处理" };
                int[] values = new int[] { _fileCount, _keywordCount, _matchedCount, _successCount };
                for (int i = 0; i < 4; i++)
                {
                    float cx = statsX + i * 112;
                    if (i > 0)
                    {
                        using (Pen divider = new Pen(Color.FromArgb(42, 255, 255, 255), 1f)) g.DrawLine(divider, cx, 22, cx, Height - 22);
                    }
                    using (SolidBrush labelBrush = new SolidBrush(Color.FromArgb(165, 197, 237)))
                    {
                        g.DrawString(labels[i], labelFont, labelBrush, new PointF(cx + 15, 19));
                    }
                    g.DrawString(values[i].ToString("N0"), valueFont, Brushes.White, new PointF(cx + 14, 42));
                }
            }
        }
    }

    internal sealed class ResultsGrid : DataGridView
    {
        private string _emptyTitle = "还没有处理结果";
        private string _emptySubtitle = "① 选择文件库  ② 输入清单  ③ 选择保存位置  ④ 点击开始查找";

        public ResultsGrid()
        {
            DoubleBuffered = true;
        }

        public void SetEmptyState(string title, string subtitle)
        {
            _emptyTitle = title ?? "";
            _emptySubtitle = subtitle ?? "";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (RowCount > 0 || _emptyTitle.Length == 0) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            int top = ColumnHeadersHeight;
            int areaH = Height - top;
            using (Font titleFont = Theme.Font(11.5f, FontStyle.Bold))
            using (Font subFont = Theme.Font(8.8f, FontStyle.Regular))
            {
                if (areaH >= 150)
                {
                    int iconSize = 54;
                    int block = 54 + 12 + 27 + 4 + 22;
                    int iconY = top + Math.Max(4, (areaH - block) / 2);
                    RectangleF circle = new RectangleF(Width / 2f - iconSize / 2f, iconY, iconSize, iconSize);
                    using (SolidBrush b = new SolidBrush(Theme.PrimaryLight)) g.FillEllipse(b, circle);
                    using (Pen p = new Pen(Theme.Primary, 2.7f))
                    {
                        float mag = iconSize * 0.28f;
                        float mx = circle.X + iconSize * 0.42f;
                        float my = circle.Y + iconSize * 0.42f;
                        g.DrawEllipse(p, mx - mag / 2f, my - mag / 2f, mag, mag);
                        g.DrawLine(p, mx + mag * 0.34f, my + mag * 0.34f, mx + mag * 0.95f, my + mag * 0.95f);
                    }
                    Rectangle titleRect = new Rectangle(10, iconY + iconSize + 10, Width - 20, 27);
                    Rectangle subRect = new Rectangle(20, iconY + iconSize + 37, Width - 40, 24);
                    TextRenderer.DrawText(g, _emptyTitle, titleFont, titleRect, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, _emptySubtitle, subFont, subRect, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                else if (areaH >= 64)
                {
                    int titleY = top + (areaH - 48) / 2;
                    Rectangle titleRect = new Rectangle(10, titleY, Width - 20, 27);
                    Rectangle subRect = new Rectangle(20, titleY + 27, Width - 40, 22);
                    TextRenderer.DrawText(g, _emptyTitle, titleFont, titleRect, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, _emptySubtitle, subFont, subRect, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                else if (areaH >= 24)
                {
                    Rectangle titleRect = new Rectangle(10, top, Width - 20, areaH);
                    TextRenderer.DrawText(g, _emptyTitle, subFont, titleRect, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }
            }
        }
    }
}
