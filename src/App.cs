using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MediaConverter
{
    static class Native
    {
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")]
        public static extern bool ChangeWindowMessageFilter(uint msg, uint flag);
        [DllImport("shell32.dll")]
        public static extern void DragAcceptFiles(IntPtr hwnd, bool accept);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern uint DragQueryFile(IntPtr hDrop, uint iFile, System.Text.StringBuilder buf, uint cch);
        [DllImport("shell32.dll")]
        public static extern void DragFinish(IntPtr hDrop);
    }

    // ================================================================ theme
    static class UI
    {
        public static float Scale = 1f;
        public static int D(int v) { return (int)Math.Round(v * Scale); }
        public static float Df(float v) { return v * Scale; }

        public static bool Light;
        public static Color Base, Text, Muted, Ok, Bad, TitleA, TitleB;
        public static readonly Color Accent = Color.FromArgb(124, 92, 255);
        public static readonly Color Accent2 = Color.FromArgb(40, 196, 248);
        public static readonly Color Pink = Color.FromArgb(236, 72, 153);

        public static void ApplyTheme(bool light)
        {
            Light = light;
            if (light)
            {
                Base = Color.FromArgb(240, 243, 250);
                Text = Color.FromArgb(22, 26, 42);
                Muted = Color.FromArgb(104, 112, 135);
                Ok = Color.FromArgb(14, 170, 118);
                Bad = Color.FromArgb(218, 62, 62);
                TitleA = Color.FromArgb(24, 28, 48);
                TitleB = Color.FromArgb(104, 74, 235);
            }
            else
            {
                Base = Color.FromArgb(10, 12, 19);
                Text = Color.FromArgb(241, 243, 251);
                Muted = Color.FromArgb(142, 150, 175);
                Ok = Color.FromArgb(52, 211, 153);
                Bad = Color.FromArgb(250, 120, 120);
                TitleA = Color.White;
                TitleB = Color.FromArgb(190, 178, 255);
            }
        }

        // Subtle fill used on buttons, tracks and cards (light overlay in dark mode, soft tint in light mode).
        public static Color Fill(int a)
        {
            return Light ? Color.FromArgb(Math.Min(255, (int)(a * 0.5)), 30, 40, 90) : Color.FromArgb(a, 255, 255, 255);
        }
        // Thin lines and borders.
        public static Color Line(int a)
        {
            return Light ? Color.FromArgb(Math.Min(255, (int)(a * 1.1)), 30, 40, 90) : Color.FromArgb(a, 255, 255, 255);
        }
        // Backing of cards and rows: dark glass in dark mode, frosted white in light mode.
        public static Color Panel(int darkAlpha)
        {
            return Light ? Color.FromArgb(Math.Min(255, darkAlpha + 75), 255, 255, 255) : Color.FromArgb(darkAlpha, 20, 23, 34);
        }

        public static string FontName = "Segoe UI";
        public static Font FTitle, FSub, FBody, FBold, FSmall, FSmallBold, FBadge, FBtn, FPill, FCap;

        public static void InitFonts()
        {
            try
            {
                using (var fc = new InstalledFontCollection())
                    if (fc.Families.Any(f => f.Name == "Segoe UI Variable Display")) FontName = "Segoe UI Variable Display";
            }
            catch { }
            FTitle = new Font(FontName, 20f, FontStyle.Bold);
            FSub = new Font(FontName, 10f);
            FBody = new Font(FontName, 9.5f);
            FBold = new Font(FontName, 10.5f, FontStyle.Bold);
            FSmall = new Font(FontName, 8.5f);
            FSmallBold = new Font(FontName, 9f, FontStyle.Bold);
            FBadge = new Font(FontName, 8f, FontStyle.Bold);
            FBtn = new Font(FontName, 10.5f, FontStyle.Bold);
            FPill = new Font(FontName, 9f, FontStyle.Bold);
            FCap = new Font(FontName, 8f, FontStyle.Bold);
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2f;
            if (d > r.Height) d = r.Height;
            if (d > r.Width) d = r.Width;
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static LinearGradientBrush Grad(RectangleF r, Color a, Color b)
        {
            if (r.Width < 2) r.Width = 2;
            if (r.Height < 2) r.Height = 2;
            return new LinearGradientBrush(r, a, b, LinearGradientMode.ForwardDiagonal);
        }

        public static StringFormat Center()
        {
            var sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            sf.Trimming = StringTrimming.EllipsisCharacter;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            return sf;
        }

        public static StringFormat Ellipsis()
        {
            var sf = new StringFormat();
            sf.Trimming = StringTrimming.EllipsisCharacter;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            return sf;
        }

        public static void Glow(Graphics g, float cx, float cy, float rx, float ry, Color c, int alpha)
        {
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
                using (var pb = new PathGradientBrush(gp))
                {
                    pb.CenterColor = Color.FromArgb(alpha, c);
                    pb.SurroundColors = new[] { Color.FromArgb(0, c) };
                    g.FillPath(pb, gp);
                }
            }
        }

        public static void PlayTriangle(Graphics g, RectangleF box, Brush br)
        {
            float w = box.Width, h = box.Height;
            g.FillPolygon(br, new PointF[] {
                new PointF(box.X + w * 0.36f, box.Y + h * 0.25f),
                new PointF(box.X + w * 0.36f, box.Y + h * 0.75f),
                new PointF(box.X + w * 0.78f, box.Y + h * 0.5f) });
        }

        public static string Size(long b)
        {
            if (b < 1024) return b + " B";
            if (b < 1024 * 1024) return (b / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " KB";
            if (b < 1024L * 1024 * 1024) return (b / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
            return (b / 1073741824.0).ToString("0.##", CultureInfo.InvariantCulture) + " GB";
        }
    }

    // ================================================================ controls
    class Flat : Control
    {
        public Flat()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        // Classic shell drop (WM_DROPFILES): still works when the app runs as administrator.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x233) { MainForm.ShellDrop(m.WParam); return; }
            base.WndProc(ref m);
        }

        protected bool Hover, Down;
        protected float HoverT;          // 0..1, eased
        float target;
        System.Windows.Forms.Timer anim;

        protected void Animate(float to)
        {
            target = to;
            if (anim == null)
            {
                anim = new System.Windows.Forms.Timer();
                anim.Interval = 15;
                anim.Tick += delegate
                {
                    float d = target - HoverT;
                    if (Math.Abs(d) < 0.02f) { HoverT = target; anim.Stop(); }
                    else HoverT += d * 0.28f;
                    Invalidate();
                };
            }
            anim.Start();
        }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Animate(1); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Down = false; Animate(0); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void Dispose(bool disposing)
        {
            if (disposing && anim != null) anim.Dispose();
            base.Dispose(disposing);
        }
    }

    class Btn : Flat
    {
        public bool Primary;
        public int GlowPad { get { return Primary ? UI.D(9) : 0; } }

        // Sets the visible rectangle; the control itself is a little larger to leave room for the glow.
        public void Place(int x, int y, int w, int h)
        {
            int p = GlowPad;
            SetBounds(x - p, y - p, w + p * 2, h + p * 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; UI.Smooth(g);
            int p = GlowPad;
            var r = new RectangleF(p + 0.5f, p + 0.5f, Width - p * 2 - 1.5f, Height - p * 2 - 1.5f);
            if (r.Width < 4 || r.Height < 4) return;
            float rad = UI.D(13);

            if (Primary && Enabled)
            {
                Color gc = UI.Mix(UI.Accent, UI.Accent2, 0.5f);
                for (int i = p; i >= 1; i--)
                {
                    var gr = RectangleF.Inflate(r, i, i);
                    int a = (int)((5 + 20 * HoverT) * (1.0 - (double)i / (p + 1)) + (Down ? 0 : 0));
                    if (a < 1) continue;
                    using (var path = UI.Round(gr, rad + i))
                    using (var br = new SolidBrush(Color.FromArgb(a, gc)))
                        g.FillPath(br, path);
                }
            }

            using (var path = UI.Round(r, rad))
            {
                if (!Enabled)
                {
                    using (var br = new SolidBrush(UI.Fill(14))) g.FillPath(br, path);
                }
                else if (Primary)
                {
                    Color a = UI.Mix(UI.Accent, Color.White, 0.18f * HoverT);
                    Color b = UI.Mix(UI.Accent2, Color.White, 0.18f * HoverT);
                    if (Down) { a = UI.Mix(a, Color.Black, 0.2f); b = UI.Mix(b, Color.Black, 0.2f); }
                    using (var br = UI.Grad(r, a, b)) g.FillPath(br, path);
                    // gloss
                    var top = new RectangleF(r.X, r.Y, r.Width, r.Height / 2f);
                    var old = g.Clip;
                    g.SetClip(top);
                    using (var br = new LinearGradientBrush(top, Color.FromArgb(46, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    using (var gp = UI.Round(r, rad))
                        g.FillPath(br, gp);
                    g.Clip = old;
                }
                else
                {
                    using (var br = new SolidBrush(UI.Fill((int)(20 + 26 * HoverT)))) g.FillPath(br, path);
                    using (var pen = new Pen(UI.Line((int)(34 + 30 * HoverT)))) g.DrawPath(pen, path);
                }
            }
            using (var sf = UI.Center())
            using (var br = new SolidBrush(Enabled ? UI.Text : UI.Muted))
                g.DrawString(Text, UI.FBtn, br, new RectangleF(p, p, Width - p * 2, Height - p * 2), sf);
        }
    }

    class Pill : Flat
    {
        public bool Selected;
        public string Tag2;
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; UI.Smooth(g);
            if (Width < 4 || Height < 4) return;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = UI.Round(r, Height / 2f))
            {
                if (Selected)
                {
                    using (var br = UI.Grad(r, UI.Accent, UI.Accent2)) g.FillPath(br, path);
                    var top = new RectangleF(r.X, r.Y, r.Width, r.Height / 2f);
                    var old = g.Clip;
                    g.SetClip(top);
                    using (var br = new LinearGradientBrush(top, Color.FromArgb(50, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                        g.FillPath(br, path);
                    g.Clip = old;
                }
                else
                {
                    using (var br = new SolidBrush(UI.Fill((int)(16 + 28 * HoverT)))) g.FillPath(br, path);
                    using (var pen = new Pen(UI.Line((int)(30 + 30 * HoverT)))) g.DrawPath(pen, path);
                }
            }
            using (var sf = UI.Center())
            using (var br = new SolidBrush(Selected ? Color.White : UI.Mix(UI.Muted, UI.Text, 0.4f + 0.6f * HoverT)))
                g.DrawString(Text, UI.FPill, br, new RectangleF(0, 0, Width, Height), sf);
        }
    }

    class Toggle : Flat
    {
        bool on;
        float pos;
        System.Windows.Forms.Timer t2;
        public event EventHandler CheckedChanged;
        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                if (t2 == null)
                {
                    t2 = new System.Windows.Forms.Timer(); t2.Interval = 15;
                    t2.Tick += delegate
                    {
                        float tg = on ? 1f : 0f;
                        float d = tg - pos;
                        if (Math.Abs(d) < 0.03f) { pos = tg; t2.Stop(); } else pos += d * 0.3f;
                        Invalidate();
                    };
                }
                t2.Start();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }
        public void SetInitial(bool v) { on = v; pos = v ? 1f : 0f; }
        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; UI.Smooth(g);
            int tw = UI.D(42), th = UI.D(24);
            var track = new RectangleF(0.5f, (Height - th) / 2f, tw - 1, th);
            using (var path = UI.Round(track, th / 2f))
            {
                using (var br = new SolidBrush(UI.Fill(24))) g.FillPath(br, path);
                if (pos > 0.01f)
                    using (var br = UI.Grad(track, Color.FromArgb((int)(255 * pos), UI.Accent), Color.FromArgb((int)(255 * pos), UI.Accent2)))
                        g.FillPath(br, path);
                using (var pen = new Pen(UI.Line((int)(40 * (1 - pos))))) g.DrawPath(pen, path);
            }
            float k = th - UI.D(8);
            float kx = track.X + UI.D(4) + (track.Width - k - UI.D(8)) * pos;
            using (var br = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillEllipse(br, kx, track.Y + (th - k) / 2f + 1, k, k);
            using (var br = new SolidBrush(UI.Mix(UI.Muted, Color.White, pos))) g.FillEllipse(br, kx, track.Y + (th - k) / 2f, k, k);
            using (var sf = UI.Ellipsis())
            using (var br = new SolidBrush(UI.Mix(UI.Muted, UI.Text, 0.55f + 0.45f * Math.Max(pos, HoverT))))
            {
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(Text, UI.FBody, br, new RectangleF(tw + UI.D(12), 0, Width - tw - UI.D(12), Height), sf);
            }
        }
    }

    // Sun / moon button that switches between the light and dark theme.
    class ThemeBtn : Flat
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; UI.Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = UI.Round(r, Height / 2f))
            {
                using (var br = new SolidBrush(UI.Light ? UI.Panel(120) : UI.Fill((int)(20 + 26 * HoverT)))) g.FillPath(br, path);
                using (var pen = new Pen(UI.Line((int)(34 + 30 * HoverT)))) g.DrawPath(pen, path);
            }
            float cx = Width / 2f, cy = Height / 2f, s = Math.Min(Width, Height) * 0.17f;
            Color ic = UI.Light ? Color.FromArgb(124, 92, 255) : Color.FromArgb(250, 204, 21);
            if (UI.Light)
            {
                // moon (click to go dark)
                using (var gp = new GraphicsPath())
                {
                    gp.AddEllipse(cx - s * 1.2f, cy - s * 1.2f, s * 2.4f, s * 2.4f);
                    using (var cut = new GraphicsPath())
                    {
                        cut.AddEllipse(cx - s * 0.2f, cy - s * 1.6f, s * 2.2f, s * 2.2f);
                        using (var reg = new Region(gp))
                        {
                            reg.Exclude(cut);
                            using (var br = new SolidBrush(ic)) g.FillRegion(br, reg);
                        }
                    }
                }
            }
            else
            {
                // sun (click to go light)
                using (var br = new SolidBrush(ic)) g.FillEllipse(br, cx - s, cy - s, s * 2, s * 2);
                using (var pen = new Pen(ic, UI.Df(1.8f)))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.DrawLine(pen, cx + (float)Math.Cos(a) * s * 1.55f, cy + (float)Math.Sin(a) * s * 1.55f,
                                        cx + (float)Math.Cos(a) * s * 2.05f, cy + (float)Math.Sin(a) * s * 2.05f);
                    }
                }
            }
        }
    }

    // Two-option switch with a sliding highlight.
    class Segment : Flat
    {
        string[] opts;
        int idx;
        float pos;
        System.Windows.Forms.Timer t2;
        public event EventHandler IndexChanged;
        public Segment(string[] options)
        {
            opts = options;
            t2 = new System.Windows.Forms.Timer(); t2.Interval = 15;
            t2.Tick += delegate
            {
                float d = idx - pos;
                if (Math.Abs(d) < 0.02f) { pos = idx; t2.Stop(); } else pos += d * 0.3f;
                Invalidate();
            };
        }
        public int Index
        {
            get { return idx; }
            set { if (idx != value) { idx = value; t2.Start(); if (IndexChanged != null) IndexChanged(this, EventArgs.Empty); } }
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = (int)(e.X / (Width / (float)opts.Length));
            if (i >= 0 && i < opts.Length) Index = i;
            base.OnMouseClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; UI.Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = UI.Round(r, Height / 2f))
            {
                using (var br = new SolidBrush(UI.Light ? UI.Panel(120) : UI.Fill(18))) g.FillPath(br, path);
                using (var pen = new Pen(UI.Line(34))) g.DrawPath(pen, path);
            }
            float sw = (Width - 6) / (float)opts.Length;
            var knob = new RectangleF(3 + sw * pos, 3, sw, Height - 6);
            using (var path = UI.Round(knob, knob.Height / 2f))
            using (var br = UI.Grad(knob, UI.Accent, UI.Accent2))
                g.FillPath(br, path);
            using (var sf = UI.Center())
            for (int i = 0; i < opts.Length; i++)
            {
                float sel = Math.Max(0f, 1f - Math.Abs(pos - i));
                using (var br = new SolidBrush(UI.Mix(UI.Muted, Color.White, sel)))
                    g.DrawString(opts[i], UI.FPill, br, new RectangleF(3 + sw * i, 0, sw, Height), sf);
            }
        }
    }

    class Header : Flat
    {
        public Header() { Cursor = Cursors.Default; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; UI.Smooth(g);
            float s = UI.D(48);
            var logo = new RectangleF(2, (Height - s) / 2f, s, s);
            using (var path = UI.Round(logo, UI.D(14)))
            using (var br = UI.Grad(logo, UI.Accent, UI.Accent2))
                g.FillPath(br, path);
            UI.PlayTriangle(g, logo, Brushes.White);
            float tx = logo.Right + UI.D(16);
            var tr = new RectangleF(tx, UI.D(2), Width - tx, UI.D(34));
            using (var br = new LinearGradientBrush(new RectangleF(tx, tr.Y, UI.D(260), tr.Height), UI.TitleA, UI.TitleB, 0f))
                g.DrawString("Media Converter", UI.FTitle, br, tr);
            using (var br = new SolidBrush(UI.Muted))
                g.DrawString("Convert video and audio in batches. Everything stays on your PC.", UI.FSub, br, new RectangleF(tx + 1, UI.D(36), Width - tx, UI.D(22)));
        }
    }

    class DropZone : Flat
    {
        bool over;
        public event Action<string[]> FilesDropped;
        public DropZone() { AllowDrop = true; }
        protected override void OnDragEnter(DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effect = DragDropEffects.Copy; over = true; Animate(1); }
            base.OnDragEnter(e);
        }
        protected override void OnDragLeave(EventArgs e) { over = false; Animate(Hover ? 1 : 0); base.OnDragLeave(e); }
        protected override void OnDragDrop(DragEventArgs e)
        {
            over = false; Animate(0);
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && FilesDropped != null) FilesDropped(files);
            base.OnDragDrop(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; UI.Smooth(g);
            if (Width < 10 || Height < 10) return;
            float t = HoverT;
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            using (var path = UI.Round(r, UI.D(20)))
            {
                using (var br = new SolidBrush(UI.Mix(UI.Fill(14), Color.FromArgb(50, UI.Accent), t))) g.FillPath(br, path);
                using (var gb = UI.Grad(r, Color.FromArgb((int)(60 + 195 * t), UI.Accent), Color.FromArgb((int)(60 + 195 * t), UI.Accent2)))
                using (var pen = new Pen(gb, 1.6f))
                {
                    pen.DashStyle = DashStyle.Dash;
                    g.DrawPath(pen, path);
                }
            }
            float d = UI.D(46);
            float cx = Width / 2f, top = UI.D(17);
            var circle = new RectangleF(cx - d / 2, top, d, d);
            float cy = top + d / 2f;
            for (int i = 3; i >= 1; i--)
            {
                float rr = d / 2 + i * UI.Df(6) * (0.4f + t);
                using (var br = new SolidBrush(Color.FromArgb((int)((10 + 28 * t) / i), UI.Accent2)))
                    g.FillEllipse(br, cx - rr, cy - rr, rr * 2, rr * 2);
            }
            using (var br = UI.Grad(circle, UI.Accent, UI.Accent2)) g.FillEllipse(br, circle);
            using (var pen = new Pen(Color.White, UI.Df(3)))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                float s = d * 0.2f, bob = -t * UI.Df(1.5f);
                g.DrawLine(pen, cx, cy - s - 1 + bob, cx, cy + s + bob);
                g.DrawLines(pen, new PointF[] { new PointF(cx - s, cy + bob), new PointF(cx, cy + s + bob), new PointF(cx + s, cy + bob) });
            }
            using (var sf = UI.Center())
            {
                using (var br = new SolidBrush(UI.Text))
                    g.DrawString(over ? "Release to add" : "Drop files or folders here", UI.FBold, br, new RectangleF(0, top + d + UI.D(10), Width, UI.D(22)), sf);
                using (var br = new SolidBrush(UI.Muted))
                    g.DrawString("or click to browse  -  video, audio and photos (HEIC, RAW, JPG, PNG, WEBP)", UI.FSmall, br, new RectangleF(0, top + d + UI.D(32), Width, UI.D(20)), sf);
            }
        }
    }

    // Translucent panel that lets the window background show through.
    class Card : Panel
    {
        public int SepY;
        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x233) { MainForm.ShellDrop(m.WParam); return; }
            base.WndProc(ref m);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; UI.Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            using (var path = UI.Round(r, UI.D(20)))
            {
                using (var br = new SolidBrush(UI.Panel(150))) g.FillPath(br, path);
                using (var br = new SolidBrush(UI.Fill(10))) g.FillPath(br, path);
                using (var pen = new Pen(UI.Line(34))) g.DrawPath(pen, path);
            }
            if (SepY > 0)
                using (var pen = new Pen(UI.Line(24)))
                    g.DrawLine(pen, UI.D(22), SepY, Width - UI.D(22), SepY);
        }
    }

    class JobList : Flat
    {
        public List<Job> Items = new List<Job>();
        public event Action<Job> RemoveClicked;
        public event Action<Job> OpenClicked;
        int offset, hoverIdx = -1;
        bool dragThumb; int dragStartY, dragStartOffset;
        float phase;
        System.Windows.Forms.Timer tick;

        public JobList()
        {
            Cursor = Cursors.Default;
            tick = new System.Windows.Forms.Timer();
            tick.Interval = 30;
            tick.Tick += delegate
            {
                bool busy = false;
                foreach (var j in Items)
                {
                    double tg = j.State == JobState.Done ? 1.0 : (j.State == JobState.Running && j.Progress >= 0 ? j.Progress : 0.0);
                    double d = tg - j.Shown;
                    if (Math.Abs(d) > 0.001) { j.Shown += d * 0.22; busy = true; } else j.Shown = tg;
                    if (j.State == JobState.Running) busy = true;
                }
                phase += 0.035f; if (phase > 10) phase = 0;
                Invalidate();
                if (!busy) tick.Stop();
            };
        }

        public void Kick() { if (!tick.Enabled) tick.Start(); }

        int RowH { get { return UI.D(66); } }
        int Total { get { return Items.Count * RowH; } }
        int MaxOffset { get { return Math.Max(0, Total - Height); } }

        public void Changed()
        {
            if (offset > MaxOffset) offset = MaxOffset;
            Kick();
            Invalidate();
        }

        RectangleF Thumb()
        {
            if (Total <= Height) return RectangleF.Empty;
            float h = Math.Max(UI.D(32), (float)Height * Height / Total);
            float y = MaxOffset == 0 ? 0 : (Height - h) * offset / MaxOffset;
            return new RectangleF(Width - UI.D(8), y, UI.D(6), h);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            offset = Math.Max(0, Math.Min(MaxOffset, offset - e.Delta / 120 * RowH));
            Invalidate();
            base.OnMouseWheel(e);
        }

        int IndexAt(Point p)
        {
            int i = (p.Y + offset) / RowH;
            return (p.Y >= 0 && i >= 0 && i < Items.Count) ? i : -1;
        }

        Rectangle CloseRect(int i)
        {
            int y = i * RowH - offset;
            return new Rectangle(Width - UI.D(12) - UI.D(44), y, UI.D(44), RowH);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragThumb)
            {
                float h = Thumb().Height;
                float room = Height - h;
                if (room > 0) offset = Math.Max(0, Math.Min(MaxOffset, dragStartOffset + (int)((e.Y - dragStartY) * (float)MaxOffset / room)));
                Invalidate();
                return;
            }
            int i = IndexAt(e.Location);
            if (i != hoverIdx) { hoverIdx = i; Invalidate(); }
            bool onX = i >= 0 && Items[i].State != JobState.Running && CloseRect(i).Contains(e.Location);
            bool openable = i >= 0 && Items[i].State == JobState.Done && Items[i].Output != null;
            Cursor = (onX || openable) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            var t = Thumb();
            if (!t.IsEmpty && e.X >= Width - UI.D(14)) { dragThumb = true; dragStartY = e.Y; dragStartOffset = offset; }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) { dragThumb = false; base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { hoverIdx = -1; Cursor = Cursors.Default; base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = IndexAt(e.Location);
            if (i >= 0)
            {
                var j = Items[i];
                if (j.State != JobState.Running && CloseRect(i).Contains(e.Location)) { if (RemoveClicked != null) RemoveClicked(j); }
                else if (j.State == JobState.Done && j.Output != null && OpenClicked != null) OpenClicked(j);
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; UI.Smooth(g);
            if (Items.Count == 0)
            {
                var r = new RectangleF(1, 1, Width - 3, Height - 3);
                using (var path = UI.Round(r, UI.D(20)))
                {
                    using (var br = new SolidBrush(UI.Fill(7))) g.FillPath(br, path);
                    using (var pen = new Pen(UI.Line(24))) g.DrawPath(pen, path);
                }
                float s = UI.D(34);
                var ic = new RectangleF(Width / 2f - s / 2, Height / 2f - s - UI.D(2), s, s);
                using (var path = UI.Round(ic, UI.D(10)))
                using (var pen = new Pen(UI.Line(60), 1.6f)) g.DrawPath(pen, path);
                using (var br = new SolidBrush(UI.Line(60))) UI.PlayTriangle(g, ic, br);
                using (var sf = UI.Center())
                using (var br = new SolidBrush(UI.Muted))
                    g.DrawString("Your files will appear here", UI.FBody, br, new RectangleF(0, Height / 2f + UI.D(6), Width, UI.D(24)), sf);
                return;
            }
            int first = Math.Max(0, offset / RowH);
            for (int i = first; i < Items.Count; i++)
            {
                int y = i * RowH - offset;
                if (y > Height) break;
                PaintRow(g, Items[i], new Rectangle(0, y, Width - UI.D(12), RowH), i == hoverIdx);
            }
            var t = Thumb();
            if (!t.IsEmpty)
                using (var path = UI.Round(t, t.Width / 2))
                using (var br = new SolidBrush(UI.Fill(50)))
                    g.FillPath(br, path);
        }

        void PaintRow(Graphics g, Job j, Rectangle row, bool hover)
        {
            var card = new RectangleF(row.X + 0.5f, row.Y + UI.D(3), row.Width - 1, row.Height - UI.D(6));
            using (var path = UI.Round(card, UI.D(14)))
            {
                using (var br = new SolidBrush(UI.Panel(hover ? 150 : 120))) g.FillPath(br, path);
                using (var br = new SolidBrush(UI.Fill(hover ? 20 : 11))) g.FillPath(br, path);
                using (var pen = new Pen(UI.Line(hover ? 44 : 28))) g.DrawPath(pen, path);
            }

            Color tint = j.IsImage ? UI.Pink : (j.IsAudio ? UI.Accent2 : UI.Accent);
            float bs = UI.D(42);
            var b = new RectangleF(card.X + UI.D(12), card.Y + (card.Height - bs) / 2f, bs, bs);
            using (var path = UI.Round(b, UI.D(12)))
            {
                using (var br = new SolidBrush(Color.FromArgb(50, tint))) g.FillPath(br, path);
                using (var pen = new Pen(Color.FromArgb(70, tint))) g.DrawPath(pen, path);
            }
            using (var sf = UI.Center())
            using (var br = new SolidBrush(UI.Mix(tint, UI.Light ? Color.Black : Color.White, 0.3f)))
                g.DrawString(j.Ext.Length > 4 ? j.Ext.Substring(0, 4) : j.Ext, UI.FBadge, br, b, sf);

            string st; Color sc;
            switch (j.State)
            {
                case JobState.Running: st = j.Progress >= 0 ? ((int)(j.Progress * 100)) + "%" : "Working"; sc = UI.Accent2; break;
                case JobState.Done:
                    if (hover && j.Output != null) { st = "Show in folder"; sc = UI.Accent2; } else { st = "Done"; sc = UI.Ok; }
                    break;
                case JobState.Failed: st = "Failed"; sc = UI.Bad; break;
                case JobState.Canceled: st = "Canceled"; sc = UI.Muted; break;
                default: st = "Waiting"; sc = UI.Muted; break;
            }
            float rightEdge = card.Right - UI.D(40);
            var stSize = g.MeasureString(st, UI.FSmallBold);
            using (var br = new SolidBrush(sc))
                g.DrawString(st, UI.FSmallBold, br, rightEdge - stSize.Width, card.Y + UI.D(9));

            float tx = b.Right + UI.D(14);
            float tw = Math.Max(10, rightEdge - stSize.Width - UI.D(12) - tx);
            using (var sf = UI.Ellipsis())
            {
                using (var br = new SolidBrush(UI.Text))
                    g.DrawString(j.Name, UI.FSmallBold, br, new RectangleF(tx, card.Y + UI.D(8), tw, UI.D(20)), sf);
                string sub = j.State == JobState.Waiting ? j.Folder : j.Message;
                using (var br = new SolidBrush(j.State == JobState.Failed ? UI.Bad : UI.Muted))
                    g.DrawString(sub ?? "", UI.FSmall, br, new RectangleF(tx, card.Y + UI.D(27), rightEdge - tx, UI.D(16)), sf);
            }

            bool indeterminate = j.State == JobState.Running && j.Progress < 0;
            if (j.State == JobState.Running || j.State == JobState.Done)
            {
                float bw = card.Right - UI.D(18) - tx, bh = UI.D(5), by = card.Bottom - UI.D(12);
                var track = new RectangleF(tx, by, bw, bh);
                using (var path = UI.Round(track, bh / 2))
                using (var br = new SolidBrush(UI.Fill(18)))
                    g.FillPath(br, path);
                if (indeterminate)
                {
                    float segW = bw * 0.28f;
                    float x = tx + ((phase * 0.6f) % 1.3f - 0.15f) * (bw);
                    var seg = new RectangleF(Math.Max(tx, x), by, Math.Min(segW, tx + bw - Math.Max(tx, x)), bh);
                    if (seg.Width > 2)
                        using (var path = UI.Round(seg, bh / 2))
                        using (var br = UI.Grad(seg, UI.Accent, UI.Accent2))
                            g.FillPath(br, path);
                }
                else if (j.Shown > 0.004)
                {
                    var fill = new RectangleF(tx, by, (float)(bw * Math.Min(1.0, j.Shown)), bh);
                    using (var path = UI.Round(fill, bh / 2))
                    {
                        if (j.State == JobState.Done)
                            using (var br = new SolidBrush(UI.Ok)) g.FillPath(br, path);
                        else
                        {
                            using (var br = UI.Grad(track, UI.Accent, UI.Accent2)) g.FillPath(br, path);
                            // shimmer
                            var old = g.Clip;
                            g.SetClip(path, CombineMode.Intersect);
                            float sw = UI.D(70);
                            float sx = fill.X + ((phase * 0.9f) % 1.6f - 0.3f) * (fill.Width + sw) - sw / 2;
                            var sr = new RectangleF(sx, by, sw, bh);
                            using (var br = new LinearGradientBrush(sr, Color.FromArgb(0, 255, 255, 255), Color.FromArgb(130, 255, 255, 255), LinearGradientMode.Horizontal))
                            {
                                var blend = new ColorBlend(3);
                                blend.Colors = new[] { Color.FromArgb(0, 255, 255, 255), Color.FromArgb(120, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) };
                                blend.Positions = new[] { 0f, 0.5f, 1f };
                                br.InterpolationColors = blend;
                                g.FillRectangle(br, sr);
                            }
                            g.Clip = old;
                        }
                    }
                }
            }

            if (j.State != JobState.Running)
            {
                float cx = card.Right - UI.D(22), cy = card.Y + card.Height / 2f, s = UI.D(4);
                using (var pen = new Pen(hover ? UI.Text : UI.Muted, 1.8f))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
                    g.DrawLine(pen, cx - s, cy + s, cx + s, cy - s);
                }
            }
        }
    }

    // ================================================================ main window
    class MainForm : Form
    {
        string ffmpeg;
        Header header;
        Label lblVideo, lblAudio, lblStatus, lblOut;
        Btn btnAddFolder, btnClear, btnGo, btnOutFolder;
        ThemeBtn btnTheme;
        DropZone drop;
        JobList list;
        Card card;
        Toggle tglSame, tglDelete;
        Segment seg;
        Label lblHint;
        List<Pill> pills = new List<Pill>();
        List<Pill> resPills = new List<Pill>();
        List<Pill> qualPills = new List<Pill>();
        static readonly string[] ResLabels = { "Original", "1080p", "720p", "480p", "360p" };
        static readonly int[] ResHeights = { 0, 1080, 720, 480, 360 };
        static readonly string[] QualLabels = { "Light", "Balanced", "Strong", "Maximum" };
        static readonly int[] QualCrf = { 23, 26, 29, 32 };
        static readonly int[] QualAudio = { 128, 128, 112, 96 };
        static readonly string[] QualHints = {
            "Best quality, smaller savings",
            "Good quality, big savings",
            "Some quality loss, much smaller",
            "Smallest file, visible quality loss" };
        bool compress, images;
        int mode;                       // 0 = convert audio/video, 1 = compress MP4, 2 = images
        int resIdx = 2, qualIdx = 1;
        List<Pill> imgFmtPills = new List<Pill>();
        List<Pill> sizePills = new List<Pill>();
        List<Pill> imgQualPills = new List<Pill>();
        Label lblThird;
        static readonly string[] ImgFmtLabels = { "JPG", "PNG", "WEBP", "TIFF", "BMP" };
        static readonly string[] ImgFmtKeys = { "jpg", "png", "webp", "tiff", "bmp" };
        static readonly string[] SizeLabels = { "Original", "3840 px", "2560 px", "1920 px", "1280 px", "800 px" };
        static readonly int[] SizeVals = { 0, 3840, 2560, 1920, 1280, 800 };
        static readonly string[] ImgQualLabels = { "High", "Good", "Small" };
        static readonly int[] ImgQualVals = { 92, 82, 65 };
        int imgFmtIdx = 0, sizeIdx = 0, imgQualIdx = 0;
        string selected = "mp4";
        string outFolder = "";
        volatile bool running, cancel;
        Process current;
        Thread worker;
        Bitmap bgCache;

        public MainForm()
        {
            Text = "Media Converter";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = UI.Base;
            ForeColor = UI.Text;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(UI.D(900), UI.D(860));
            MinimumSize = new Size(UI.D(820), UI.D(820));
            AllowDrop = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            header = new Header();
            Controls.Add(header);

            btnAddFolder = new Btn { Text = "Add folder" };
            btnAddFolder.Click += (s, e) => AddFolderDialog();
            Controls.Add(btnAddFolder);

            btnTheme = new ThemeBtn();
            btnTheme.Click += (s, e) => SetTheme(!UI.Light);
            Controls.Add(btnTheme);

            drop = new DropZone();
            drop.FilesDropped += AddPaths;
            drop.Click += (s, e) => AddFilesDialog();
            Controls.Add(drop);

            list = new JobList();
            list.AllowDrop = true;
            list.DragEnter += OnDragEnterFiles;
            list.DragDrop += OnDragDropFiles;
            list.RemoveClicked += j => { list.Items.Remove(j); list.Changed(); UpdateStatus(); };
            list.OpenClicked += j =>
            {
                try { Process.Start("explorer.exe", "/select,\"" + j.Output + "\""); } catch { }
            };
            Controls.Add(list);

            card = new Card();
            Controls.Add(card);

            lblVideo = MakeLabel("VIDEO", UI.FCap, UI.Muted); card.Controls.Add(lblVideo);
            lblAudio = MakeLabel("AUDIO", UI.FCap, UI.Muted); card.Controls.Add(lblAudio);
            foreach (var f in Engine.VideoFormats.Concat(Engine.AudioFormats))
            {
                var p = new Pill { Text = f.ToUpperInvariant(), Tag2 = f, Selected = f == selected };
                p.Click += (s, e) => { selected = ((Pill)s).Tag2; foreach (var q in pills) { q.Selected = q.Tag2 == selected; q.Invalidate(); } };
                pills.Add(p); card.Controls.Add(p);
            }

            seg = new Segment(new[] { "Convert", "Compress MP4", "Images" });
            seg.IndexChanged += (s, e) => SetMode(seg.Index);
            card.Controls.Add(seg);
            MakePills(ImgFmtLabels, imgFmtIdx, imgFmtPills, i => imgFmtIdx = i);
            MakePills(SizeLabels, sizeIdx, sizePills, i => sizeIdx = i);
            MakePills(ImgQualLabels, imgQualIdx, imgQualPills, i => imgQualIdx = i);
            lblThird = MakeLabel("QUALITY", UI.FCap, UI.Muted);
            card.Controls.Add(lblThird);
            MakePills(ResLabels, resIdx, resPills, i => resIdx = i);
            MakePills(QualLabels, qualIdx, qualPills, i => { qualIdx = i; lblHint.Text = QualHints[i]; });
            lblHint = MakeLabel(QualHints[qualIdx], UI.FSmall, UI.Muted);
            card.Controls.Add(lblHint);

            tglSame = new Toggle { Text = "Save next to the original files" };
            tglSame.SetInitial(true);
            tglSame.CheckedChanged += (s, e) => { UpdateFolderVisibility(); };
            card.Controls.Add(tglSame);
            tglDelete = new Toggle { Text = "Delete the original after a successful conversion" };
            card.Controls.Add(tglDelete);

            lblOut = MakeLabel("No folder chosen", UI.FSmall, UI.Muted);
            lblOut.TextAlign = ContentAlignment.MiddleRight;
            lblOut.AutoEllipsis = true;
            card.Controls.Add(lblOut);
            btnOutFolder = new Btn { Text = "Choose folder" };
            btnOutFolder.Click += (s, e) => ChooseOutFolder();
            card.Controls.Add(btnOutFolder);

            lblStatus = MakeLabel("", UI.FBody, UI.Muted);
            card.Controls.Add(lblStatus);

            btnClear = new Btn { Text = "Clear" };
            btnClear.Click += (s, e) => { if (!running) { list.Items.Clear(); list.Changed(); UpdateStatus(); } };
            card.Controls.Add(btnClear);
            btnGo = new Btn { Text = "Convert", Primary = true };
            btnGo.Click += (s, e) => GoClicked();
            card.Controls.Add(btnGo);

            DragEnter += OnDragEnterFiles;
            DragDrop += OnDragDropFiles;

            ffmpeg = Engine.FindFfmpeg();
            UpdateFolderVisibility();
            SetMode(0);
            UpdateStatus();
            Resize += (s, e) => { DoLayout(); Invalidate(true); };
            DoLayout();
            instance = this;
            Load += (s, e) =>
            {
                EnableShellDrop(this);
                if (ffmpeg == null)
                {
                    btnGo.Enabled = false;
                    MessageBox.Show(this,
                        "ffmpeg was not found, so files cannot be converted.\n\nInstall it with this command in a terminal:\n\nwinget install Gyan.FFmpeg\n\nThen open this program again.",
                        "ffmpeg missing", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
        }

        void MakePills(string[] labels, int sel, List<Pill> store, Action<int> pick)
        {
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var p = new Pill { Text = labels[i], Selected = i == sel };
                p.Click += (s, e) =>
                {
                    pick(idx);
                    for (int k = 0; k < store.Count; k++) { store[k].Selected = k == idx; store[k].Invalidate(); }
                };
                store.Add(p);
                card.Controls.Add(p);
            }
        }

        string GoText() { return mode == 1 ? "Compress" : (mode == 2 ? "Convert images" : "Convert"); }

        void SetMode(int m)
        {
            mode = m; compress = m == 1; images = m == 2;
            lblVideo.Text = images ? "FORMAT" : (compress ? "RESOLUTION" : "VIDEO");
            lblAudio.Text = images ? "MAX SIZE" : (compress ? "QUALITY" : "AUDIO");
            lblThird.Visible = images;
            lblHint.Visible = m != 0;
            lblHint.Text = images ? "Quality applies to JPG and WEBP" : QualHints[qualIdx];
            foreach (var p in pills) p.Visible = m == 0;
            foreach (var p in resPills) p.Visible = m == 1;
            foreach (var p in qualPills) p.Visible = m == 1;
            foreach (var p in imgFmtPills) p.Visible = m == 2;
            foreach (var p in sizePills) p.Visible = m == 2;
            foreach (var p in imgQualPills) p.Visible = m == 2;
            if (!running) btnGo.Text = GoText();
            btnGo.Invalidate();
            DoLayout();
        }

        Label MakeLabel(string text, Font f, Color c)
        {
            var l = new Label();
            l.Text = text; l.Font = f; l.ForeColor = c; l.BackColor = Color.Transparent;
            l.AutoSize = false; l.UseCompatibleTextRendering = false;
            return l;
        }

        static MainForm instance;

        // Called from any window of the app when the shell drops files (WM_DROPFILES).
        public static void ShellDrop(IntPtr hDrop)
        {
            var files = new List<string>();
            try
            {
                uint n = Native.DragQueryFile(hDrop, 0xFFFFFFFF, null, 0);
                for (uint i = 0; i < n; i++)
                {
                    uint len = Native.DragQueryFile(hDrop, i, null, 0);
                    var sb = new System.Text.StringBuilder((int)len + 1);
                    Native.DragQueryFile(hDrop, i, sb, len + 1);
                    files.Add(sb.ToString());
                }
            }
            finally { Native.DragFinish(hDrop); }
            var f = instance;
            if (f != null && files.Count > 0)
                try { f.BeginInvoke(new Action(() => f.AddPaths(files))); } catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x233) { ShellDrop(m.WParam); return; }
            base.WndProc(ref m);
        }

        void EnableShellDrop(Control c)
        {
            if (!(c is Label))
                try { Native.DragAcceptFiles(c.Handle, true); } catch { }
            foreach (Control k in c.Controls) EnableShellDrop(k);
        }

        // Reduces flicker when many transparent controls repaint.
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x02000000; return cp; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTitleBar();
        }

        void SetTheme(bool light)
        {
            UI.ApplyTheme(light);
            BackColor = UI.Base;
            ForeColor = UI.Text;
            foreach (var l in new[] { lblVideo, lblAudio, lblThird, lblHint, lblOut, lblStatus }) l.ForeColor = UI.Muted;
            if (bgCache != null) { bgCache.Dispose(); bgCache = null; }
            ApplyTitleBar();
            Invalidate(true);
        }

        void ApplyTitleBar()
        {
            if (!IsHandleCreated) return;
            try
            {
                int on = UI.Light ? 0 : 1;
                Native.DwmSetWindowAttribute(Handle, 20, ref on, 4);
                Native.DwmSetWindowAttribute(Handle, 19, ref on, 4);
                int cap = UI.Base.R | (UI.Base.G << 8) | (UI.Base.B << 16);
                Native.DwmSetWindowAttribute(Handle, 35, ref cap, 4);
                int txt = UI.Text.R | (UI.Text.G << 8) | (UI.Text.B << 16);
                Native.DwmSetWindowAttribute(Handle, 36, ref txt, 4);
            }
            catch { }
        }

        // Background: dark base with soft colored glows, cached per size.
        void BuildBackground()
        {
            int w = Math.Max(1, ClientSize.Width), h = Math.Max(1, ClientSize.Height);
            if (bgCache != null) bgCache.Dispose();
            bgCache = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bgCache))
            {
                UI.Smooth(g);
                g.Clear(UI.Base);
                if (UI.Light)
                {
                    UI.Glow(g, w * 0.10f, h * 0.02f, w * 0.60f, h * 0.45f, UI.Accent, 70);
                    UI.Glow(g, w * 0.95f, h * 0.15f, w * 0.45f, h * 0.32f, UI.Pink, 42);
                    UI.Glow(g, w * 0.88f, h * 1.00f, w * 0.65f, h * 0.48f, UI.Accent2, 75);
                    UI.Glow(g, w * 0.05f, h * 0.95f, w * 0.32f, h * 0.26f, UI.Accent, 38);
                }
                else
                {
                    UI.Glow(g, w * 0.12f, h * 0.02f, w * 0.55f, h * 0.42f, UI.Accent, 105);
                    UI.Glow(g, w * 0.95f, h * 0.18f, w * 0.40f, h * 0.30f, UI.Pink, 50);
                    UI.Glow(g, w * 0.88f, h * 1.00f, w * 0.60f, h * 0.45f, UI.Accent2, 80);
                    UI.Glow(g, w * 0.05f, h * 0.95f, w * 0.30f, h * 0.25f, UI.Accent, 45);
                }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (bgCache == null || bgCache.Width != Math.Max(1, ClientSize.Width) || bgCache.Height != Math.Max(1, ClientSize.Height))
                BuildBackground();
            e.Graphics.DrawImageUnscaled(bgCache, 0, 0);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (running)
            {
                cancel = true;
                try { if (current != null && !current.HasExited) current.Kill(); } catch { }
            }
            base.OnFormClosing(e);
        }

        void DoLayout()
        {
            if (ClientSize.Width < 10) return;
            int pad = UI.D(30);
            int W = ClientSize.Width, H = ClientSize.Height;
            header.SetBounds(pad, UI.D(20), W - pad * 2 - UI.D(200), UI.D(64));
            btnAddFolder.Place(W - pad - UI.D(124), UI.D(30), UI.D(124), UI.D(40));
            btnTheme.SetBounds(btnAddFolder.Left - UI.D(12) - UI.D(40), UI.D(30), UI.D(40), UI.D(40));
            drop.SetBounds(pad, UI.D(102), W - pad * 2, UI.D(124));

            int ex = images ? UI.D(44) : 0;          // image mode has a third row of options
            int cardH = UI.D(312) + ex;
            card.SetBounds(pad, H - pad - cardH, W - pad * 2, cardH);
            int top = drop.Bottom + UI.D(16);
            list.SetBounds(pad, top, W - pad * 2, Math.Max(UI.D(60), card.Top - UI.D(16) - top));

            int cw = card.Width;
            int px = UI.D(116), pw = UI.D(68), ph = UI.D(34), gap = UI.D(9);
            int rowA = UI.D(68), rowB = UI.D(112);
            int rowC = rowB + UI.D(44);
            seg.SetBounds(UI.D(24), UI.D(16), UI.D(400), UI.D(38));
            lblThird.SetBounds(UI.D(24), rowC + UI.D(7), UI.D(88), UI.D(20));
            lblVideo.SetBounds(UI.D(24), rowA + UI.D(7), UI.D(88), UI.D(20));
            lblAudio.SetBounds(UI.D(24), rowB + UI.D(7), UI.D(88), UI.D(20));
            for (int i = 0; i < pills.Count; i++)
            {
                int row = i < Engine.VideoFormats.Length ? 0 : 1;
                int col = i < Engine.VideoFormats.Length ? i : i - Engine.VideoFormats.Length;
                pills[i].SetBounds(px + col * (pw + gap), row == 0 ? rowA : rowB, pw, ph);
            }
            int rw = UI.D(84), qw = UI.D(98);
            for (int i = 0; i < resPills.Count; i++) resPills[i].SetBounds(px + i * (rw + gap), rowA, rw, ph);
            for (int i = 0; i < qualPills.Count; i++) qualPills[i].SetBounds(px + i * (qw + gap), rowB, qw, ph);
            int fw = UI.D(66), sw = UI.D(88), iq = UI.D(86);
            for (int i = 0; i < imgFmtPills.Count; i++) imgFmtPills[i].SetBounds(px + i * (fw + gap), rowA, fw, ph);
            for (int i = 0; i < sizePills.Count; i++) sizePills[i].SetBounds(px + i * (sw + gap), rowB, sw, ph);
            for (int i = 0; i < imgQualPills.Count; i++) imgQualPills[i].SetBounds(px + i * (iq + gap), rowC, iq, ph);
            if (images)
                lblHint.SetBounds(px + imgQualPills.Count * (iq + gap) + UI.D(4), rowC + UI.D(8), Math.Max(UI.D(40), cw - (px + imgQualPills.Count * (iq + gap)) - UI.D(28)), UI.D(20));
            else
                lblHint.SetBounds(px + qualPills.Count * (qw + gap) + UI.D(4), rowB + UI.D(8), Math.Max(UI.D(40), cw - (px + qualPills.Count * (qw + gap)) - UI.D(28)), UI.D(20));
            card.SepY = UI.D(160) + ex;
            tglSame.SetBounds(UI.D(24), UI.D(172) + ex, UI.D(300), UI.D(28));
            tglDelete.SetBounds(UI.D(24), UI.D(208) + ex, UI.D(440), UI.D(28));
            btnOutFolder.Place(cw - UI.D(24) - UI.D(130), UI.D(169) + ex, UI.D(130), UI.D(34));
            lblOut.SetBounds(UI.D(340), UI.D(174) + ex, Math.Max(UI.D(40), btnOutFolder.Left + btnOutFolder.GlowPad - UI.D(12) - UI.D(340)), UI.D(24));

            int bh = UI.D(46);
            int by = cardH - UI.D(20) - bh;
            btnGo.Place(cw - UI.D(24) - UI.D(190), by, UI.D(190), bh);
            btnClear.Place(cw - UI.D(24) - UI.D(190) - UI.D(12) - UI.D(100), by, UI.D(100), bh);
            lblStatus.SetBounds(UI.D(24), by + UI.D(10), Math.Max(UI.D(60), btnClear.Left - UI.D(40)), UI.D(26));
            card.Invalidate();
        }

        void UpdateFolderVisibility()
        {
            bool custom = !tglSame.Checked;
            lblOut.Visible = custom;
            btnOutFolder.Visible = custom;
        }

        void OnDragEnterFiles(object s, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }
        void OnDragDropFiles(object s, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null) AddPaths(files);
        }

        void AddFilesDialog()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Multiselect = true;
                dlg.Filter = "Media files|" + string.Join(";", Engine.MediaExt.Select(x => "*" + x)) + "|All files|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK) AddPaths(dlg.FileNames);
            }
        }

        void AddFolderDialog()
        {
            using (var dlg = new FolderBrowserDialog())
                if (dlg.ShowDialog(this) == DialogResult.OK) AddPaths(new[] { dlg.SelectedPath });
        }

        void ChooseOutFolder()
        {
            using (var dlg = new FolderBrowserDialog())
                if (dlg.ShowDialog(this) == DialogResult.OK) { outFolder = dlg.SelectedPath; lblOut.Text = outFolder; }
        }

        void AddPaths(IEnumerable<string> paths)
        {
            foreach (var p in paths)
            {
                if (Directory.Exists(p))
                {
                    try
                    {
                        AddPaths(Directory.GetFiles(p, "*", SearchOption.AllDirectories)
                            .Where(f => Array.IndexOf(Engine.MediaExt, Path.GetExtension(f).ToLowerInvariant()) >= 0));
                    }
                    catch { }
                    continue;
                }
                if (!File.Exists(p)) continue;
                if (list.Items.Any(j => string.Equals(j.Path, p, StringComparison.OrdinalIgnoreCase))) continue;
                list.Items.Add(new Job { Path = p });
            }
            list.Changed();
            UpdateStatus();
        }

        void UpdateStatus()
        {
            if (running) return;
            int n = list.Items.Count;
            int done = list.Items.Count(j => j.State == JobState.Done);
            int bad = list.Items.Count(j => j.State == JobState.Failed);
            if (n == 0) lblStatus.Text = "No files yet";
            else if (done + bad > 0 && done + bad == n) lblStatus.Text = "Finished: " + done + " done" + (bad > 0 ? ", " + bad + " failed" : "");
            else lblStatus.Text = n + (n == 1 ? " file" : " files") + " ready";
        }

        void GoClicked()
        {
            if (running)
            {
                cancel = true;
                try { if (current != null && !current.HasExited) current.Kill(); } catch { }
                return;
            }
            var jobs = list.Items.Where(j => j.State != JobState.Done).ToList();
            if (jobs.Count == 0)
            {
                MessageBox.Show(this, "Add some files first.", "Media Converter", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string folder = null;
            if (!tglSame.Checked)
            {
                if (string.IsNullOrEmpty(outFolder)) { MessageBox.Show(this, "Choose an output folder first.", "Media Converter"); return; }
                folder = outFolder;
            }
            bool del = tglDelete.Checked;
            if (del && MessageBox.Show(this, "Each original file will be deleted after its conversion succeeds.\n\nContinue?", "Delete originals",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            foreach (var j in jobs) { j.State = JobState.Waiting; j.Progress = -1; j.Shown = 0; j.Message = ""; }
            int m = mode;
            Func<Job, bool> accepts; string rejectMsg, emptyMsg;
            if (m == 1)
            {
                accepts = x => x.Ext.Equals("MP4", StringComparison.OrdinalIgnoreCase);
                rejectMsg = "Only MP4 files can be compressed";
                emptyMsg = "Compress mode only works with MP4 videos. Add some .mp4 files, or switch to another mode.";
            }
            else if (m == 2)
            {
                accepts = x => x.IsImage;
                rejectMsg = "Not an image. Use the Convert tab for video and audio";
                emptyMsg = "Images mode only works with image files (JPG, PNG, HEIC, RAW, WEBP and more). Add some photos, or switch to another mode.";
            }
            else
            {
                accepts = x => !x.IsImage;
                rejectMsg = "This is an image. Use the Images tab";
                emptyMsg = "These files are images. Switch to the Images tab to convert them.";
            }
            foreach (var j in jobs.Where(x => !accepts(x)).ToList())
            {
                j.State = JobState.Failed; j.Message = rejectMsg;
                jobs.Remove(j);
            }
            if (jobs.Count == 0)
            {
                list.Changed();
                MessageBox.Show(this, emptyMsg, "Media Converter", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string fmt = m == 1 ? "mp4" : (m == 2 ? ImgFmtKeys[imgFmtIdx] : selected);
            int height = ResHeights[resIdx], crf = QualCrf[qualIdx], akbps = QualAudio[qualIdx];
            int maxSide = SizeVals[sizeIdx], imgQ = ImgQualVals[imgQualIdx];
            cancel = false; running = true;
            SetRunningUi(true);
            list.Kick();
            list.Invalidate();

            worker = new Thread(() => RunAll(jobs, fmt, folder, del, m, height, crf, akbps, maxSide, imgQ)) { IsBackground = true };
            worker.Start();
        }

        void SetRunningUi(bool on)
        {
            btnGo.Text = on ? "Cancel" : GoText();
            seg.Enabled = !on;
            btnGo.Primary = !on;
            btnClear.Enabled = !on;
            btnAddFolder.Enabled = !on;
            DoLayout();
            btnGo.Invalidate();
        }

        void Ui(Action a)
        {
            try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch { }
        }

        void RunAll(List<Job> jobs, string fmt, string folder, bool del, int m, int height, int crf, int akbps, int maxSide, int imgQ)
        {
            bool comp = m == 1, img = m == 2;
            int n = 0, ok = 0, bad = 0;
            foreach (var j in jobs)
            {
                if (cancel) break;
                n++;
                int idx = n;
                j.State = JobState.Running; j.Progress = -1;
                j.Message = comp ? "Compressing" + (height > 0 ? " to max " + height + "p" : "") : "Converting to " + fmt.ToUpperInvariant();
                Ui(() => { lblStatus.Text = (comp ? "Compressing " : "Converting ") + idx + " of " + jobs.Count; list.Kick(); list.Invalidate(); });
                string err;
                try
                {
                    if (img)
                        err = ImageEngine.Convert(ffmpeg, j, fmt, folder, del, maxSide, imgQ, () => cancel);
                    else if (comp)
                        err = Engine.Convert(ffmpeg, j, "mp4", folder, del,
                            p => { current = p; }, () => cancel, () => { },
                            Engine.CompressArgs(height, crf, akbps), " (compressed)", true);
                    else
                        err = Engine.Convert(ffmpeg, j, fmt, folder, del,
                            p => { current = p; }, () => cancel, () => { });
                }
                catch (Exception ex) { err = ex.Message; }
                if (err == null) { j.State = JobState.Done; j.Progress = 1; ok++; }
                else if (err == "Canceled") { j.State = JobState.Canceled; j.Message = "Canceled"; }
                else { j.State = JobState.Failed; j.Message = err; bad++; }
                Ui(() => { list.Kick(); list.Invalidate(); });
            }
            bool wasCanceled = cancel;
            Ui(() =>
            {
                running = false; cancel = false; current = null;
                SetRunningUi(false);
                lblStatus.Text = wasCanceled ? "Canceled: " + ok + " done" : "Finished: " + ok + " done" + (bad > 0 ? ", " + bad + " failed" : "");
                list.Kick(); list.Invalidate();
            });
        }

        public void Preload(string[] paths) { AddPaths(paths); }

        [STAThread]
        static void Main(string[] args)
        {
            try { Native.SetProcessDPIAware(); } catch { }
            // Allow drag and drop from Explorer even when this app runs as administrator
            // (WM_DROPFILES, WM_COPYDATA, WM_COPYGLOBALDATA).
            foreach (uint msg in new uint[] { 0x233, 0x4A, 0x49 })
                try { Native.ChangeWindowMessageFilter(msg, 1); } catch { }
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) UI.Scale = g.DpiX / 96f;
            // The copy named "... Light.exe" starts in the light theme; any other name starts dark.
            string exeName = Path.GetFileNameWithoutExtension(Application.ExecutablePath) ?? "";
            UI.ApplyTheme(exeName.IndexOf("light", StringComparison.OrdinalIgnoreCase) >= 0);
            UI.InitFonts();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var form = new MainForm();
            if (args != null && args.Length > 0) form.Preload(args);
            Application.Run(form);
        }
    }
}
