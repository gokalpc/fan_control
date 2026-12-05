// Fan Kontrol - ozel cizimli arayuz kontrolleri (koyu tema, MSI/OMEN tarzi)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace FanKontrol
{
    public static class Theme
    {
        public static float K = 1f;
        public static int D(float v) { return (int)Math.Round(v * K); }
        public static float F(float v) { return v * K; }

        public static readonly Color Bg = Color.FromArgb(11, 13, 18);
        public static readonly Color Side = Color.FromArgb(15, 18, 25);
        public static readonly Color Card = Color.FromArgb(20, 24, 33);
        public static readonly Color CardHi = Color.FromArgb(27, 32, 44);
        public static readonly Color Border = Color.FromArgb(36, 42, 56);
        public static readonly Color Text = Color.FromArgb(234, 236, 242);
        public static readonly Color Sub = Color.FromArgb(136, 145, 164);
        public static readonly Color Dim = Color.FromArgb(80, 88, 106);
        public static readonly Color Accent = Color.FromArgb(232, 36, 58);
        public static readonly Color Cpu = Color.FromArgb(255, 74, 92);
        public static readonly Color Gpu = Color.FromArgb(44, 190, 245);
        public static readonly Color Ok = Color.FromArgb(46, 204, 113);
        public static readonly Color Warn = Color.FromArgb(245, 166, 35);

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        public static Font Font(float pt, bool semi = false, bool light = false)
        {
            string fam = semi ? "Segoe UI Semibold" : light ? "Segoe UI Light" : "Segoe UI";
            string key = fam + pt;
            Font f;
            if (!fonts.TryGetValue(key, out f)) { f = new Font(fam, pt); fonts[key] = f; }
            return f;
        }
        public static Font Icon(float pt)
        {
            string key = "icon" + pt;
            Font f;
            if (!fonts.TryGetValue(key, out f)) { f = new Font("Segoe MDL2 Assets", pt); fonts[key] = f; }
            return f;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color TempColor(int t)
        {
            if (t < 0) return Dim;
            if (t < 60) return Ok;
            if (t < 80) return Warn;
            return Accent;
        }

        public static Color Alpha(Color c, int a) { return Color.FromArgb(a, c); }

        public static void HQ(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void Box(Graphics g, RectangleF r, Color fill, Color border, float rad)
        {
            using (var p = Round(r, rad))
            using (var b = new SolidBrush(fill))
            using (var pen = new Pen(border, Math.Max(1f, K)))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
        }

        public static void Str(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(s, f, b, r, sf);
        }

        public static void Str(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y);
        }

        // Fan pervanesi cizimi (logo, tepsi ikonu, fan kartlari)
        public static void FanGlyph(Graphics g, PointF c, float r, float angle, Color col)
        {
            var st = g.Save();
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform(angle);
            using (var b = new SolidBrush(col))
            {
                for (int i = 0; i < 5; i++)
                {
                    using (var p = new GraphicsPath())
                    {
                        p.AddBezier(0, -r * 0.18f, r * 0.55f, -r * 0.95f, r * 1.05f, -r * 0.35f, r * 0.92f, r * 0.05f);
                        p.AddBezier(r * 0.92f, r * 0.05f, r * 0.6f, -r * 0.2f, r * 0.3f, -r * 0.05f, 0, r * 0.18f);
                        p.CloseFigure();
                        g.FillPath(b, p);
                    }
                    g.RotateTransform(72);
                }
                g.FillEllipse(b, -r * 0.24f, -r * 0.24f, r * 0.48f, r * 0.48f);
            }
            g.Restore(st);
        }
    }

    public class DB : Control
    {
        protected bool hover, down;
        public DB()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    }

    public class DBPanel : Panel
    {
        public DBPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }
    }

    // Sayfa basligi + alt basligi cizen panel
    public class Page : DBPanel
    {
        public string Title = "", Subtitle = "";
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; Theme.HQ(g);
            Theme.Str(g, Title, Theme.Font(17, true), Theme.Text, Theme.D(28), Theme.D(10));
            Theme.Str(g, Subtitle, Theme.Font(9.5f), Theme.Sub, Theme.D(30), Theme.D(46));
        }
    }

    public class NavButton : DB
    {
        public string Glyph = "";
        public bool Selected;
        public NavButton() { Cursor = Cursors.Hand; BackColor = Theme.Side; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            var r = new RectangleF(Theme.D(12), 0, Width - Theme.D(24), Height);
            if (Selected || hover)
            {
                Theme.Box(g, r, Selected ? Theme.CardHi : Theme.Card, Selected ? Theme.Border : Theme.Card, Theme.F(8));
            }
            if (Selected)
            {
                using (var b = new SolidBrush(Theme.Accent))
                using (var p = Theme.Round(new RectangleF(Theme.D(12), Height * 0.28f, Theme.F(4), Height * 0.44f), Theme.F(2)))
                    g.FillPath(b, p);
            }
            var c = Selected ? Theme.Text : hover ? Theme.Text : Theme.Sub;
            Theme.Str(g, Glyph, Theme.Icon(12), Selected ? Theme.Accent : c, new RectangleF(Theme.D(26), 0, Theme.D(30), Height), StringAlignment.Center, StringAlignment.Center);
            Theme.Str(g, Text, Theme.Font(10.5f, Selected), c, new RectangleF(Theme.D(64), 0, Width - Theme.D(70), Height), StringAlignment.Near, StringAlignment.Center);
        }
    }

    public class FlatButton : DB
    {
        public bool Primary;
        public string Glyph;
        public Color? Tint;
        public FlatButton() { Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color acc = Tint ?? Theme.Accent;
            Color fill = Primary ? (down ? ControlPaint.Dark(acc, 0.1f) : hover ? ControlPaint.Light(acc, 0.15f) : acc)
                                 : (down ? Theme.Border : hover ? Theme.CardHi : Theme.Card);
            Theme.Box(g, r, Enabled ? fill : Theme.Card, Primary ? fill : (hover ? Theme.Dim : Theme.Border), Theme.F(7));
            var tc = Enabled ? (Primary ? Color.White : Theme.Text) : Theme.Dim;
            if (!string.IsNullOrEmpty(Glyph))
            {
                var sz = g.MeasureString(Text, Theme.Font(10, true));
                float total = sz.Width + Theme.F(24);
                float x = (Width - total) / 2;
                Theme.Str(g, Glyph, Theme.Icon(10.5f), tc, new RectangleF(x, 0, Theme.F(20), Height), StringAlignment.Center, StringAlignment.Center);
                Theme.Str(g, Text, Theme.Font(10, true), tc, new RectangleF(x + Theme.F(24), 0, sz.Width + 4, Height), StringAlignment.Near, StringAlignment.Center);
            }
            else
                Theme.Str(g, Text, Theme.Font(10, true), tc, new RectangleF(0, 0, Width, Height), StringAlignment.Center, StringAlignment.Center);
        }
    }

    public class Toggle : DB
    {
        bool on;
        public string Sub = "";
        public event EventHandler Changed;
        public Toggle() { Cursor = Cursors.Hand; }
        public bool Checked { get { return on; } set { on = value; Invalidate(); } }
        protected override void OnClick(EventArgs e)
        {
            on = !on; Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
            base.OnClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            Theme.Box(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), hover ? Theme.CardHi : Theme.Card, Theme.Border, Theme.F(8));
            Theme.Str(g, Text, Theme.Font(10.5f, true), Theme.Text, new RectangleF(Theme.D(18), Theme.D(6), Width - Theme.D(110), Height / 2f), StringAlignment.Near, StringAlignment.Center);
            Theme.Str(g, Sub, Theme.Font(8.5f), Theme.Sub, new RectangleF(Theme.D(18), Height / 2f - Theme.D(2), Width - Theme.D(110), Height / 2f - Theme.D(4)), StringAlignment.Near, StringAlignment.Center);
            float w = Theme.F(46), h = Theme.F(24);
            var tr = new RectangleF(Width - w - Theme.F(20), (Height - h) / 2, w, h);
            using (var p = Theme.Round(tr, h / 2))
            using (var b = new SolidBrush(on ? Theme.Accent : Theme.Border))
                g.FillPath(b, p);
            float k = h - Theme.F(6);
            float kx = on ? tr.Right - k - Theme.F(3) : tr.X + Theme.F(3);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, kx, tr.Y + Theme.F(3), k, k);
        }
    }

    public class SliderRow : DB
    {
        public int Min = 0, Max = 100, Value = 50;
        public string Unit = "°C", Sub = "";
        public Color Color = Theme.Accent;
        public event EventHandler Changed;
        bool drag;
        public SliderRow() { Cursor = Cursors.Hand; }
        RectangleF Track { get { return new RectangleF(Theme.F(18), Height - Theme.F(20), Width - Theme.F(36), Theme.F(5)); } }
        void SetFrom(int x)
        {
            var t = Track;
            int v = (int)Math.Round(Min + (x - t.X) / t.Width * (Max - Min));
            v = Math.Max(Min, Math.Min(Max, v));
            if (v != Value) { Value = v; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        }
        protected override void OnMouseDown(MouseEventArgs e) { drag = true; SetFrom(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) SetFrom(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; base.OnMouseUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            Theme.Box(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), hover ? Theme.CardHi : Theme.Card, Theme.Border, Theme.F(8));
            Theme.Str(g, Text, Theme.Font(10.5f, true), Theme.Text, new RectangleF(Theme.F(18), Theme.F(8), Width * 0.6f, Theme.F(22)), StringAlignment.Near, StringAlignment.Center);
            Theme.Str(g, Sub, Theme.Font(8.5f), Theme.Sub, new RectangleF(Theme.F(18), Theme.F(29), Width * 0.75f, Theme.F(18)), StringAlignment.Near, StringAlignment.Center);
            Theme.Str(g, Value + " " + Unit, Theme.Font(12, true), Color, new RectangleF(Width * 0.6f, Theme.F(8), Width * 0.4f - Theme.F(18), Theme.F(26)), StringAlignment.Far, StringAlignment.Center);
            var t = Track;
            using (var p = Theme.Round(t, t.Height / 2)) using (var b = new SolidBrush(Theme.Border)) g.FillPath(b, p);
            float fx = t.X + t.Width * (Value - Min) / (float)(Max - Min);
            using (var p = Theme.Round(new RectangleF(t.X, t.Y, Math.Max(t.Height, fx - t.X), t.Height), t.Height / 2)) using (var b = new SolidBrush(Color)) g.FillPath(b, p);
            float k = Theme.F(16);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, fx - k / 2, t.Y + t.Height / 2 - k / 2, k, k);
            using (var pen = new Pen(Color, Theme.F(3))) g.DrawEllipse(pen, fx - k / 2, t.Y + t.Height / 2 - k / 2, k, k);
        }
    }

    public class Segmented : DB
    {
        public string[] Items = new string[0];
        public Color[] Colors;
        int sel;
        public event EventHandler Changed;
        public Segmented() { Cursor = Cursors.Hand; }
        public int Selected { get { return sel; } set { sel = value; Invalidate(); } }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = Math.Max(0, Math.Min(Items.Length - 1, e.X * Items.Length / Width));
            if (i != sel) { sel = i; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
            base.OnMouseClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            Theme.Box(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Card, Theme.Border, Theme.F(8));
            float w = (Width - Theme.F(8)) / (float)Items.Length;
            for (int i = 0; i < Items.Length; i++)
            {
                var r = new RectangleF(Theme.F(4) + i * w, Theme.F(4), w, Height - Theme.F(8));
                Color c = Colors != null ? Colors[i] : Theme.Accent;
                if (i == sel) Theme.Box(g, r, Theme.CardHi, Theme.Alpha(c, 160), Theme.F(6));
                Theme.Str(g, Items[i], Theme.Font(10, true), i == sel ? c : Theme.Sub, r, StringAlignment.Center, StringAlignment.Center);
            }
        }
    }

    // Yay seklinde sicaklik gostergesi
    public class Gauge : DB
    {
        public string Title = "", Caption = "";
        public int Value = -1, Max = 100;
        public Color TagColor = Theme.Accent;
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            Theme.Box(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Card, Theme.Border, Theme.F(12));
            using (var b = new SolidBrush(TagColor)) g.FillEllipse(b, Theme.F(18), Theme.F(20), Theme.F(8), Theme.F(8));
            Theme.Str(g, Title, Theme.Font(9.5f, true), Theme.Sub, Theme.F(30), Theme.F(13));
            float size = Math.Min(Width - Theme.F(60), Height - Theme.F(50));
            var ar = new RectangleF((Width - size) / 2, Theme.F(44), size, size);
            float pw = Theme.F(10);
            ar.Inflate(-pw / 2, -pw / 2);
            using (var pen = new Pen(Theme.Border, pw) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(pen, ar, 135, 270);
            if (Value >= 0)
            {
                float sweep = 270f * Math.Max(0, Math.Min(Max, Value)) / Max;
                var col = Theme.TempColor(Value);
                using (var pen = new Pen(col, pw) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    if (sweep > 0.5f) g.DrawArc(pen, ar, 135, sweep);
            }
            string v = Value >= 0 ? Value.ToString() : "--";
            Theme.Str(g, v, Theme.Font(26, false, true), Theme.Text, new RectangleF(ar.X, ar.Y + ar.Height * 0.18f, ar.Width, ar.Height * 0.5f), StringAlignment.Center, StringAlignment.Center);
            Theme.Str(g, "°C", Theme.Font(9), Theme.Sub, new RectangleF(ar.X, ar.Y + ar.Height * 0.62f, ar.Width, Theme.F(20)), StringAlignment.Center, StringAlignment.Center);
            Theme.Str(g, Caption, Theme.Font(8.5f), Theme.Sub, new RectangleF(0, Height - Theme.F(30), Width, Theme.F(22)), StringAlignment.Center, StringAlignment.Center);
        }
    }

    // Donen fan + RPM karti
    public class FanCard : DB
    {
        public string Title = "";
        public int Rpm, Pct;
        public Color TagColor = Theme.Accent;
        public float Angle;
        public void Spin(float dt)
        {
            if (Rpm <= 0) return;
            Angle = (Angle + Math.Min(Rpm / 4000f, 1.2f) * 720f * dt) % 360f;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            Theme.Box(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Card, Theme.Border, Theme.F(12));
            using (var b = new SolidBrush(TagColor)) g.FillEllipse(b, Theme.F(18), Theme.F(20), Theme.F(8), Theme.F(8));
            Theme.Str(g, Title, Theme.Font(9.5f, true), Theme.Sub, Theme.F(30), Theme.F(13));
            float r = Theme.F(34);
            var c = new PointF(Width / 2f, Theme.F(44) + r + Theme.F(4));
            using (var b = new SolidBrush(Theme.Alpha(TagColor, 22))) g.FillEllipse(b, c.X - r - Theme.F(8), c.Y - r - Theme.F(8), (r + Theme.F(8)) * 2, (r + Theme.F(8)) * 2);
            using (var pen = new Pen(Theme.Alpha(TagColor, 90), Theme.F(2))) g.DrawEllipse(pen, c.X - r - Theme.F(8), c.Y - r - Theme.F(8), (r + Theme.F(8)) * 2, (r + Theme.F(8)) * 2);
            Theme.FanGlyph(g, c, r, Angle, Rpm > 0 ? TagColor : Theme.Dim);
            string rpm = Rpm > 0 ? Rpm.ToString("N0") : "0";
            Theme.Str(g, rpm, Theme.Font(17, false, true), Theme.Text, new RectangleF(0, c.Y + r + Theme.F(12), Width, Theme.F(32)), StringAlignment.Center, StringAlignment.Center);
            Theme.Str(g, Rpm > 0 ? "RPM  •  %" + Pct : "DURDU  •  %" + Pct, Theme.Font(8.5f), Rpm > 0 ? Theme.Sub : Theme.Warn,
                new RectangleF(0, Height - Theme.F(30), Width, Theme.F(22)), StringAlignment.Center, StringAlignment.Center);
        }
    }

    public class ModeTile : DB
    {
        public FanMode Mode;
        public string Glyph = "", Title = "", Sub = "";
        public bool Selected, Danger;
        public string Badge;
        public ModeTile() { Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color acc = Danger ? Theme.Warn : Theme.Accent;
            if (Selected)
            {
                using (var p = Theme.Round(r, Theme.F(12)))
                using (var b = new LinearGradientBrush(r, Theme.Alpha(acc, 70), Theme.Card, LinearGradientMode.ForwardDiagonal))
                    g.FillPath(b, p);
                using (var p = Theme.Round(r, Theme.F(12)))
                using (var pen = new Pen(acc, Theme.F(1.6f))) g.DrawPath(pen, p);
            }
            else
                Theme.Box(g, r, hover ? Theme.CardHi : Theme.Card, hover ? Theme.Dim : Theme.Border, Theme.F(12));
            float ic = Theme.F(40);
            var icr = new RectangleF(Theme.F(16), (Height - ic) / 2, ic, ic);
            using (var p = Theme.Round(icr, Theme.F(10)))
            using (var b = new SolidBrush(Selected ? acc : Theme.CardHi)) g.FillPath(b, p);
            Theme.Str(g, Glyph, Theme.Icon(14), Selected ? Color.White : (Danger ? Theme.Warn : Theme.Sub), icr, StringAlignment.Center, StringAlignment.Center);
            float tx = icr.Right + Theme.F(12);
            Theme.Str(g, Title, Theme.Font(10.5f, true), Theme.Text, new RectangleF(tx, Height / 2f - Theme.F(22), Width - tx - Theme.F(8), Theme.F(22)), StringAlignment.Near, StringAlignment.Center);
            Theme.Str(g, Sub, Theme.Font(8.5f), Theme.Sub, new RectangleF(tx, Height / 2f, Width - tx - Theme.F(8), Theme.F(20)), StringAlignment.Near, StringAlignment.Center);
            if (!string.IsNullOrEmpty(Badge))
            {
                var bs = g.MeasureString(Badge, Theme.Font(7.5f, true));
                var br = new RectangleF(Width - bs.Width - Theme.F(18), Theme.F(8), bs.Width + Theme.F(10), Theme.F(18));
                using (var p = Theme.Round(br, Theme.F(9))) using (var b = new SolidBrush(Theme.Alpha(Theme.Warn, 50))) g.FillPath(b, p);
                Theme.Str(g, Badge, Theme.Font(7.5f, true), Theme.Warn, br, StringAlignment.Center, StringAlignment.Center);
            }
        }
    }

    // Sicaklik gecmisi grafigi
    public class HistoryChart : DB
    {
        readonly List<int> cpu = new List<int>(), gpu = new List<int>();
        const int N = 160;
        public void Add(int c, int g)
        {
            cpu.Add(c); gpu.Add(g);
            if (cpu.Count > N) { cpu.RemoveAt(0); gpu.RemoveAt(0); }
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            Theme.Box(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Card, Theme.Border, Theme.F(12));
            Theme.Str(g, "Sıcaklık Geçmişi", Theme.Font(9.5f, true), Theme.Sub, Theme.F(18), Theme.F(12));
            float lx = Width - Theme.F(200);
            using (var b = new SolidBrush(Theme.Cpu)) g.FillEllipse(b, lx, Theme.F(19), Theme.F(8), Theme.F(8));
            Theme.Str(g, "CPU", Theme.Font(8.5f), Theme.Sub, lx + Theme.F(12), Theme.F(13));
            using (var b = new SolidBrush(Theme.Gpu)) g.FillEllipse(b, lx + Theme.F(60), Theme.F(19), Theme.F(8), Theme.F(8));
            Theme.Str(g, "GPU", Theme.Font(8.5f), Theme.Sub, lx + Theme.F(72), Theme.F(13));
            Theme.Str(g, "~4 dk", Theme.Font(8.5f), Theme.Dim, lx + Theme.F(130), Theme.F(13));
            var pr = new RectangleF(Theme.F(48), Theme.F(42), Width - Theme.F(66), Height - Theme.F(58));
            const int lo = 20, hi = 100;
            using (var pen = new Pen(Theme.Border, 1) { DashStyle = DashStyle.Dot })
                for (int t = lo; t <= hi; t += 20)
                {
                    float y = pr.Bottom - (t - lo) / (float)(hi - lo) * pr.Height;
                    g.DrawLine(pen, pr.X, y, pr.Right, y);
                    Theme.Str(g, t + "°", Theme.Font(7.5f), Theme.Dim, new RectangleF(0, y - Theme.F(8), pr.X - Theme.F(8), Theme.F(16)), StringAlignment.Far, StringAlignment.Center);
                }
            Draw(g, pr, gpu, Theme.Gpu, lo, hi);
            Draw(g, pr, cpu, Theme.Cpu, lo, hi);
        }
        static void Draw(Graphics g, RectangleF pr, List<int> data, Color c, int lo, int hi)
        {
            if (data.Count < 2) return;
            var pts = new PointF[data.Count];
            for (int i = 0; i < data.Count; i++)
            {
                float x = pr.Right - (data.Count - 1 - i) * pr.Width / (N - 1);
                float v = Math.Max(lo, Math.Min(hi, data[i]));
                pts[i] = new PointF(x, pr.Bottom - (v - lo) / (hi - lo) * pr.Height);
            }
            using (var path = new GraphicsPath())
            {
                path.AddLines(pts);
                path.AddLine(pts[pts.Length - 1], new PointF(pts[pts.Length - 1].X, pr.Bottom));
                path.AddLine(new PointF(pts[pts.Length - 1].X, pr.Bottom), new PointF(pts[0].X, pr.Bottom));
                path.CloseFigure();
                using (var b = new LinearGradientBrush(pr, Theme.Alpha(c, 60), Theme.Alpha(c, 0), LinearGradientMode.Vertical))
                    g.FillPath(b, path);
            }
            using (var pen = new Pen(c, Theme.F(2)) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts);
            var last = pts[pts.Length - 1];
            using (var b = new SolidBrush(c)) g.FillEllipse(b, last.X - Theme.F(4), last.Y - Theme.F(4), Theme.F(8), Theme.F(8));
        }
    }

    // Surukle-birak fan egrisi editoru. EC esik tabanli calisir: sicaklik esigi asilinca o noktanin hizina gecilir.
    public class CurveEditor : DB
    {
        public int[] Speeds = new int[6];
        public int[] Thresh = { 50, 57, 64, 70, 76 };
        public int[] Ghost;
        public Color LineColor = Theme.Cpu, GhostColor = Theme.Gpu;
        public string Label = "CPU";
        public int LiveTemp = -1, LivePct = -1;
        public const int MaxPct = 150;
        const float XMin = 30, XMax = 100;
        int sel = -1, hov = -1;
        bool drag;
        public event EventHandler Changed;

        public CurveEditor() { Cursor = Cursors.Hand; TabStop = true; }

        RectangleF Plot { get { return new RectangleF(Theme.F(64), Theme.F(56), Width - Theme.F(92), Height - Theme.F(108)); } }
        float TempOf(int i) { return i == 0 ? Thresh[0] - 10 : Thresh[i - 1]; }
        float X(float t) { var p = Plot; return p.X + (t - XMin) / (XMax - XMin) * p.Width; }
        float Y(float pct) { var p = Plot; return p.Bottom - pct / MaxPct * p.Height; }
        PointF Pt(int i) { return new PointF(X(TempOf(i)), Y(Speeds[i])); }

        int Nearest(float mx)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < 6; i++) { float d = Math.Abs(X(TempOf(i)) - mx); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        void SetFromY(int i, float my)
        {
            var p = Plot;
            int v = (int)Math.Round((p.Bottom - my) / p.Height * MaxPct);
            v = Math.Max(0, Math.Min(MaxPct, v));
            if (Speeds[i] != v) { Speeds[i] = v; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            var p = Plot;
            var hit = new RectangleF(p.X - Theme.F(30), p.Y - Theme.F(30), p.Width + Theme.F(60), p.Height + Theme.F(50));
            if (hit.Contains(e.Location))
            {
                sel = Nearest(e.X); drag = true;
                if (Math.Abs(Pt(sel).Y - e.Y) > Theme.F(14)) SetFromY(sel, e.Y);
                Invalidate();
            }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (drag && sel >= 0) SetFromY(sel, e.Y);
            else
            {
                int h = Nearest(e.X);
                if (h != hov) { hov = h; Invalidate(); }
            }
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { hov = -1; base.OnMouseLeave(e); }
        protected override bool IsInputKey(Keys k)
        {
            var kc = k & Keys.KeyCode;
            return kc == Keys.Up || kc == Keys.Down || kc == Keys.Left || kc == Keys.Right || base.IsInputKey(k);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (sel < 0) sel = 0;
            int step = e.Shift ? 5 : 1;
            if (e.KeyCode == Keys.Left) sel = Math.Max(0, sel - 1);
            else if (e.KeyCode == Keys.Right) sel = Math.Min(5, sel + 1);
            else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                int v = Speeds[sel] + (e.KeyCode == Keys.Up ? step : -step);
                Speeds[sel] = Math.Max(0, Math.Min(MaxPct, v));
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
            Invalidate();
            base.OnKeyDown(e);
        }

        PointF[] StepPath(int[] sp)
        {
            var pts = new List<PointF>();
            pts.Add(new PointF(X(XMin), Y(sp[0])));
            for (int i = 1; i < 6; i++)
            {
                float x = X(Thresh[i - 1]);
                pts.Add(new PointF(x, Y(sp[i - 1])));
                pts.Add(new PointF(x, Y(sp[i])));
            }
            pts.Add(new PointF(X(XMax), Y(sp[5])));
            return pts.ToArray();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            Theme.Box(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Card, Theme.Border, Theme.F(12));
            var p = Plot;
            Theme.Str(g, Label + " Fan Eğrisi", Theme.Font(11, true), Theme.Text, Theme.F(20), Theme.F(14));
            Theme.Str(g, "Noktaları yukarı/aşağı sürükle • ok tuşları ile ince ayar (Shift = 5)", Theme.Font(8.5f), Theme.Sub,
                new RectangleF(Width / 2f, Theme.F(16), Width / 2f - Theme.F(20), Theme.F(20)), StringAlignment.Far, StringAlignment.Center);

            // izgara
            using (var pen = new Pen(Theme.Border, 1) { DashStyle = DashStyle.Dot })
            {
                for (int v = 0; v <= MaxPct; v += 25)
                {
                    float y = Y(v);
                    g.DrawLine(pen, p.X, y, p.Right, y);
                    Theme.Str(g, v + "%", Theme.Font(8), v == 100 ? Theme.Sub : Theme.Dim, new RectangleF(0, y - Theme.F(9), p.X - Theme.F(10), Theme.F(18)), StringAlignment.Far, StringAlignment.Center);
                }
                for (int t = (int)XMin; t <= XMax; t += 10)
                {
                    float x = X(t);
                    g.DrawLine(pen, x, p.Y, x, p.Bottom);
                    Theme.Str(g, t + "°", Theme.Font(8), Theme.Dim, new RectangleF(x - Theme.F(20), p.Bottom + Theme.F(6), Theme.F(40), Theme.F(18)), StringAlignment.Center, StringAlignment.Near);
                }
            }
            // %100 ustu bolge
            using (var b = new SolidBrush(Theme.Alpha(Theme.Warn, 10))) g.FillRectangle(b, p.X, p.Y, p.Width, Y(100) - p.Y);
            Theme.Str(g, "aşırı hız bölgesi", Theme.Font(7.5f), Theme.Alpha(Theme.Warn, 150), p.Right - Theme.F(110), p.Y + Theme.F(4));
            Theme.Str(g, "Sıcaklık (°C)", Theme.Font(8.5f), Theme.Sub, new RectangleF(p.X, p.Bottom + Theme.F(24), p.Width, Theme.F(20)), StringAlignment.Center, StringAlignment.Center);

            // golge egri (diger fan)
            if (Ghost != null)
                using (var pen = new Pen(Theme.Alpha(GhostColor, 110), Theme.F(1.5f)) { DashStyle = DashStyle.Dash })
                    g.DrawLines(pen, StepPath(Ghost));

            // ana egri
            var sp = StepPath(Speeds);
            using (var path = new GraphicsPath())
            {
                path.AddLines(sp);
                path.AddLine(sp[sp.Length - 1], new PointF(p.Right, p.Bottom));
                path.AddLine(new PointF(p.Right, p.Bottom), new PointF(p.X, p.Bottom));
                path.CloseFigure();
                using (var b = new LinearGradientBrush(new RectangleF(p.X, p.Y - 1, p.Width, p.Height + 2), Theme.Alpha(LineColor, 80), Theme.Alpha(LineColor, 4), LinearGradientMode.Vertical))
                    g.FillPath(b, path);
            }
            using (var pen = new Pen(LineColor, Theme.F(2.5f)) { LineJoin = LineJoin.Round }) g.DrawLines(pen, sp);

            // anlik sicaklik isaretcisi
            if (LiveTemp > 0)
            {
                float lx = X(Math.Max(XMin, Math.Min(XMax, LiveTemp)));
                using (var pen = new Pen(Theme.Alpha(Color.White, 140), Theme.F(1.2f)) { DashStyle = DashStyle.Dash })
                    g.DrawLine(pen, lx, p.Y, lx, p.Bottom);
                string s = "Şu an " + LiveTemp + "°C" + (LivePct >= 0 ? "  •  %" + LivePct : "");
                var sz = g.MeasureString(s, Theme.Font(8, true));
                var br = new RectangleF(Math.Min(lx + Theme.F(6), p.Right - sz.Width - Theme.F(10)), p.Bottom - Theme.F(28), sz.Width + Theme.F(10), Theme.F(22));
                Theme.Box(g, br, Theme.CardHi, Theme.Border, Theme.F(6));
                Theme.Str(g, s, Theme.Font(8, true), Theme.Text, br, StringAlignment.Center, StringAlignment.Center);
            }

            // noktalar
            for (int i = 0; i < 6; i++)
            {
                var pt = Pt(i);
                bool act = i == sel || i == hov;
                float rr = act ? Theme.F(9) : Theme.F(7);
                if (i == sel)
                    using (var b = new SolidBrush(Theme.Alpha(LineColor, 60))) g.FillEllipse(b, pt.X - rr * 2, pt.Y - rr * 2, rr * 4, rr * 4);
                using (var b = new SolidBrush(Theme.Card)) g.FillEllipse(b, pt.X - rr, pt.Y - rr, rr * 2, rr * 2);
                using (var pen = new Pen(LineColor, Theme.F(3))) g.DrawEllipse(pen, pt.X - rr, pt.Y - rr, rr * 2, rr * 2);
                string lab = Speeds[i] == 0 ? "KAPALI" : "%" + Speeds[i];
                var lr = new RectangleF(pt.X - Theme.F(40), pt.Y - Theme.F(34), Theme.F(80), Theme.F(20));
                Theme.Str(g, lab, Theme.Font(act ? 9.5f : 8.5f, true), Speeds[i] == 0 ? Theme.Warn : (act ? Theme.Text : Theme.Sub), lr, StringAlignment.Center, StringAlignment.Center);
                string tl = i == 0 ? "<" + Thresh[0] + "°" : "≥" + Thresh[i - 1] + "°";
                Theme.Str(g, tl, Theme.Font(7.5f, true), act ? LineColor : Theme.Dim, new RectangleF(pt.X - Theme.F(30), p.Bottom - Theme.F(18) - (LiveTemp > 0 ? Theme.F(30) : 0), Theme.F(60), Theme.F(16)), StringAlignment.Center, StringAlignment.Center);
            }
        }
    }

    // Profil karti: kucuk egri onizleme + Uygula/Sil
    public class ProfileCard : DB
    {
        public Profile Profile;
        public bool Active;
        public event EventHandler ApplyClick, DeleteClick;
        RectangleF BtnApply { get { return new RectangleF(Width - Theme.F(200), Height - Theme.F(46), Theme.F(100), Theme.F(32)); } }
        RectangleF BtnDel { get { return new RectangleF(Width - Theme.F(92), Height - Theme.F(46), Theme.F(76), Theme.F(32)); } }
        Point mouse;
        public ProfileCard() { Cursor = Cursors.Hand; }
        protected override void OnMouseMove(MouseEventArgs e) { mouse = e.Location; Invalidate(); base.OnMouseMove(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (BtnApply.Contains(e.Location) && ApplyClick != null) ApplyClick(this, EventArgs.Empty);
            else if (BtnDel.Contains(e.Location) && DeleteClick != null) DeleteClick(this, EventArgs.Empty);
            base.OnMouseClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.HQ(g);
            Theme.Box(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), hover ? Theme.CardHi : Theme.Card, Active ? Theme.Accent : Theme.Border, Theme.F(12));
            Theme.Str(g, Profile.Name, Theme.Font(11.5f, true), Theme.Text, new RectangleF(Theme.F(18), Theme.F(12), Width - Theme.F(230), Theme.F(26)), StringAlignment.Near, StringAlignment.Center);
            Theme.Str(g, "CPU " + string.Join("·", Profile.Cpu), Theme.Font(8.5f), Theme.Cpu, Theme.F(18), Theme.F(42));
            Theme.Str(g, "GPU " + string.Join("·", Profile.Gpu), Theme.Font(8.5f), Theme.Gpu, Theme.F(18), Theme.F(62));
            var pr = new RectangleF(Width - Theme.F(200), Theme.F(14), Theme.F(184), Height - Theme.F(70));
            Mini(g, pr, Profile.Gpu, Theme.Gpu);
            Mini(g, pr, Profile.Cpu, Theme.Cpu);
            bool ha = BtnApply.Contains(mouse) && hover, hd = BtnDel.Contains(mouse) && hover;
            Theme.Box(g, BtnApply, ha ? ControlPaint.Light(Theme.Accent, 0.15f) : Theme.Accent, Theme.Accent, Theme.F(7));
            Theme.Str(g, "Uygula", Theme.Font(9.5f, true), Color.White, BtnApply, StringAlignment.Center, StringAlignment.Center);
            Theme.Box(g, BtnDel, hd ? Theme.Border : Theme.CardHi, Theme.Border, Theme.F(7));
            Theme.Str(g, "Sil", Theme.Font(9.5f, true), Theme.Sub, BtnDel, StringAlignment.Center, StringAlignment.Center);
        }
        static void Mini(Graphics g, RectangleF r, int[] sp, Color c)
        {
            var pts = new List<PointF>();
            float w = r.Width / 6f;
            for (int i = 0; i < 6; i++)
            {
                float y = r.Bottom - sp[i] / 150f * r.Height;
                pts.Add(new PointF(r.X + i * w, y));
                pts.Add(new PointF(r.X + (i + 1) * w, y));
            }
            using (var pen = new Pen(c, Theme.F(2))) g.DrawLines(pen, pts.ToArray());
        }
    }
}
