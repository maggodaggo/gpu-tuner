// Farben und kleine Bausteine für die Oberfläche.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace GpuTuner
{
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(24, 25, 28);
        public static readonly Color Side = Color.FromArgb(18, 19, 21);
        public static readonly Color Card = Color.FromArgb(34, 36, 40);
        public static readonly Color CardAlt = Color.FromArgb(40, 42, 47);
        public static readonly Color Line = Color.FromArgb(55, 58, 64);
        public static readonly Color Text = Color.FromArgb(232, 234, 237);
        public static readonly Color Dim = Color.FromArgb(150, 156, 164);
        public static readonly Color Accent = Color.FromArgb(118, 185, 0);   // NVIDIA-Grün
        public static readonly Color AccentDark = Color.FromArgb(78, 124, 0);
        public static readonly Color Warn = Color.FromArgb(240, 180, 40);
        public static readonly Color Bad = Color.FromArgb(235, 87, 87);
        public static readonly Color Changed = Color.FromArgb(52, 64, 34);

        public static Font Base = new Font("Segoe UI", 9.5f);
        public static Font Small = new Font("Segoe UI", 8.5f);
        public static Font Bold = new Font("Segoe UI Semibold", 9.5f);
        public static Font H1 = new Font("Segoe UI Semibold", 15f);
        public static Font H2 = new Font("Segoe UI Semibold", 11.5f);
        public static Font Big = new Font("Segoe UI Semibold", 20f);
        public static Font Mono = new Font("Consolas", 9f);

        public static Label L(string text, Font f = null, Color? c = null, bool auto = true)
        {
            return new Label { Text = text, Font = f ?? Base, ForeColor = c ?? Text, AutoSize = auto, BackColor = Color.Transparent, UseMnemonic = false };
        }

        /// <summary>Mehrzeiliger Hinweistext mit fester Breite.</summary>
        public static Label Para(string text, int width, Color? c = null, Font f = null)
        {
            var l = new Label { Text = text, Font = f ?? Small, ForeColor = c ?? Dim, AutoSize = true, MaximumSize = new Size(width, 0), BackColor = Color.Transparent, UseMnemonic = false };
            return l;
        }

        public static Button Btn(string text, bool primary = false, int width = 0)
        {
            var b = new Button
            {
                Text = text, Font = primary ? Bold : Base, FlatStyle = FlatStyle.Flat, AutoSize = width == 0,
                ForeColor = primary ? Color.Black : Text, BackColor = primary ? Accent : CardAlt,
                Cursor = Cursors.Hand, Padding = new Padding(10, 3, 10, 3), Height = 32, UseVisualStyleBackColor = false
            };
            if (width > 0) b.Width = width;
            b.FlatAppearance.BorderColor = primary ? Accent : Line;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(140, 205, 20) : Line;
            b.FlatAppearance.MouseDownBackColor = primary ? AccentDark : Card;
            return b;
        }

        public static ComboBox Combo(int width)
        {
            return new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Width = width, FlatStyle = FlatStyle.Flat,
                BackColor = CardAlt, ForeColor = Text, Font = Base
            };
        }

        public static CheckBox Check(string text)
        {
            return new DarkCheck { Text = text, ForeColor = Text, Font = Base, Cursor = Cursors.Hand };
        }

        /// <summary>Abschnitt mit Überschrift; Inhalt wird in einem FlowLayoutPanel (vertikal) gestapelt.</summary>
        public static FlowLayoutPanel Section(Control parent, string title, int width, string subtitle = null)
        {
            var card = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Card, Padding = new Padding(16, 12, 16, 14), Margin = new Padding(0, 0, 0, 12), MinimumSize = new Size(width, 0), MaximumSize = new Size(width, 0)
            };
            card.Controls.Add(L(title, H2));
            if (subtitle != null) card.Controls.Add(Para(subtitle, width - 40));
            parent.Controls.Add(card);
            return card;
        }

        public static FlowLayoutPanel Row(params Control[] items)
        {
            var r = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 6, 0, 0) };
            foreach (var c in items) { c.Margin = c is Label ? new Padding(0, 5, 8, 0) : new Padding(0, 0, 8, 0); r.Controls.Add(c); }
            return r;
        }

        public static string Fmt(double v, string unit, string fmt = "0")
        {
            return double.IsNaN(v) ? "–" : v.ToString(fmt) + (unit.Length > 0 ? " " + unit : "");
        }
    }

    /// <summary>Selbst gezeichnete Checkbox: sieht unabhängig von Windows-Stilen und Hintergrund gleich aus.</summary>
    public class DarkCheck : CheckBox
    {
        public DarkCheck()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            UseMnemonic = false;
        }

        int Box { get { return Math.Max(14, Font.Height - 2); } }

        public override Size GetPreferredSize(Size proposed)
        {
            var t = TextRenderer.MeasureText(Text, Font);
            return new Size(Box + 8 + t.Width + 4, Math.Max(Box, t.Height) + 4);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Size = GetPreferredSize(Size.Empty); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Size = GetPreferredSize(Size.Empty); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        bool _hover;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color bg = Parent != null ? Parent.BackColor : Theme.Card;
            if (bg.A < 255) bg = Theme.Card;
            g.Clear(bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int b = Box;
            int y = (Height - b) / 2;
            var r = new Rectangle(1, y, b, b);
            using (var fill = new SolidBrush(Checked ? Theme.Accent : Theme.CardAlt))
                g.FillRectangle(fill, r);
            using (var pen = new Pen(Checked || _hover ? Theme.Accent : Theme.Dim, 1.5f))
                g.DrawRectangle(pen, r);
            if (Checked)
                using (var pen = new Pen(Color.Black, 2.2f))
                    g.DrawLines(pen, new[] { new PointF(r.X + b * 0.22f, r.Y + b * 0.52f), new PointF(r.X + b * 0.42f, r.Y + b * 0.72f), new PointF(r.X + b * 0.80f, r.Y + b * 0.28f) });
            var tr = new Rectangle(b + 8, 0, Width - b - 8, Height);
            TextRenderer.DrawText(g, Text, Font, tr, Enabled ? ForeColor : Theme.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, new Rectangle(b + 6, 1, Width - b - 7, Height - 2));
        }
    }

    /// <summary>Scrollbare Seite mit vertikalem Stapel.</summary>
    public class Page : Panel
    {
        public FlowLayoutPanel Stack;
        public int ContentWidth = 860;
        public Page()
        {
            Dock = DockStyle.Fill; AutoScroll = true; BackColor = Theme.Bg; Padding = new Padding(24, 18, 24, 18);
            Stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Bg, Location = new Point(24, 18) };
            Controls.Add(Stack);
        }
        public virtual void OnShown() { }
        public virtual void OnTargetChanged() { }
        public virtual void OnHidden() { }
    }
}
