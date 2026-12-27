using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace ClevoKeyboardStudio
{
    internal static class Loc
    {
        public static bool IsEn = true;
        public static string T(string ru, string en) { return IsEn ? en : ru; }
    }

    internal static class StudioTheme
    {
        public static readonly Color SidebarBg = Color.FromArgb(12, 14, 18);
        public static readonly Color Bg = Color.FromArgb(17, 20, 27);
        public static readonly Color Surface = Color.FromArgb(23, 27, 36);
        public static readonly Color SurfaceElevated = Color.FromArgb(28, 33, 44);
        public static readonly Color SurfaceHover = Color.FromArgb(34, 40, 54);
        public static readonly Color ControlBg = Color.FromArgb(31, 37, 51);
        public static readonly Color RecessedBg = Color.FromArgb(13, 16, 22);
        public static readonly Color Hairline = Color.FromArgb(37, 44, 59);
        public static readonly Color HairlineStrong = Color.FromArgb(54, 64, 85);
        public static readonly Color TopSpecular = Color.FromArgb(15, 255, 255, 255);

        public static readonly Color TextPrimary = Color.FromArgb(237, 240, 245);
        public static readonly Color TextMuted = Color.FromArgb(152, 162, 181);
        public static readonly Color TextDim = Color.FromArgb(111, 120, 140);

        public static readonly Color Accent = Color.FromArgb(56, 163, 241);
        public static readonly Color AccentHover = Color.FromArgb(92, 182, 248);
        public static readonly Color AccentPressed = Color.FromArgb(41, 140, 216);
        public static readonly Color StatusOk = Color.FromArgb(75, 210, 143);
        public static readonly Color Danger = Color.FromArgb(228, 86, 94);

        public static readonly Font WordmarkFont = new Font("Segoe UI", 13.5f, FontStyle.Bold);
        public static readonly Font PageTitleFont = new Font("Segoe UI Semibold", 11.5f, FontStyle.Regular);
        public static readonly Font HeadingFont = new Font("Segoe UI Semibold", 10.25f, FontStyle.Regular);
        public static readonly Font BodyFont = new Font("Segoe UI", 9.25f, FontStyle.Regular);
        public static readonly Font BodySemiFont = new Font("Segoe UI Semibold", 9.25f, FontStyle.Regular);
        public static readonly Font SmallFont = new Font("Segoe UI", 8.25f, FontStyle.Regular);
        public static readonly Font SmallSemiFont = new Font("Segoe UI Semibold", 8.25f, FontStyle.Regular);

        public static readonly Pen HairlinePen = new Pen(Hairline, 1f);
        public static readonly Pen HairlineStrongPen = new Pen(HairlineStrong, 1f);
        public static readonly Pen SpecularPen = new Pen(TopSpecular, 1f);
        public static readonly SolidBrush SurfaceBrush = new SolidBrush(Surface);
        public static readonly SolidBrush RecessedBrush = new SolidBrush(RecessedBg);

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0.1f) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void DrawCardSurface(Graphics g, Rectangle bounds, float radius = 10f)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(bounds.X + 0.5f, bounds.Y + 0.5f, bounds.Width - 1f, bounds.Height - 1f);
            using (GraphicsPath path = RoundRect(rect, radius))
            {
                g.FillPath(SurfaceBrush, path);
                g.DrawPath(HairlinePen, path);
            }
            g.DrawLine(SpecularPen, bounds.X + radius, bounds.Y + 1.5f, bounds.Right - radius, bounds.Y + 1.5f);
        }

        public static Color Blend(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static float EaseOutCubic(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }
    }

    internal static class StudioAnimator
    {
        private static readonly List<Func<bool>> _active = new List<Func<bool>>();
        private static Timer _timer;

        public static void Register(Func<bool> step)
        {
            if (step == null) return;
            if (!_active.Contains(step)) _active.Add(step);
            if (_timer == null) { _timer = new Timer { Interval = 16 }; _timer.Tick += OnTick; }
            if (!_timer.Enabled) _timer.Start();
        }

        private static void OnTick(object sender, EventArgs e)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                bool keep = false;
                try { keep = _active[i](); } catch { }
                if (!keep) _active.RemoveAt(i);
            }
            if (_active.Count == 0 && _timer != null && _timer.Enabled) _timer.Stop();
        }
    }

    internal class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
    }

    internal sealed class StudioCard : BufferedPanel
    {
        public float CornerRadius { get; set; }
        public StudioCard() { CornerRadius = 10f; BackColor = StudioTheme.Surface; }
        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Parent != null ? Parent.BackColor : StudioTheme.Bg); }
        protected override void OnPaint(PaintEventArgs e) { StudioTheme.DrawCardSurface(e.Graphics, new Rectangle(0, 0, Width, Height), CornerRadius); }
    }

    internal enum StudioGlyph
    {
        None = 0, Close = 1, Minimize = 2, Dropper = 3, Folder = 4,
        Keyboard = 5, Wave = 6, Balance = 7, Layers = 8, Save = 9, Download = 10
    }

    internal sealed class StudioButton : Control
    {
        private bool _hover = false;
        private bool _down = false;

        public bool Primary { get; set; }
        public bool Subtle { get; set; }
        public bool DangerHover { get; set; }
        public int CornerRadius { get; set; }
        public Color? CustomFill { get; set; }
        public StudioGlyph Glyph { get; set; }

        public StudioButton()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Font = StudioTheme.BodySemiFont;
            ForeColor = StudioTheme.TextPrimary;
            Cursor = Cursors.Hand;
            CornerRadius = 6;
            Size = new Size(120, 32);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);

            Color fill;
            Color textCol = Enabled ? ForeColor : StudioTheme.TextDim;
            bool drawBorder = false;

            if (CustomFill.HasValue)
            {
                fill = CustomFill.Value;
                if (_hover && Enabled) fill = ControlPaint.Light(fill, 0.08f);
                drawBorder = true;
                textCol = ColorUtils.IdealTextColor(fill);
            }
            else if (DangerHover && _hover && Enabled)
            {
                fill = _down ? Color.FromArgb(196, 62, 70) : StudioTheme.Danger;
                textCol = Color.White;
            }
            else if (Primary)
            {
                if (!Enabled) fill = StudioTheme.ControlBg;
                else if (_down) fill = StudioTheme.AccentPressed;
                else if (_hover) fill = StudioTheme.AccentHover;
                else fill = StudioTheme.Accent;
                textCol = Enabled ? Color.White : StudioTheme.TextDim;
            }
            else if (Subtle)
            {
                fill = (_hover && Enabled) ? (_down ? StudioTheme.ControlBg : StudioTheme.SurfaceHover) : Color.Transparent;
                textCol = Enabled ? (_hover ? StudioTheme.TextPrimary : StudioTheme.TextMuted) : StudioTheme.TextDim;
            }
            else
            {
                if (!Enabled) fill = Color.FromArgb(24, 28, 37);
                else if (_down) fill = Color.FromArgb(44, 51, 66);
                else if (_hover) fill = Color.FromArgb(40, 47, 62);
                else fill = StudioTheme.ControlBg;
                drawBorder = true;
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = StudioTheme.RoundRect(rect, CornerRadius))
            {
                using (var br = new SolidBrush(fill)) g.FillPath(br, path);
                if (drawBorder)
                {
                    using (var pen = new Pen(CustomFill.HasValue ? Color.FromArgb(85, 255, 255, 255) : StudioTheme.HairlineStrong, 1f))
                        g.DrawPath(pen, path);
                }
                else if (Primary && Enabled && !CustomFill.HasValue)
                {
                    using (var topHl = new Pen(Color.FromArgb(42, 255, 255, 255), 1f))
                        g.DrawLine(topHl, CornerRadius, 1.5f, Width - CornerRadius, 1.5f);
                }
            }

            if (Glyph != StudioGlyph.None && string.IsNullOrEmpty(Text))
            {
                DrawGlyph(g, Glyph, new RectangleF(0, 0, Width, Height), textCol);
                return;
            }

            int hPad = Width <= 28 ? 0 : (Width <= 72 ? 2 : 6);
            if (Glyph != StudioGlyph.None)
            {
                int gx = 10;
                DrawGlyph(g, Glyph, new RectangleF(gx, (Height - 14) / 2f, 14, 14), textCol);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(gx + 18, 0, Width - gx - 22, Height), textCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, new Rectangle(hPad, 0, Width - hPad * 2, Height), textCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | (Width <= 28 ? TextFormatFlags.Default : TextFormatFlags.EndEllipsis));
            }
        }

        internal static void DrawGlyph(Graphics g, StudioGlyph glyph, RectangleF r, Color col)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (var pen = new Pen(col, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                switch (glyph)
                {
                    case StudioGlyph.Close:
                        g.DrawLine(pen, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f);
                        g.DrawLine(pen, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f);
                        break;
                    case StudioGlyph.Minimize:
                        g.DrawLine(pen, cx - 5f, cy + 0.5f, cx + 5f, cy + 0.5f);
                        break;
                    case StudioGlyph.Dropper:
                        g.DrawLine(pen, cx - 4.5f, cy + 4.5f, cx + 2.5f, cy - 2.5f);
                        g.DrawLine(pen, cx + 0.5f, cy - 4.5f, cx + 4.5f, cy - 0.5f);
                        g.DrawEllipse(pen, cx + 1.8f, cy - 5.2f, 3.4f, 3.4f);
                        break;
                    case StudioGlyph.Folder:
                        g.DrawRectangle(pen, cx - 6f, cy - 3.5f, 12f, 8f);
                        g.DrawLine(pen, cx - 6f, cy - 3.5f, cx - 2f, cy - 5.5f);
                        g.DrawLine(pen, cx - 2f, cy - 5.5f, cx + 1f, cy - 3.5f);
                        break;
                    case StudioGlyph.Keyboard:
                        using (GraphicsPath kp = StudioTheme.RoundRect(new RectangleF(cx - 7f, cy - 4.5f, 14f, 9f), 2f))
                            g.DrawPath(pen, kp);
                        g.DrawLine(pen, cx - 4f, cy - 1.5f, cx - 2.5f, cy - 1.5f);
                        g.DrawLine(pen, cx - 0.5f, cy - 1.5f, cx + 1f, cy - 1.5f);
                        g.DrawLine(pen, cx + 3f, cy - 1.5f, cx + 4.5f, cy - 1.5f);
                        g.DrawLine(pen, cx - 3.5f, cy + 1.8f, cx + 3.5f, cy + 1.8f);
                        break;
                    case StudioGlyph.Wave:
                        g.DrawLine(pen, cx - 6f, cy + 2f, cx - 6f, cy - 2f);
                        g.DrawLine(pen, cx - 3f, cy + 4.5f, cx - 3f, cy - 4.5f);
                        g.DrawLine(pen, cx, cy + 6f, cx, cy - 6f);
                        g.DrawLine(pen, cx + 3f, cy + 3.5f, cx + 3f, cy - 3.5f);
                        g.DrawLine(pen, cx + 6f, cy + 1.5f, cx + 6f, cy - 1.5f);
                        break;
                    case StudioGlyph.Balance:
                        g.DrawLine(pen, cx - 6.5f, cy - 4f, cx + 6.5f, cy - 4f);
                        g.DrawLine(pen, cx - 6.5f, cy, cx + 6.5f, cy);
                        g.DrawLine(pen, cx - 6.5f, cy + 4f, cx + 6.5f, cy + 4f);
                        using (var br = new SolidBrush(col))
                        {
                            g.FillEllipse(br, cx - 3.5f, cy - 6f, 4f, 4f);
                            g.FillEllipse(br, cx + 1f, cy - 2f, 4f, 4f);
                            g.FillEllipse(br, cx - 2f, cy + 2f, 4f, 4f);
                        }
                        break;
                    case StudioGlyph.Layers:
                        g.DrawPolygon(pen, new[] { new PointF(cx, cy - 6f), new PointF(cx + 6.5f, cy - 2.5f), new PointF(cx, cy + 1f), new PointF(cx - 6.5f, cy - 2.5f) });
                        g.DrawLines(pen, new[] { new PointF(cx - 6.5f, cy + 1.5f), new PointF(cx, cy + 5f), new PointF(cx + 6.5f, cy + 1.5f) });
                        break;
                    case StudioGlyph.Save:
                        g.DrawRectangle(pen, cx - 5.5f, cy - 5.5f, 11f, 11f);
                        g.DrawRectangle(pen, cx - 2.5f, cy - 5.5f, 5f, 3.8f);
                        g.DrawRectangle(pen, cx - 3f, cy + 0.5f, 6f, 5f);
                        break;
                    case StudioGlyph.Download:
                        g.DrawLine(pen, cx, cy - 5.5f, cx, cy + 2.5f);
                        g.DrawLine(pen, cx - 3.5f, cy - 0.5f, cx, cy + 3f);
                        g.DrawLine(pen, cx + 3.5f, cy - 0.5f, cx, cy + 3f);
                        g.DrawLine(pen, cx - 5.5f, cy + 5.5f, cx + 5.5f, cy + 5.5f);
                        break;
                }
            }
        }
    }

    internal sealed class StudioNavItem : Control
    {
        private bool _active = false, _hover = false, _indicatorActive = false;
        private Color _indicatorColor = StudioTheme.Accent;

        public StudioGlyph Glyph { get; set; }
        public bool Active { get { return _active; } set { if (_active != value) { _active = value; Invalidate(); } } }
        public bool IndicatorActive { get { return _indicatorActive; } set { if (_indicatorActive != value) { _indicatorActive = value; Invalidate(); } } }
        public Color IndicatorColor { get { return _indicatorColor; } set { if (_indicatorColor != value) { _indicatorColor = value; Invalidate(); } } }

        public StudioNavItem()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = StudioTheme.BodySemiFont;
            Size = new Size(190, 38);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.SidebarBg);

            if (_active || _hover)
            {
                using (GraphicsPath bp = StudioTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 7f))
                using (var br = new SolidBrush(_active ? StudioTheme.SurfaceElevated : Color.FromArgb(20, 24, 33)))
                {
                    g.FillPath(br, bp);
                    if (_active) g.DrawPath(StudioTheme.HairlinePen, bp);
                }
            }
            if (_active)
            {
                using (GraphicsPath bar = StudioTheme.RoundRect(new RectangleF(1.5f, 9f, 3f, Height - 18f), 1.5f))
                using (var ab = new SolidBrush(StudioTheme.Accent))
                    g.FillPath(ab, bar);
            }

            Color iconCol = _active ? StudioTheme.Accent : (_hover ? StudioTheme.TextPrimary : StudioTheme.TextMuted);
            Color textCol = _active ? StudioTheme.TextPrimary : (_hover ? StudioTheme.TextPrimary : StudioTheme.TextMuted);
            StudioButton.DrawGlyph(g, Glyph, new RectangleF(13f, (Height - 16f) / 2f, 16f, 16f), iconCol);
            TextRenderer.DrawText(g, Text, _active ? StudioTheme.BodySemiFont : StudioTheme.BodyFont,
                new Rectangle(38, 0, Width - 56, Height), textCol,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (_indicatorActive)
            {
                using (var glow = new SolidBrush(Color.FromArgb(65, _indicatorColor)))
                    g.FillEllipse(glow, Width - 19f, Height / 2f - 5.5f, 11f, 11f);
                using (var dot = new SolidBrush(_indicatorColor))
                    g.FillEllipse(dot, Width - 16.5f, Height / 2f - 3f, 6f, 6f);
            }
        }
    }

    internal sealed class StudioSegmented : Control
    {
        private string[] _items = new string[0];
        private int _selectedIndex = 0, _hoverIndex = -1;
        private float _animIndex = 0f, _animStart = 0f;
        private DateTime _animStartUtc = DateTime.MinValue;
        private bool _animating = false;

        public event EventHandler SelectedIndexChanged;

        public string[] Items
        {
            get { return _items; }
            set { _items = value ?? new string[0]; if (_selectedIndex >= _items.Length) _selectedIndex = Math.Max(0, _items.Length - 1); _animIndex = _selectedIndex; Invalidate(); }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int next = Math.Max(0, Math.Min(Math.Max(0, _items.Length - 1), value));
                if (next != _selectedIndex)
                {
                    _animStart = _animIndex; _selectedIndex = next;
                    if (IsHandleCreated && Visible) { _animStartUtc = DateTime.UtcNow; _animating = true; StudioAnimator.Register(StepAnimation); }
                    else _animIndex = _selectedIndex;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        public StudioSegmented()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = StudioTheme.BodySemiFont; Cursor = Cursors.Hand; Size = new Size(360, 32);
        }

        private bool StepAnimation()
        {
            if (IsDisposed || !_animating) return false;
            float elapsed = (float)(DateTime.UtcNow - _animStartUtc).TotalMilliseconds / 165f;
            if (elapsed >= 1f) { _animIndex = _selectedIndex; _animating = false; Invalidate(); return false; }
            _animIndex = _animStart + (_selectedIndex - _animStart) * StudioTheme.EaseOutCubic(elapsed);
            Invalidate();
            return true;
        }

        private int IndexAt(int x) { return _items.Length == 0 ? -1 : Math.Max(0, Math.Min(_items.Length - 1, (int)Math.Floor((x / (double)Width) * _items.Length))); }
        protected override void OnMouseMove(MouseEventArgs e) { int h = IndexAt(e.X); if (h != _hoverIndex) { _hoverIndex = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && Enabled) { int idx = IndexAt(e.X); if (idx >= 0) SelectedIndex = idx; } base.OnMouseDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);

            using (GraphicsPath op = StudioTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 7f))
            {
                g.FillPath(StudioTheme.RecessedBrush, op);
                g.DrawPath(StudioTheme.HairlinePen, op);
            }
            if (_items.Length == 0) return;
            float segW = (Width - 6f) / _items.Length;

            if (_hoverIndex >= 0 && _hoverIndex != _selectedIndex && Enabled)
            {
                using (GraphicsPath hp = StudioTheme.RoundRect(new RectangleF(3f + _hoverIndex * segW, 3f, segW, Height - 6f), 5f))
                using (var hb = new SolidBrush(StudioTheme.SurfaceHover))
                    g.FillPath(hb, hp);
            }

            RectangleF activeRect = new RectangleF(3f + _animIndex * segW, 3f, segW, Height - 6f);
            using (GraphicsPath sp = StudioTheme.RoundRect(activeRect, 5f))
            using (var ab = new SolidBrush(Enabled ? StudioTheme.Accent : StudioTheme.ControlBg))
            {
                g.FillPath(ab, sp);
                if (Enabled)
                    using (var hl = new Pen(Color.FromArgb(46, 255, 255, 255), 1f))
                        g.DrawLine(hl, activeRect.X + 5f, activeRect.Y + 1f, activeRect.Right - 5f, activeRect.Y + 1f);
            }

            for (int i = 0; i < _items.Length; i++)
            {
                Rectangle segRect = Rectangle.Round(new RectangleF(3f + i * segW, 3f, segW, Height - 6f));
                bool active = (i == _selectedIndex), hover = (i == _hoverIndex && !active && Enabled);
                Color tc = !Enabled ? StudioTheme.TextDim : (active ? Color.White : (hover ? StudioTheme.TextPrimary : StudioTheme.TextMuted));
                TextRenderer.DrawText(g, _items[i], active ? StudioTheme.BodySemiFont : StudioTheme.BodyFont, segRect, tc,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    internal sealed class StudioToggle : Control
    {
        private bool _checked = false, _hover = false, _animating = false;
        private float _animPos = 0f, _animStart = 0f;
        private DateTime _animStartUtc = DateTime.MinValue;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _animStart = _animPos; _checked = value;
                    if (IsHandleCreated && Visible) { _animStartUtc = DateTime.UtcNow; _animating = true; StudioAnimator.Register(StepAnimation); }
                    else _animPos = _checked ? 1f : 0f;
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public StudioToggle()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = StudioTheme.BodyFont; ForeColor = StudioTheme.TextPrimary; Cursor = Cursors.Hand; Size = new Size(190, 26);
        }

        private bool StepAnimation()
        {
            if (IsDisposed || !_animating) return false;
            float elapsed = (float)(DateTime.UtcNow - _animStartUtc).TotalMilliseconds / 150f;
            float target = _checked ? 1f : 0f;
            if (elapsed >= 1f) { _animPos = target; _animating = false; Invalidate(); return false; }
            _animPos = _animStart + (target - _animStart) * StudioTheme.EaseOutCubic(elapsed);
            Invalidate();
            return true;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { if (Enabled) Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);

            int tw = 36, th = 20, ty = (Height - th) / 2;
            Color offCol = _hover ? Color.FromArgb(52, 60, 76) : Color.FromArgb(40, 47, 61);
            Color onCol = _hover ? StudioTheme.AccentHover : StudioTheme.Accent;
            Color trackCol = !Enabled ? StudioTheme.ControlBg : StudioTheme.Blend(offCol, onCol, _animPos);

            using (GraphicsPath pp = StudioTheme.RoundRect(new RectangleF(0.5f, ty + 0.5f, tw - 1f, th - 1f), th / 2f))
            using (var pb = new SolidBrush(trackCol))
                g.FillPath(pb, pp);

            float knobSize = th - 6f;
            float kx = 3f + _animPos * (tw - knobSize - 6f);
            using (var kb = new SolidBrush(Enabled ? Color.White : StudioTheme.TextDim))
                g.FillEllipse(kb, kx, ty + 3f, knobSize, knobSize);

            if (!string.IsNullOrEmpty(Text))
            {
                TextRenderer.DrawText(g, Text, Font, new Rectangle(tw + 9, 0, Width - tw - 9, Height),
                    Enabled ? (_checked ? StudioTheme.TextPrimary : StudioTheme.TextMuted) : StudioTheme.TextDim,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    internal sealed class StudioSlider : Control
    {
        private int _min = 0, _max = 100, _value = 50;
        private bool _dragging = false, _hover = false;

        public event EventHandler ValueChanged;
        public bool ShowTicks { get; set; }
        public Color AccentColor { get; set; }

        public int Minimum { get { return _min; } set { _min = value; if (_max < _min) _max = _min; Value = _value; Invalidate(); } }
        public int Maximum { get { return _max; } set { _max = Math.Max(_min, value); Value = _value; Invalidate(); } }
        public int Value
        {
            get { return _value; }
            set { int nv = Math.Max(_min, Math.Min(_max, value)); if (nv != _value) { _value = nv; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); } }
        }

        public StudioSlider()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand; Size = new Size(200, 24); AccentColor = StudioTheme.Accent;
        }

        private void UpdateFromX(int x)
        {
            if (!Enabled || _max <= _min) return;
            int pad = 8, usable = Math.Max(1, Width - pad * 2);
            double t = Math.Max(0.0, Math.Min(1.0, (x - pad) / (double)usable));
            Value = (int)Math.Round(_min + t * (_max - _min));
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && Enabled) { _dragging = true; UpdateFromX(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_dragging) UpdateFromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _dragging = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { if (Enabled && _max > _min) { int step = (_max - _min) >= 50 ? 2 : 1; Value += e.Delta > 0 ? step : -step; } base.OnMouseWheel(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);

            int pad = 8, usable = Math.Max(1, Width - pad * 2), cy = Height / 2;
            float trackH = 4f;
            double frac = (_max > _min) ? (_value - _min) / (double)(_max - _min) : 0.0;
            float tx = pad + (float)(frac * usable);

            using (GraphicsPath tp = StudioTheme.RoundRect(new RectangleF(pad, cy - trackH / 2f, usable, trackH), 2f))
            using (var tb = new SolidBrush(Color.FromArgb(40, 47, 61)))
                g.FillPath(tb, tp);

            if (ShowTicks && _max > _min && (_max - _min) <= 10)
            {
                int steps = _max - _min;
                using (var tickBr = new SolidBrush(Color.FromArgb(72, 84, 106)))
                    for (int i = 0; i <= steps; i++)
                    {
                        float x = pad + (float)((i / (double)steps) * usable);
                        g.FillEllipse(tickBr, x - 1.5f, cy - 1.5f, 3f, 3f);
                    }
            }

            if (tx > pad + 1)
            {
                using (GraphicsPath fp = StudioTheme.RoundRect(new RectangleF(pad, cy - trackH / 2f, tx - pad, trackH), 2f))
                using (var fb = new SolidBrush(Enabled ? AccentColor : StudioTheme.TextDim))
                    g.FillPath(fb, fp);
            }

            float r = (_dragging || _hover) && Enabled ? 6.8f : 5.6f;
            if ((_dragging || _hover) && Enabled)
                using (var glow = new SolidBrush(Color.FromArgb(_dragging ? 66 : 44, AccentColor)))
                    g.FillEllipse(glow, tx - r - 3.5f, cy - r - 3.5f, (r + 3.5f) * 2f, (r + 3.5f) * 2f);

            using (var kb = new SolidBrush(Enabled ? Color.White : StudioTheme.TextDim))
            using (var kp = new Pen(Enabled ? AccentColor : StudioTheme.HairlineStrong, 1.5f))
            {
                g.FillEllipse(kb, tx - r, cy - r, r * 2f, r * 2f);
                g.DrawEllipse(kp, tx - r, cy - r, r * 2f, r * 2f);
            }
        }
    }

    internal sealed class GradientPreviewBar : Control
    {
        private Color[] _colors = { StudioTheme.Accent };
        public void SetColors(IList<Color> colors)
        {
            if (colors == null || colors.Count == 0) _colors = new[] { StudioTheme.Accent };
            else { _colors = new Color[colors.Count]; for (int i = 0; i < colors.Count; i++) _colors[i] = colors[i]; }
            Invalidate();
        }
        public GradientPreviewBar()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(300, 12);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);
            using (GraphicsPath gp = StudioTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), (Height - 1f) / 2f))
            {
                if (_colors.Length == 1) { using (var br = new SolidBrush(_colors[0])) g.FillPath(br, gp); }
                else
                {
                    using (var lgb = new LinearGradientBrush(new PointF(0, 0), new PointF(Width, 0), _colors[0], _colors[_colors.Length - 1]) { WrapMode = WrapMode.TileFlipXY })
                    {
                        var cb = new ColorBlend(_colors.Length);
                        for (int i = 0; i < _colors.Length; i++) { cb.Colors[i] = _colors[i]; cb.Positions[i] = i / (float)(_colors.Length - 1); }
                        lgb.InterpolationColors = cb;
                        g.FillPath(lgb, gp);
                    }
                }
                using (var border = new Pen(Color.FromArgb(65, 255, 255, 255), 1f)) g.DrawPath(border, gp);
            }
        }
    }

    internal sealed class LevelMeterBar : Control
    {
        private float _level = 0f;
        private Color _barColor = StudioTheme.Accent;
        public void SetLevel(float level, Color col)
        {
            float clamped = Math.Max(0f, Math.Min(1f, level));
            if (Math.Abs(clamped - _level) > 0.01f || _barColor != col) { _level = clamped; _barColor = col; Invalidate(); }
        }
        public LevelMeterBar()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(160, 8);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);
            using (GraphicsPath tp = StudioTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), (Height - 1f) / 2f))
            {
                g.FillPath(StudioTheme.RecessedBrush, tp);
                if (_level > 0.015f)
                {
                    float fw = Math.Max(Height, (Width - 1f) * _level);
                    using (GraphicsPath fp = StudioTheme.RoundRect(new RectangleF(0.5f, 0.5f, fw, Height - 1f), (Height - 1f) / 2f))
                    using (var fb = new SolidBrush(_barColor))
                        g.FillPath(fb, fp);
                }
                g.DrawPath(StudioTheme.HairlinePen, tp);
            }
        }
    }

    // Live centered Clevo laptop keyboard preview stage (keyboard-only public edition)
    internal sealed class KeyboardStagePreview : Control
    {
        private Color _kbColor = StudioTheme.Accent;
        private string _caption = "";
        private bool _hover = false;

        public event EventHandler KeyboardClicked;

        public KeyboardStagePreview()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Size = new Size(190, 138);
        }

        public void UpdateState(Color kbColor, string caption)
        {
            string c = caption ?? "";
            if (_kbColor != kbColor || _caption != c) { _kbColor = kbColor; _caption = c; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left && KeyboardClicked != null) KeyboardClicked(this, EventArgs.Empty); base.OnMouseClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.SidebarBg);

            using (GraphicsPath sp = StudioTheme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 10f))
            {
                using (var bg = new LinearGradientBrush(new PointF(0, 0), new PointF(0, Height), Color.FromArgb(16, 19, 26), Color.FromArgb(12, 14, 19)))
                    g.FillPath(bg, sp);
                g.DrawPath(StudioTheme.HairlinePen, sp);
            }

            RectangleF kb = new RectangleF(16f, 16f, Width - 32f, 88f);
            int kbLuma = Math.Max(_kbColor.R, Math.Max(_kbColor.G, _kbColor.B));
            if (kbLuma > 10)
            {
                using (var bloom = new SolidBrush(Color.FromArgb(Math.Min(68, kbLuma / 3), _kbColor)))
                using (GraphicsPath bp = StudioTheme.RoundRect(new RectangleF(kb.X - 5f, kb.Y - 5f, kb.Width + 10f, kb.Height + 10f), 11f))
                    g.FillPath(bloom, bp);
            }

            using (GraphicsPath kp = StudioTheme.RoundRect(kb, 7f))
            using (var deckBr = new SolidBrush(Color.FromArgb(20, 24, 33)))
            using (var deckPen = new Pen(_hover ? StudioTheme.Accent : (kbLuma > 25 ? Color.FromArgb(135, _kbColor) : StudioTheme.HairlineStrong), 1.2f))
            {
                g.FillPath(deckBr, kp);
                g.DrawPath(deckPen, kp);
            }

            RectangleF well = new RectangleF(kb.X + 8f, kb.Y + 9f, kb.Width - 16f, kb.Height - 28f);
            using (GraphicsPath wp = StudioTheme.RoundRect(well, 3f))
            using (var glowBr = new SolidBrush(kbLuma > 8 ? _kbColor : Color.FromArgb(28, 34, 46)))
                g.FillPath(glowBr, wp);

            int rows = 5;
            float rowGap = 2.6f;
            float keyH = (well.Height - rowGap * (rows + 1)) / rows;
            using (var capBr = new SolidBrush(Color.FromArgb(170, 14, 17, 24)))
            {
                for (int r = 0; r < rows; r++)
                {
                    float ry = well.Y + rowGap + r * (keyH + rowGap);
                    int cols = (r == rows - 1) ? 6 : 12;
                    float colGap = 2.3f;
                    float kw = (well.Width - colGap * (cols + 1)) / cols;
                    for (int c = 0; c < cols; c++)
                    {
                        float kx = well.X + colGap + c * (kw + colGap);
                        float wKey = kw;
                        if (r == rows - 1 && c == 2) wKey = kw * 2.2f;
                        if (r == rows - 1 && c > 2) kx += kw * 1.2f;
                        if (kx + wKey <= well.Right - 1.5f)
                            g.FillRectangle(capBr, kx, ry, wKey, keyH);
                    }
                }
            }
            using (var tpPen = new Pen(Color.FromArgb(56, 66, 86), 1f))
                g.DrawRectangle(tpPen, kb.X + kb.Width / 2f - 18f, kb.Bottom - 13f, 36f, 8f);

            string cap = _hover ? Loc.T("Клик — цвет / пауза", "Click — color / pause") : _caption;
            TextRenderer.DrawText(g, cap, StudioTheme.SmallFont, new Rectangle(10, Height - 26, Width - 20, 20),
                _hover ? StudioTheme.Accent : StudioTheme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class EqualizerCurveControl : Control
    {
        private const int SegCount = 20;
        private readonly float[] _weights = new float[AudioSpectrumMonitor.BandCount];
        private readonly float[] _spectrum = new float[AudioSpectrumMonitor.BandCount];
        private readonly float[] _peaks = new float[AudioSpectrumMonitor.BandCount];
        private readonly PointF[] _ptsCache = new PointF[AudioSpectrumMonitor.BandCount];
        private int _activeBand = -1, _hoverBand = -1;
        private bool _dragging = false;

        private static readonly SolidBrush[] LitBrushes = BuildLitBrushes();
        private static readonly SolidBrush UnlitBrush = new SolidBrush(Color.FromArgb(13, 255, 255, 255));
        private static readonly SolidBrush PeakBrush = new SolidBrush(Color.FromArgb(205, 160, 226, 255));
        private static readonly SolidBrush NodeGlowBrush = new SolidBrush(Color.FromArgb(62, StudioTheme.Accent));
        private static readonly SolidBrush NodeFillIdle = new SolidBrush(Color.FromArgb(16, 19, 26));
        private static readonly SolidBrush NodeFillActive = new SolidBrush(Color.White);
        private static readonly SolidBrush TooltipBgBrush = new SolidBrush(Color.FromArgb(234, 14, 17, 24));
        private static readonly Pen MinorGridPen = new Pen(Color.FromArgb(25, 30, 40), 1f);
        private static readonly Pen MidGridPen = new Pen(Color.FromArgb(50, 60, 78), 1f) { DashStyle = DashStyle.Custom, DashPattern = new[] { 3f, 3f } };
        private static readonly Pen HoverGuidePen = new Pen(Color.FromArgb(72, StudioTheme.Accent), 1f) { DashStyle = DashStyle.Dot };
        private static readonly Pen HaloCurvePen = new Pen(Color.FromArgb(56, StudioTheme.Accent), 6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        private static readonly Pen CoreCurvePen = new Pen(Color.FromArgb(110, 202, 255), 2.1f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        private static readonly Pen NodeRingIdle = new Pen(StudioTheme.Accent, 2f);
        private static readonly Pen NodeRingActive = new Pen(Color.White, 2f);

        private static SolidBrush[] BuildLitBrushes()
        {
            var arr = new SolidBrush[SegCount];
            for (int s = 0; s < SegCount; s++)
            {
                float t = s / (float)(SegCount - 1);
                arr[s] = new SolidBrush(Color.FromArgb((int)Math.Round(46 + t * 112), (int)Math.Round(42 + t * 102), (int)Math.Round(138 + t * 84), (int)Math.Round(226 + t * 28)));
            }
            return arr;
        }

        public event EventHandler CurveChanged;
        public float[] Weights { get { return _weights; } }

        public EqualizerCurveControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            for (int i = 0; i < _weights.Length; i++) _weights[i] = 1.0f;
            Size = new Size(588, 166);
        }

        public void SetWeights(float[] values, bool raiseEvent = false)
        {
            if (values == null) return;
            for (int i = 0; i < _weights.Length; i++) _weights[i] = Math.Max(0f, Math.Min(2.0f, i < values.Length ? values[i] : 1.0f));
            Invalidate();
            if (raiseEvent && CurveChanged != null) CurveChanged(this, EventArgs.Empty);
        }

        public void SetSpectrum(float[] bands)
        {
            if (bands == null) return;
            bool changed = false;
            for (int i = 0; i < _spectrum.Length && i < bands.Length; i++)
            {
                float val = Math.Max(0f, Math.Min(1f, bands[i]));
                if (Math.Abs(_spectrum[i] - val) > 0.006f) { _spectrum[i] = val; changed = true; }
                if (val >= _peaks[i]) { _peaks[i] = val; changed = true; }
                else if (_peaks[i] > 0.002f) { _peaks[i] = Math.Max(0f, _peaks[i] - 0.018f); changed = true; }
            }
            if (changed) Invalidate();
        }

        public void ClearSpectrum() { Array.Clear(_spectrum, 0, _spectrum.Length); Array.Clear(_peaks, 0, _peaks.Length); Invalidate(); }

        private Rectangle PlotRect() { return new Rectangle(56, 18, Math.Max(60, Width - 82), Math.Max(40, Height - 44)); }
        private PointF BandPoint(Rectangle plot, int idx) { return new PointF(plot.Left + (idx / (float)(_weights.Length - 1)) * plot.Width, plot.Bottom - (_weights[idx] / 2.0f) * plot.Height); }

        private void ApplyPointer(Point pt)
        {
            Rectangle plot = PlotRect();
            int idx = Math.Max(0, Math.Min(_weights.Length - 1, (int)Math.Round(((pt.X - plot.Left) / (double)plot.Width) * (_weights.Length - 1))));
            float w = Math.Max(0f, Math.Min(2.0f, (float)((plot.Bottom - pt.Y) / (double)plot.Height * 2.0)));
            _activeBand = idx; _hoverBand = idx;
            if (Math.Abs(_weights[idx] - w) > 0.004f) { _weights[idx] = w; Invalidate(); if (CurveChanged != null) CurveChanged(this, EventArgs.Empty); }
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _dragging = true; ApplyPointer(e.Location); } else if (e.Button == MouseButtons.Right) ResetBandAt(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) ApplyPointer(e.Location);
            else { Rectangle plot = PlotRect(); int idx = Math.Max(0, Math.Min(_weights.Length - 1, (int)Math.Round(((e.X - plot.Left) / (double)plot.Width) * (_weights.Length - 1)))); if (idx != _hoverBand) { _hoverBand = idx; Invalidate(); } }
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { _dragging = false; _activeBand = -1; Invalidate(); base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { if (!_dragging) { _hoverBand = -1; Invalidate(); } base.OnMouseLeave(e); }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { ResetBandAt(e.X); base.OnMouseDoubleClick(e); }

        private void ResetBandAt(int x)
        {
            Rectangle plot = PlotRect();
            int idx = Math.Max(0, Math.Min(_weights.Length - 1, (int)Math.Round(((x - plot.Left) / (double)plot.Width) * (_weights.Length - 1))));
            _weights[idx] = 1.0f; Invalidate(); if (CurveChanged != null) CurveChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);

            Rectangle plot = PlotRect();
            RectangleF bed = new RectangleF(plot.Left - 24, plot.Top - 8, plot.Width + 48, plot.Height + 16);

            using (GraphicsPath bgp = StudioTheme.RoundRect(bed, 8f))
            {
                using (var bgGrad = new LinearGradientBrush(new PointF(0, bed.Top), new PointF(0, bed.Bottom), Color.FromArgb(12, 15, 20), Color.FromArgb(17, 20, 27)))
                    g.FillPath(bgGrad, bgp);
                g.DrawPath(StudioTheme.HairlinePen, bgp);
            }

            for (int q = 0; q <= 4; q++) { float gy = plot.Top + (q / 4f) * plot.Height; g.DrawLine(q == 2 ? MidGridPen : MinorGridPen, plot.Left - 4, gy, plot.Right + 4, gy); }
            for (int i = 0; i < _weights.Length; i++) { float gx = plot.Left + (i / (float)(_weights.Length - 1)) * plot.Width; g.DrawLine(MinorGridPen, gx, plot.Top, gx, plot.Bottom); }

            TextRenderer.DrawText(g, "2×", StudioTheme.SmallFont, new Rectangle(0, plot.Top - 7, 26, 14), StudioTheme.TextDim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "1×", StudioTheme.SmallFont, new Rectangle(0, plot.Top + plot.Height / 2 - 7, 26, 14), StudioTheme.TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "0", StudioTheme.SmallFont, new Rectangle(0, plot.Bottom - 7, 26, 14), StudioTheme.TextDim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            float segGap = 2f;
            float segH = Math.Max(2f, (plot.Height - segGap * (SegCount - 1)) / SegCount);
            float barW = Math.Max(18f, Math.Min(36f, plot.Width / (float)(_weights.Length * 1.55f)));

            for (int i = 0; i < _weights.Length; i++)
            {
                float cx = plot.Left + (i / (float)(_weights.Length - 1)) * plot.Width;
                float bx = cx - barW / 2f;
                int litSegs = (int)Math.Round(Math.Max(0f, Math.Min(1f, _spectrum[i])) * SegCount);
                float pk = Math.Max(0f, Math.Min(1f, _peaks[i]));
                for (int s = 0; s < SegCount; s++) { float sy = plot.Bottom - (s + 1) * segH - s * segGap; g.FillRectangle(s < litSegs ? LitBrushes[s] : UnlitBrush, bx, sy, barW, segH); }
                if (pk > 0.04f) g.FillRectangle(PeakBrush, bx, plot.Bottom - pk * plot.Height - 1f, barW, 2f);
            }

            for (int i = 0; i < _weights.Length; i++) _ptsCache[i] = BandPoint(plot, i);

            using (var area = new GraphicsPath())
            {
                area.AddLine(_ptsCache[0].X, plot.Bottom, _ptsCache[0].X, _ptsCache[0].Y);
                area.AddCurve(_ptsCache, 0.36f);
                area.AddLine(_ptsCache[_ptsCache.Length - 1].X, _ptsCache[_ptsCache.Length - 1].Y, _ptsCache[_ptsCache.Length - 1].X, plot.Bottom);
                area.CloseFigure();
                using (var lgb = new LinearGradientBrush(new Point(0, plot.Top), new Point(0, plot.Bottom), Color.FromArgb(48, 56, 163, 241), Color.FromArgb(2, 56, 163, 241)))
                    g.FillPath(lgb, area);
            }

            if (_hoverBand >= 0 && _hoverBand < _ptsCache.Length) g.DrawLine(HoverGuidePen, _ptsCache[_hoverBand].X, plot.Top, _ptsCache[_hoverBand].X, plot.Bottom);
            g.DrawCurve(HaloCurvePen, _ptsCache, 0.36f);
            g.DrawCurve(CoreCurvePen, _ptsCache, 0.36f);

            for (int i = 0; i < _weights.Length; i++)
            {
                bool active = (i == _activeBand), hover = (i == _hoverBand);
                float r = active ? 6f : (hover ? 5.2f : 3.8f);
                if (active || hover) g.FillEllipse(NodeGlowBrush, _ptsCache[i].X - r - 4f, _ptsCache[i].Y - r - 4f, (r + 4f) * 2f, (r + 4f) * 2f);
                g.FillEllipse(active ? NodeFillActive : NodeFillIdle, _ptsCache[i].X - r, _ptsCache[i].Y - r, r * 2f, r * 2f);
                g.DrawEllipse(active || hover ? NodeRingActive : NodeRingIdle, _ptsCache[i].X - r, _ptsCache[i].Y - r, r * 2f, r * 2f);

                if (active || hover)
                {
                    string lbl = _weights[i].ToString("0.00", CultureInfo.InvariantCulture) + "×";
                    float tw = 46f, th = 18f, tx = Math.Max(4f, Math.Min(Width - tw - 4f, _ptsCache[i].X - tw / 2f)), ty = Math.Max(1f, _ptsCache[i].Y - 26f);
                    using (GraphicsPath tp = StudioTheme.RoundRect(new RectangleF(tx, ty, tw, th), 4f)) { g.FillPath(TooltipBgBrush, tp); g.DrawPath(StudioTheme.HairlineStrongPen, tp); }
                    TextRenderer.DrawText(g, lbl, StudioTheme.SmallFont, Rectangle.Round(new RectangleF(tx, ty, tw, th)), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                TextRenderer.DrawText(g, AudioSpectrumMonitor.BandLabels[i], StudioTheme.SmallFont, new Rectangle((int)_ptsCache[i].X - 20, plot.Bottom + 10, 40, 14),
                    hover || active ? StudioTheme.TextPrimary : StudioTheme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    internal sealed class ScreenEyedropperForm : Form
    {
        private readonly Rectangle _bounds;
        private readonly Bitmap _snapshot;
        private Point _cursor;
        private Color _hovered = Color.White;
        public Color PickedColor { get; private set; }

        public ScreenEyedropperForm()
        {
            _bounds = Screen.PrimaryScreen.Bounds;
            _snapshot = new Bitmap(_bounds.Width, _bounds.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(_snapshot))
                g.CopyFromScreen(_bounds.Left, _bounds.Top, 0, 0, _bounds.Size, CopyPixelOperation.SourceCopy);

            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = _bounds;
            TopMost = true; ShowInTaskbar = false; KeyPreview = true; DoubleBuffered = true; Cursor = Cursors.Cross;
            _cursor = new Point(_bounds.Width / 2, _bounds.Height / 2);
            UpdateHover(_cursor);
        }

        private void UpdateHover(Point pt)
        {
            int x = Math.Max(0, Math.Min(_snapshot.Width - 1, pt.X)), y = Math.Max(0, Math.Min(_snapshot.Height - 1, pt.Y));
            _cursor = new Point(x, y); _hovered = _snapshot.GetPixel(x, y); Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e) { UpdateHover(e.Location); base.OnMouseMove(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; Close(); return; }
            if (e.Button == MouseButtons.Left) { UpdateHover(e.Location); PickedColor = _hovered; DialogResult = DialogResult.OK; Close(); }
            base.OnMouseDown(e);
        }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } base.OnKeyDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(_snapshot, 0, 0);
            int boxW = 136, boxH = 54, bx = _cursor.X + 20, by = _cursor.Y + 20;
            if (bx + boxW > Width - 10) bx = _cursor.X - boxW - 20;
            if (by + boxH > Height - 10) by = _cursor.Y - boxH - 20;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath bp = StudioTheme.RoundRect(new RectangleF(bx, by, boxW, boxH), 8f))
            using (var bg = new SolidBrush(Color.FromArgb(240, 14, 17, 24)))
            { g.FillPath(bg, bp); g.DrawPath(StudioTheme.HairlineStrongPen, bp); }

            int cell = 5, gx = bx + 9, gy = by + 9;
            g.SmoothingMode = SmoothingMode.None;
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    int sx = Math.Max(0, Math.Min(_snapshot.Width - 1, _cursor.X + dx)), sy = Math.Max(0, Math.Min(_snapshot.Height - 1, _cursor.Y + dy));
                    using (var br = new SolidBrush(_snapshot.GetPixel(sx, sy)))
                        g.FillRectangle(br, gx + (dx + 3) * cell, gy + (dy + 3) * cell, cell, cell);
                }
            using (var cpen = new Pen(Color.White, 1f)) g.DrawRectangle(cpen, gx + 3 * cell, gy + 3 * cell, cell, cell);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath sp = StudioTheme.RoundRect(new RectangleF(bx + 52, by + 10, 74, 15), 4f))
            using (var sb = new SolidBrush(_hovered)) g.FillPath(sb, sp);
            TextRenderer.DrawText(g, ColorUtils.ToHex(_hovered), StudioTheme.SmallSemiFont, new Rectangle(bx + 50, by + 29, 78, 18), StudioTheme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            string hint = Loc.T("Кликните по цвету на экране  ·  Esc или ПКМ — отмена", "Click any pixel to pick color  ·  Esc or Right-click to cancel");
            int hw = 410, hh = 32;
            using (GraphicsPath hp = StudioTheme.RoundRect(new RectangleF((Width - hw) / 2f, 20, hw, hh), 8f))
            using (var hb = new SolidBrush(Color.FromArgb(232, 14, 17, 24))) { g.FillPath(hb, hp); g.DrawPath(StudioTheme.HairlineStrongPen, hp); }
            TextRenderer.DrawText(g, hint, StudioTheme.BodyFont, new Rectangle((Width - hw) / 2, 20, hw, hh), StudioTheme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void Dispose(bool disposing) { if (disposing && _snapshot != null) _snapshot.Dispose(); base.Dispose(disposing); }
    }

    internal sealed class LiveColorPickerForm : Form
    {
        private static readonly Color[] QuickSwatches =
        {
            Color.FromArgb(255, 255, 255), Color.FromArgb(255, 214, 165), Color.FromArgb(56, 218, 224), Color.FromArgb(56, 163, 241),
            Color.FromArgb(148, 108, 255), Color.FromArgb(245, 72, 108), Color.FromArgb(255, 162, 56), Color.FromArgb(72, 224, 138)
        };

        private readonly Action<Color> _onPreview;
        private double _hue, _sat, _val;
        private Color _selectedColor;
        private readonly Color _originalColor;
        private bool _draggingSv = false, _draggingHue = false, _suppressInputs = false, _confirmed = false;

        private Panel _pnlSv, _pnlHue, _pnlOld, _pnlNew;
        private Bitmap _svBmp, _hueBmp;
        private byte[] _svBuf;
        private StudioSlider _sldR, _sldG, _sldB;
        private Label _lblR, _lblG, _lblB;
        private TextBox _txtHex;

        public Color SelectedColor { get { return _selectedColor; } }

        public LiveColorPickerForm(Color initialColor, string titleHint, Action<Color> onPreview)
        {
            _originalColor = initialColor; _selectedColor = initialColor; _onPreview = onPreview;
            ColorUtils.ColorToHsv(initialColor, out _hue, out _sat, out _val);

            Text = Loc.T("Выбор цвета — ", "Pick color — ") + titleHint;
            AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(534, 412);
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterParent;
            DoubleBuffered = true; BackColor = StudioTheme.Bg; ForeColor = StudioTheme.TextPrimary; Font = StudioTheme.BodyFont;

            BuildUi(titleHint);
            RenderHueBar(); RenderSvSquareFast(); SyncControlsFromColor();
            if (_onPreview != null) _onPreview(_selectedColor);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); DwmNative.ApplyStudioFrame(Handle, true, StudioTheme.HairlineStrong, StudioTheme.SidebarBg, StudioTheme.TextPrimary); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, Width - 1, Height - 1); }
        private void DragHeader(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { DwmNative.ReleaseCapture(); DwmNative.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); } }

        private void BuildUi(string titleHint)
        {
            var hdr = new BufferedPanel { Location = new Point(1, 1), Size = new Size(ClientSize.Width - 2, 38), BackColor = StudioTheme.SidebarBg };
            hdr.MouseDown += DragHeader;
            hdr.Paint += (s, e) => e.Graphics.DrawLine(StudioTheme.HairlinePen, 0, hdr.Height - 1, hdr.Width, hdr.Height - 1);
            var lblTitle = new Label { Text = Loc.T("Выбор цвета — ", "Pick color — ") + titleHint, Location = new Point(16, 7), Size = new Size(440, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft };
            lblTitle.MouseDown += DragHeader;
            var btnX = new StudioButton { Text = "", Glyph = StudioGlyph.Close, Location = new Point(hdr.Width - 38, 5), Size = new Size(32, 28), Subtle = true, DangerHover = true, CornerRadius = 6 };
            btnX.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            hdr.Controls.AddRange(new Control[] { lblTitle, btnX });
            Controls.Add(hdr);

            int oy = 38;
            _pnlSv = new BufferedPanel { Location = new Point(18, 16 + oy), Size = new Size(228, 228), Cursor = Cursors.Cross };
            _pnlSv.Paint += (s, e) =>
            {
                if (_svBmp != null) e.Graphics.DrawImageUnscaled(_svBmp, 0, 0);
                e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, _pnlSv.ClientSize.Width - 1, _pnlSv.ClientSize.Height - 1);
                int cx = (int)Math.Round(_sat * (_pnlSv.ClientSize.Width - 1)), cy = (int)Math.Round((1.0 - _val) * (_pnlSv.ClientSize.Height - 1));
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p1 = new Pen(Color.FromArgb(200, 0, 0, 0), 2.5f))
                using (var p2 = new Pen(Color.White, 1.6f)) { e.Graphics.DrawEllipse(p1, cx - 7, cy - 7, 14, 14); e.Graphics.DrawEllipse(p2, cx - 6, cy - 6, 12, 12); }
            };
            _pnlSv.MouseDown += (s, e) => { _draggingSv = true; UpdateSvFromPoint(e.Location); };
            _pnlSv.MouseMove += (s, e) => { if (_draggingSv) UpdateSvFromPoint(e.Location); };
            _pnlSv.MouseUp += (s, e) => { _draggingSv = false; };
            Controls.Add(_pnlSv);

            _pnlHue = new BufferedPanel { Location = new Point(256, 16 + oy), Size = new Size(24, 228), Cursor = Cursors.Hand };
            _pnlHue.Paint += (s, e) =>
            {
                if (_hueBmp != null) e.Graphics.DrawImageUnscaled(_hueBmp, 0, 0);
                e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, _pnlHue.ClientSize.Width - 1, _pnlHue.ClientSize.Height - 1);
                int hy = (int)Math.Round((_hue / 360.0) * (_pnlHue.ClientSize.Height - 1));
                using (var p = new Pen(Color.White, 2f)) using (var pb = new Pen(Color.Black, 1f))
                { e.Graphics.DrawRectangle(pb, 0, hy - 3, _pnlHue.ClientSize.Width - 1, 6); e.Graphics.DrawRectangle(p, 1, hy - 2, _pnlHue.ClientSize.Width - 3, 4); }
            };
            _pnlHue.MouseDown += (s, e) => { _draggingHue = true; UpdateHueFromY(e.Y); };
            _pnlHue.MouseMove += (s, e) => { if (_draggingHue) UpdateHueFromY(e.Y); };
            _pnlHue.MouseUp += (s, e) => { _draggingHue = false; };
            Controls.Add(_pnlHue);

            int rx = 298, rw = 218;
            Controls.Add(new Label { Text = Loc.T("Было / стало", "Before / after"), Location = new Point(rx, 13 + oy), Size = new Size(140, 18), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont });
            _pnlOld = new Panel { Location = new Point(rx, 34 + oy), Size = new Size(106, 36), BackColor = _originalColor };
            _pnlOld.Paint += (s, e) => e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, _pnlOld.Width - 1, _pnlOld.Height - 1);
            _pnlNew = new Panel { Location = new Point(rx + 112, 34 + oy), Size = new Size(106, 36), BackColor = _selectedColor };
            _pnlNew.Paint += (s, e) => e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, _pnlNew.Width - 1, _pnlNew.Height - 1);
            Controls.Add(_pnlOld); Controls.Add(_pnlNew);

            _sldR = MakeRgbSlider(rx, 84 + oy, rw, "R", Color.FromArgb(245, 118, 122), out _lblR);
            _sldG = MakeRgbSlider(rx, 116 + oy, rw, "G", Color.FromArgb(120, 224, 148), out _lblG);
            _sldB = MakeRgbSlider(rx, 148 + oy, rw, "B", Color.FromArgb(112, 182, 250), out _lblB);

            Controls.Add(new Label { Text = "HEX", Location = new Point(rx, 187 + oy), Size = new Size(34, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.BodySemiFont, TextAlign = ContentAlignment.MiddleLeft });
            var hexWrap = new BufferedPanel { Location = new Point(rx + 36, 184 + oy), Size = new Size(92, 28), BackColor = StudioTheme.Surface };
            hexWrap.Paint += (s, e) => e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, hexWrap.Width - 1, hexWrap.Height - 1);
            _txtHex = new TextBox { Location = new Point(7, 5), Size = new Size(78, 20), BackColor = StudioTheme.Surface, ForeColor = StudioTheme.TextPrimary, BorderStyle = BorderStyle.None, Font = StudioTheme.BodySemiFont };
            _txtHex.TextChanged += (s, e) =>
            {
                if (_suppressInputs) return;
                string txt = _txtHex.Text.Trim().TrimStart('#');
                int val;
                if (txt.Length == 6 && int.TryParse(txt, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out val))
                    SetColorFromInputs(Color.FromArgb((val >> 16) & 0xFF, (val >> 8) & 0xFF, val & 0xFF));
            };
            hexWrap.Controls.Add(_txtHex);
            Controls.Add(hexWrap);

            var btnDropper = new StudioButton { Text = Loc.T("Пипетка", "Picker"), Glyph = StudioGlyph.Dropper, Location = new Point(rx + 134, 184 + oy), Size = new Size(84, 28), Font = StudioTheme.SmallSemiFont, CornerRadius = 6 };
            btnDropper.Click += (s, e) => RunEyedropper();
            Controls.Add(btnDropper);

            Controls.Add(new Label { Text = Loc.T("Быстрые цвета", "Quick colors"), Location = new Point(18, 254 + oy), Size = new Size(140, 18), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont });
            int swGap = 8, swW = (498 - swGap * (QuickSwatches.Length - 1)) / QuickSwatches.Length;
            for (int i = 0; i < QuickSwatches.Length; i++)
            {
                Color c = QuickSwatches[i];
                var swBtn = new StudioButton { Text = "", Location = new Point(18 + i * (swW + swGap), 276 + oy), Size = new Size(swW, 24), CustomFill = c, CornerRadius = 5 };
                swBtn.Click += (s, e) => SetColorFromInputs(c);
                Controls.Add(swBtn);
            }

            Controls.Add(new Label { Text = Loc.T("Цвет клавиатуры обновляется плавно в фоне при перетаскивании.", "Keyboard color updates smoothly in the background while dragging."), Location = new Point(18, 307 + oy), Size = new Size(498, 16), ForeColor = StudioTheme.TextDim, Font = StudioTheme.SmallFont });

            var btnOk = new StudioButton { Text = Loc.T("Применить цвет", "Apply color"), Location = new Point(18, 328 + oy), Size = new Size(344, 34), Primary = true };
            btnOk.Click += (s, e) => { _confirmed = true; if (_onPreview != null) _onPreview(_selectedColor); DialogResult = DialogResult.OK; Close(); };
            var btnCancel = new StudioButton { Text = Loc.T("Отмена", "Cancel"), Location = new Point(372, 328 + oy), Size = new Size(144, 34) };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.AddRange(new Control[] { btnOk, btnCancel });
        }

        private StudioSlider MakeRgbSlider(int x, int y, int w, string label, Color accent, out Label lblVal)
        {
            Controls.Add(new Label { Text = label, Location = new Point(x, y + 2), Size = new Size(18, 20), ForeColor = accent, Font = StudioTheme.BodySemiFont });
            var sld = new StudioSlider { Location = new Point(x + 22, y), Size = new Size(w - 58, 24), Minimum = 0, Maximum = 255, AccentColor = accent };
            var valLbl = new Label { Text = "0", Location = new Point(x + w - 34, y + 2), Size = new Size(34, 20), ForeColor = StudioTheme.TextPrimary, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleRight };
            lblVal = valLbl;
            sld.ValueChanged += (s, e) => { valLbl.Text = sld.Value.ToString(); if (!_suppressInputs) SetColorFromInputs(Color.FromArgb(_sldR.Value, _sldG.Value, _sldB.Value)); };
            Controls.Add(sld); Controls.Add(valLbl);
            return sld;
        }

        private void RunEyedropper()
        {
            Form owner = Owner; Hide(); if (owner != null) owner.Hide(); Application.DoEvents(); Thread.Sleep(110);
            try { using (var drop = new ScreenEyedropperForm()) { if (drop.ShowDialog() == DialogResult.OK) SetColorFromInputs(drop.PickedColor); } }
            finally { if (owner != null) owner.Show(); Show(); Activate(); }
        }

        private void SetColorFromInputs(Color c)
        {
            _selectedColor = c; ColorUtils.ColorToHsv(c, out _hue, out _sat, out _val);
            RenderSvSquareFast(); _pnlHue.Invalidate(); _pnlSv.Invalidate(); SyncControlsFromColor();
            if (_onPreview != null) _onPreview(_selectedColor);
        }

        private void UpdateSvFromPoint(Point pt)
        {
            double sat = Math.Max(0.0, Math.Min(1.0, pt.X / (double)Math.Max(1, _pnlSv.ClientSize.Width - 1)));
            double val = 1.0 - Math.Max(0.0, Math.Min(1.0, pt.Y / (double)Math.Max(1, _pnlSv.ClientSize.Height - 1)));
            if (Math.Abs(sat - _sat) < 0.002 && Math.Abs(val - _val) < 0.002) return;
            _sat = sat; _val = val; _selectedColor = ColorUtils.HsvToColor(_hue, _sat, _val);
            _pnlSv.Invalidate(); SyncControlsFromColor();
            if (_onPreview != null) _onPreview(_selectedColor);
        }

        private void UpdateHueFromY(int y)
        {
            double hue = Math.Max(0.0, Math.Min(359.99, (y / (double)Math.Max(1, _pnlHue.ClientSize.Height - 1)) * 360.0));
            if (Math.Abs(hue - _hue) < 0.2) return;
            _hue = hue; _selectedColor = ColorUtils.HsvToColor(_hue, _sat, _val);
            RenderSvSquareFast(); _pnlHue.Invalidate(); _pnlSv.Invalidate(); SyncControlsFromColor();
            if (_onPreview != null) _onPreview(_selectedColor);
        }

        private void SyncControlsFromColor()
        {
            _suppressInputs = true;
            _sldR.Value = _selectedColor.R; _lblR.Text = _selectedColor.R.ToString();
            _sldG.Value = _selectedColor.G; _lblG.Text = _selectedColor.G.ToString();
            _sldB.Value = _selectedColor.B; _lblB.Text = _selectedColor.B.ToString();
            string hex = ColorUtils.ToHex(_selectedColor);
            if (_txtHex.Text != hex) _txtHex.Text = hex;
            if (_pnlNew.BackColor != _selectedColor) _pnlNew.BackColor = _selectedColor;
            _suppressInputs = false;
        }

        private void RenderHueBar()
        {
            int w = _pnlHue.ClientSize.Width, h = _pnlHue.ClientSize.Height;
            if (_hueBmp != null) _hueBmp.Dispose();
            _hueBmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            var bd = _hueBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = Math.Abs(bd.Stride); byte[] buf = new byte[stride * h];
                for (int y = 0; y < h; y++)
                {
                    Color c = ColorUtils.HsvToColor((y / (double)(h - 1)) * 360.0, 1.0, 1.0);
                    int row = y * stride;
                    for (int x = 0; x < w; x++) { int idx = row + x * 3; buf[idx] = c.B; buf[idx + 1] = c.G; buf[idx + 2] = c.R; }
                }
                Marshal.Copy(buf, 0, bd.Scan0, buf.Length);
            }
            finally { _hueBmp.UnlockBits(bd); }
        }

        private void RenderSvSquareFast()
        {
            int w = _pnlSv.ClientSize.Width, h = _pnlSv.ClientSize.Height;
            if (_svBmp == null || _svBmp.Width != w || _svBmp.Height != h) { if (_svBmp != null) _svBmp.Dispose(); _svBmp = new Bitmap(w, h, PixelFormat.Format24bppRgb); _svBuf = null; }
            Color pure = ColorUtils.HsvToColor(_hue, 1.0, 1.0);
            float pr = pure.R, pg = pure.G, pb = pure.B;
            var bd = _svBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = Math.Abs(bd.Stride);
                if (_svBuf == null || _svBuf.Length != stride * h) _svBuf = new byte[stride * h];
                float invW = 1f / Math.Max(1, w - 1), invH = 1f / Math.Max(1, h - 1);
                for (int y = 0; y < h; y++)
                {
                    float v = 1f - y * invH, baseR = 255f * v;
                    float dR = (pr - 255f) * v * invW, dG = (pg - 255f) * v * invW, dB = (pb - 255f) * v * invW;
                    float cr = baseR, cg = baseR, cb = baseR; int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        int idx = row + x * 3;
                        _svBuf[idx] = (byte)(cb < 0 ? 0 : (cb > 255 ? 255 : cb));
                        _svBuf[idx + 1] = (byte)(cg < 0 ? 0 : (cg > 255 ? 255 : cg));
                        _svBuf[idx + 2] = (byte)(cr < 0 ? 0 : (cr > 255 ? 255 : cr));
                        cr += dR; cg += dG; cb += dB;
                    }
                }
                Marshal.Copy(_svBuf, 0, bd.Scan0, _svBuf.Length);
            }
            finally { _svBmp.UnlockBits(bd); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_confirmed && _onPreview != null) _onPreview(_originalColor);
            if (_svBmp != null) _svBmp.Dispose(); if (_hueBmp != null) _hueBmp.Dispose();
            base.OnFormClosing(e);
        }
    }

    internal sealed class ScreenRegionSelectorForm : Form
    {
        private readonly Rectangle _screenBounds;
        private readonly Bitmap _snapshot;
        private bool _dragging = false;
        private Point _startPt;
        private Rectangle _selRect = Rectangle.Empty;
        public RectangleF SelectedNormalized { get; private set; }

        public ScreenRegionSelectorForm(RectangleF currentNorm)
        {
            _screenBounds = Screen.PrimaryScreen.Bounds; SelectedNormalized = currentNorm;
            _snapshot = new Bitmap(_screenBounds.Width, _screenBounds.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(_snapshot)) g.CopyFromScreen(_screenBounds.Left, _screenBounds.Top, 0, 0, _screenBounds.Size, CopyPixelOperation.SourceCopy);
            if (currentNorm.Width > 0.01f && currentNorm.Height > 0.01f)
                _selRect = new Rectangle((int)Math.Round(currentNorm.X * _screenBounds.Width), (int)Math.Round(currentNorm.Y * _screenBounds.Height),
                    (int)Math.Round(currentNorm.Width * _screenBounds.Width), (int)Math.Round(currentNorm.Height * _screenBounds.Height));
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = _screenBounds;
            TopMost = true; ShowInTaskbar = false; KeyPreview = true; DoubleBuffered = true; Cursor = Cursors.Cross;
        }

        private Rectangle MakeRect(Point a, Point b)
        {
            int x1 = Math.Max(0, Math.Min(_screenBounds.Width, Math.Min(a.X, b.X))), y1 = Math.Max(0, Math.Min(_screenBounds.Height, Math.Min(a.Y, b.Y)));
            int x2 = Math.Max(0, Math.Min(_screenBounds.Width, Math.Max(a.X, b.X))), y2 = Math.Max(0, Math.Min(_screenBounds.Height, Math.Max(a.Y, b.Y)));
            return new Rectangle(x1, y1, x2 - x1, y2 - y1);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; Close(); return; }
            if (e.Button == MouseButtons.Left) { _dragging = true; _startPt = e.Location; _selRect = new Rectangle(e.X, e.Y, 0, 0); Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (_dragging) { _selRect = MakeRect(_startPt, e.Location); Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging && e.Button == MouseButtons.Left)
            {
                _dragging = false; _selRect = MakeRect(_startPt, e.Location);
                if (_selRect.Width >= 16 && _selRect.Height >= 16)
                {
                    SelectedNormalized = new RectangleF(_selRect.X / (float)_screenBounds.Width, _selRect.Y / (float)_screenBounds.Height,
                        _selRect.Width / (float)_screenBounds.Width, _selRect.Height / (float)_screenBounds.Height);
                    DialogResult = DialogResult.OK; Close();
                }
                else Invalidate();
            }
            base.OnMouseUp(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return; }
            if (e.KeyCode == Keys.Enter && _selRect.Width >= 16 && _selRect.Height >= 16)
            {
                SelectedNormalized = new RectangleF(_selRect.X / (float)_screenBounds.Width, _selRect.Y / (float)_screenBounds.Height,
                    _selRect.Width / (float)_screenBounds.Width, _selRect.Height / (float)_screenBounds.Height);
                DialogResult = DialogResult.OK; Close(); return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(_snapshot, 0, 0);
            using (var dim = new SolidBrush(Color.FromArgb(148, 10, 12, 16))) g.FillRectangle(dim, ClientRectangle);
            if (_selRect.Width > 0 && _selRect.Height > 0)
            {
                g.DrawImage(_snapshot, _selRect, _selRect, GraphicsUnit.Pixel);
                using (var border = new Pen(StudioTheme.Accent, 2f)) { if (!_dragging) border.DashStyle = DashStyle.Dash; g.DrawRectangle(border, _selRect); }
                using (var cpen = new Pen(Color.White, 2.5f))
                {
                    int c = Math.Min(10, Math.Min(_selRect.Width / 2, _selRect.Height / 2));
                    g.DrawLine(cpen, _selRect.Left, _selRect.Top, _selRect.Left + c, _selRect.Top); g.DrawLine(cpen, _selRect.Left, _selRect.Top, _selRect.Left, _selRect.Top + c);
                    g.DrawLine(cpen, _selRect.Right, _selRect.Top, _selRect.Right - c, _selRect.Top); g.DrawLine(cpen, _selRect.Right, _selRect.Top, _selRect.Right, _selRect.Top + c);
                    g.DrawLine(cpen, _selRect.Left, _selRect.Bottom, _selRect.Left + c, _selRect.Bottom); g.DrawLine(cpen, _selRect.Left, _selRect.Bottom, _selRect.Left, _selRect.Bottom - c);
                    g.DrawLine(cpen, _selRect.Right, _selRect.Bottom, _selRect.Right - c, _selRect.Bottom); g.DrawLine(cpen, _selRect.Right, _selRect.Bottom, _selRect.Right, _selRect.Bottom - c);
                }
                string sizeTxt = _selRect.Width + " × " + _selRect.Height + " px";
                int bw = 114, bh = 24, bx = Math.Max(8, Math.Min(Width - bw - 8, _selRect.X)), by = _selRect.Y > bh + 12 ? (_selRect.Y - bh - 6) : (_selRect.Y + 8);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath bp = StudioTheme.RoundRect(new RectangleF(bx, by, bw, bh), 5f))
                using (var bb = new SolidBrush(Color.FromArgb(232, 14, 17, 24)))
                using (var bpen = new Pen(StudioTheme.Accent, 1f)) { g.FillPath(bb, bp); g.DrawPath(bpen, bp); }
                TextRenderer.DrawText(g, sizeTxt, StudioTheme.SmallSemiFont, new Rectangle(bx, by, bw, bh), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            string hint = Loc.T("Выделите область экрана мышью  ·  Enter — подтвердить  ·  Esc / ПКМ — отмена", "Drag to select region  ·  Enter to confirm  ·  Esc / Right-click to cancel");
            int hw = 510, hh = 34, hx = (Width - hw) / 2, hy = 24;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath hp = StudioTheme.RoundRect(new RectangleF(hx, hy, hw, hh), 8f))
            using (var hb = new SolidBrush(Color.FromArgb(232, 14, 17, 24))) { g.FillPath(hb, hp); g.DrawPath(StudioTheme.HairlineStrongPen, hp); }
            TextRenderer.DrawText(g, hint, StudioTheme.BodyFont, new Rectangle(hx, hy, hw, hh), StudioTheme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        protected override void Dispose(bool disposing) { if (disposing && _snapshot != null) _snapshot.Dispose(); base.Dispose(disposing); }
    }

    internal enum UnsavedChoice { Cancel = 0, SaveAndExit = 1, DiscardAndExit = 2 }

    internal sealed class UnsavedChangesDialog : Form
    {
        public UnsavedChoice Choice { get; private set; }
        public UnsavedChangesDialog()
        {
            Choice = UnsavedChoice.Cancel;
            Text = Loc.T("Несохранённые настройки", "Unsaved settings");
            AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(446, 174);
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterParent;
            DoubleBuffered = true; BackColor = StudioTheme.Bg; ForeColor = StudioTheme.TextPrimary; Font = StudioTheme.BodyFont;

            var hdr = new BufferedPanel { Location = new Point(1, 1), Size = new Size(ClientSize.Width - 2, 38), BackColor = StudioTheme.SidebarBg };
            hdr.Paint += (s, e) => e.Graphics.DrawLine(StudioTheme.HairlinePen, 0, hdr.Height - 1, hdr.Width, hdr.Height - 1);
            hdr.Controls.Add(new Label { Text = Loc.T("Несохранённые настройки", "Unsaved settings"), Location = new Point(16, 7), Size = new Size(340, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft });
            var btnX = new StudioButton { Text = "", Glyph = StudioGlyph.Close, Location = new Point(hdr.Width - 38, 5), Size = new Size(32, 28), Subtle = true, DangerHover = true, CornerRadius = 6 };
            btnX.Click += (s, e) => { Choice = UnsavedChoice.Cancel; Close(); };
            hdr.Controls.Add(btnX); Controls.Add(hdr);

            Controls.Add(new Label
            {
                Text = Loc.T("Автосохранение выключено, и в программе есть несохранённые изменения. Сохранить их перед выходом?", "Auto-save is off and you have unsaved changes. Save them before exiting?"),
                Location = new Point(18, 52), Size = new Size(410, 48), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.BodyFont
            });

            var btnSave = new StudioButton { Text = Loc.T("Сохранить и выйти", "Save & exit"), Location = new Point(18, 118), Size = new Size(166, 36), Primary = true };
            btnSave.Click += (s, e) => { Choice = UnsavedChoice.SaveAndExit; Close(); };
            var btnDiscard = new StudioButton { Text = Loc.T("Без сохранения", "Exit without saving"), Location = new Point(194, 118), Size = new Size(134, 36) };
            btnDiscard.Click += (s, e) => { Choice = UnsavedChoice.DiscardAndExit; Close(); };
            var btnCancel = new StudioButton { Text = Loc.T("Отмена", "Cancel"), Location = new Point(338, 118), Size = new Size(90, 36), Subtle = true };
            btnCancel.Click += (s, e) => { Choice = UnsavedChoice.Cancel; Close(); };
            Controls.AddRange(new Control[] { btnSave, btnDiscard, btnCancel });
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); DwmNative.ApplyStudioFrame(Handle, true, StudioTheme.HairlineStrong, StudioTheme.SidebarBg, StudioTheme.TextPrimary); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, Width - 1, Height - 1); }
    }

    internal sealed class RenameDialog : Form
    {
        private readonly TextBox _txt;
        public string ResultText { get; private set; }
        public RenameDialog(string title, string currentValue)
        {
            ResultText = currentValue; Text = title;
            AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(380, 152);
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterParent;
            DoubleBuffered = true; BackColor = StudioTheme.Bg; ForeColor = StudioTheme.TextPrimary; Font = StudioTheme.BodyFont;

            var hdr = new BufferedPanel { Location = new Point(1, 1), Size = new Size(ClientSize.Width - 2, 36), BackColor = StudioTheme.SidebarBg };
            hdr.Paint += (s, e) => e.Graphics.DrawLine(StudioTheme.HairlinePen, 0, hdr.Height - 1, hdr.Width, hdr.Height - 1);
            hdr.Controls.Add(new Label { Text = title, Location = new Point(14, 6), Size = new Size(300, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft });
            var btnX = new StudioButton { Text = "", Glyph = StudioGlyph.Close, Location = new Point(hdr.Width - 36, 4), Size = new Size(30, 28), Subtle = true, DangerHover = true, CornerRadius = 6 };
            btnX.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            hdr.Controls.Add(btnX); Controls.Add(hdr);

            var wrap = new BufferedPanel { Location = new Point(18, 52), Size = new Size(344, 34), BackColor = StudioTheme.Surface };
            wrap.Paint += (s, e) => e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, wrap.Width - 1, wrap.Height - 1);
            _txt = new TextBox { Text = currentValue ?? "", Location = new Point(8, 7), Size = new Size(328, 22), BackColor = StudioTheme.Surface, ForeColor = StudioTheme.TextPrimary, BorderStyle = BorderStyle.None, Font = StudioTheme.BodyFont, MaxLength = 24 };
            _txt.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Confirm(); } else if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
            wrap.Controls.Add(_txt); Controls.Add(wrap);

            var btnOk = new StudioButton { Text = Loc.T("Сохранить имя", "Save name"), Location = new Point(18, 100), Size = new Size(218, 34), Primary = true };
            btnOk.Click += (s, e) => Confirm();
            var btnCancel = new StudioButton { Text = Loc.T("Отмена", "Cancel"), Location = new Point(246, 100), Size = new Size(116, 34) };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.AddRange(new Control[] { btnOk, btnCancel });
        }
        private void Confirm() { string trimmed = (_txt.Text ?? "").Trim(); if (trimmed.Length == 0) return; ResultText = trimmed; DialogResult = DialogResult.OK; Close(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); DwmNative.ApplyStudioFrame(Handle, true, StudioTheme.HairlineStrong, StudioTheme.SidebarBg, StudioTheme.TextPrimary); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); _txt.Focus(); _txt.SelectAll(); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, Width - 1, Height - 1); }
    }

    // Interactive GitHub Release Auto-Updater Dialog (only downloads when user explicitly clicks Update!)
    internal sealed class UpdateDialog : Form
    {
        private readonly UpdateCheckResult _info;
        private readonly LevelMeterBar _progressBar;
        private readonly Label _lblStatus;
        private readonly StudioButton _btnInstall;
        private readonly StudioButton _btnCancel;
        private volatile bool _downloading = false;
        private volatile bool _cancelled = false;

        public bool ReadyToRestart { get; private set; }
        public string StagedExePath { get; private set; }

        public UpdateDialog(UpdateCheckResult info)
        {
            _info = info;
            Text = Loc.T("Доступно обновление", "Update available");
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(496, 336);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            DoubleBuffered = true;
            BackColor = StudioTheme.Bg;
            ForeColor = StudioTheme.TextPrimary;
            Font = StudioTheme.BodyFont;

            var hdr = new BufferedPanel { Location = new Point(1, 1), Size = new Size(ClientSize.Width - 2, 40), BackColor = StudioTheme.SidebarBg };
            hdr.MouseDown += DragHeader;
            hdr.Paint += (s, e) => e.Graphics.DrawLine(StudioTheme.HairlinePen, 0, hdr.Height - 1, hdr.Width, hdr.Height - 1);
            var lblH = new Label { Text = Loc.T("Доступно обновление Clevo Keyboard Studio", "Clevo Keyboard Studio update available"), Location = new Point(16, 8), Size = new Size(420, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft };
            lblH.MouseDown += DragHeader;
            var btnX = new StudioButton { Text = "", Glyph = StudioGlyph.Close, Location = new Point(hdr.Width - 38, 6), Size = new Size(32, 28), Subtle = true, DangerHover = true, CornerRadius = 6 };
            btnX.Click += (s, e) => { _cancelled = true; Close(); };
            hdr.Controls.AddRange(new Control[] { lblH, btnX });
            Controls.Add(hdr);

            string sizeStr = info.AssetSize > 0 ? (" · " + Math.Max(1, info.AssetSize / 1024) + " KB") : "";
            Controls.Add(new Label
            {
                Text = Loc.T("Текущая версия: v", "Current: v") + AppInfo.CurrentVersion + "   →   " + Loc.T("Новая: ", "Latest: ") + info.LatestTag + sizeStr,
                Location = new Point(18, 52), Size = new Size(460, 22), Font = StudioTheme.BodySemiFont, ForeColor = StudioTheme.Accent
            });

            var notesWrap = new BufferedPanel { Location = new Point(18, 82), Size = new Size(460, 146), BackColor = StudioTheme.RecessedBg };
            notesWrap.Paint += (s, e) => e.Graphics.DrawRectangle(StudioTheme.HairlinePen, 0, 0, notesWrap.Width - 1, notesWrap.Height - 1);
            string notes = string.IsNullOrWhiteSpace(info.ReleaseNotes) ? Loc.T("Описание релиза доступно на странице GitHub.", "See release notes on GitHub.") : info.ReleaseNotes.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            int lineCnt = notes.Split('\n').Length;
            var txtNotes = new TextBox
            {
                Text = notes, Location = new Point(10, 10), Size = new Size(440, 126),
                Multiline = true, ReadOnly = true, TabStop = false,
                ScrollBars = (lineCnt > 7 || notes.Length > 320) ? ScrollBars.Vertical : ScrollBars.None,
                BorderStyle = BorderStyle.None,
                BackColor = StudioTheme.RecessedBg, ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont
            };
            txtNotes.HandleCreated += (s, e) => DwmNative.ApplyDarkScrollbars(txtNotes.Handle);
            notesWrap.Controls.Add(txtNotes);
            Controls.Add(notesWrap);

            _lblStatus = new Label
            {
                Text = !string.IsNullOrEmpty(info.DownloadUrl)
                    ? Loc.T("Нажмите «Обновить», чтобы скачать новую версию и перезапустить программу.", "Click Update to download the new version and restart automatically.")
                    : Loc.T("Прямой .exe-файл не найден в релизе — откройте страницу GitHub.", "No .exe asset found in this release — open GitHub to download."),
                Location = new Point(18, 238), Size = new Size(460, 20), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont
            };
            _progressBar = new LevelMeterBar { Location = new Point(18, 264), Size = new Size(460, 8) };
            Controls.AddRange(new Control[] { _lblStatus, _progressBar });

            _btnInstall = new StudioButton
            {
                Text = Loc.T("Скачать и обновить", "Download & update"),
                Glyph = StudioGlyph.Download,
                Location = new Point(18, 286), Size = new Size(204, 34),
                Primary = true,
                Enabled = !string.IsNullOrEmpty(info.DownloadUrl)
            };
            _btnInstall.Click += (s, e) => StartDownload();

            var btnGh = new StudioButton { Text = "GitHub", Location = new Point(232, 286), Size = new Size(116, 34) };
            btnGh.Click += (s, e) => { try { Process.Start(new ProcessStartInfo(info.HtmlUrl ?? AppInfo.ReleasesPageUrl) { UseShellExecute = true }); } catch { } };

            _btnCancel = new StudioButton { Text = Loc.T("Позже", "Later"), Location = new Point(358, 286), Size = new Size(120, 34), Subtle = true };
            _btnCancel.Click += (s, e) => { _cancelled = true; Close(); };

            Controls.AddRange(new Control[] { _btnInstall, btnGh, _btnCancel });
        }

        private void DragHeader(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { DwmNative.ReleaseCapture(); DwmNative.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); DwmNative.ApplyStudioFrame(Handle, true, StudioTheme.HairlineStrong, StudioTheme.SidebarBg, StudioTheme.TextPrimary); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); ActiveControl = _btnInstall.Enabled ? (Control)_btnInstall : _btnCancel; }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, Width - 1, Height - 1); }

        private void StartDownload()
        {
            if (_downloading || string.IsNullOrEmpty(_info.DownloadUrl)) return;
            _downloading = true;
            _cancelled = false;
            _btnInstall.Enabled = false;
            _btnCancel.Text = Loc.T("Отмена", "Cancel");
            _lblStatus.Text = Loc.T("Подключение к GitHub...", "Connecting to GitHub...");
            _lblStatus.ForeColor = StudioTheme.Accent;

            string exeDir = Path.GetDirectoryName(Application.ExecutablePath) ?? Path.GetTempPath();
            string staged = Path.Combine(exeDir, "ClevoKeyboardStudio.update.exe");
            // Check write permission in exeDir; fallback to Temp if read-only
            try { File.WriteAllBytes(staged, new byte[0]); File.Delete(staged); }
            catch { staged = Path.Combine(Path.GetTempPath(), "ClevoKeyboardStudio.update.exe"); }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err;
                bool ok = GitHubUpdater.DownloadToFile(
                    _info.DownloadUrl, staged, _info.AssetSize,
                    (pct, rec, tot) =>
                    {
                        if (IsDisposed) return;
                        try
                        {
                            BeginInvoke((Action)(() =>
                            {
                                if (IsDisposed) return;
                                float frac = pct >= 0 ? (pct / 100f) : 0.5f;
                                _progressBar.SetLevel(frac, StudioTheme.Accent);
                                string kbRec = (rec / 1024) + " KB";
                                string kbTot = tot > 0 ? (" / " + (tot / 1024) + " KB") : "";
                                _lblStatus.Text = Loc.T("Загрузка: ", "Downloading: ") + kbRec + kbTot + (pct >= 0 ? (" (" + pct + "%)") : "");
                            }));
                        }
                        catch { }
                    },
                    () => _cancelled,
                    out err);

                if (IsDisposed) return;
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        _downloading = false;
                        if (ok)
                        {
                            _progressBar.SetLevel(1f, StudioTheme.StatusOk);
                            _lblStatus.Text = Loc.T("Загрузка завершена — перезапуск...", "Download complete — restarting...");
                            _lblStatus.ForeColor = StudioTheme.StatusOk;
                            StagedExePath = staged;
                            ReadyToRestart = true;
                            DialogResult = DialogResult.OK;
                            Close();
                        }
                        else
                        {
                            _btnInstall.Enabled = true;
                            _btnCancel.Text = Loc.T("Позже", "Later");
                            _lblStatus.ForeColor = _cancelled ? StudioTheme.TextMuted : StudioTheme.Danger;
                            _lblStatus.Text = _cancelled ? Loc.T("Загрузка отменена.", "Download cancelled.") : (Loc.T("Ошибка: ", "Error: ") + err);
                            _progressBar.SetLevel(0f, StudioTheme.Accent);
                        }
                    }));
                }
                catch { }
            });
        }
    }

    // Bilingual interactive visual keyboard per-key color map editor
    internal sealed class KeyColorMapForm : Form
    {
        private sealed class KeyCapDef { public int Vk; public string Label; public string Name; public RectangleF Rect; }

        private static readonly Color[] QuickSwatches =
        {
            Color.FromArgb(245, 72, 108), Color.FromArgb(255, 158, 56), Color.FromArgb(248, 224, 72), Color.FromArgb(72, 224, 138),
            Color.FromArgb(56, 216, 224), Color.FromArgb(56, 163, 241), Color.FromArgb(148, 108, 255), Color.FromArgb(255, 255, 255)
        };

        private readonly Dictionary<int, Color> _map;
        private readonly Action<Color> _livePreviewKb;
        private readonly List<KeyCapDef> _keys = new List<KeyCapDef>();
        private BufferedPanel _board;
        private int _selectedVk = 0x57, _hoverVk = 0;
        private Label _lblSelectedKey, _lblCount;
        private Panel _pnlSelectedSwatch;
        private StudioButton _btnClearKey;
        private StudioSegmented _segFallback;

        public Dictionary<int, Color> ResultMap { get { return _map; } }
        public int UnmappedFallbackMode { get; private set; }

        public KeyColorMapForm(IDictionary<int, Color> existingMap, int fallbackMode, Action<Color> livePreviewKb)
        {
            _map = existingMap != null ? new Dictionary<int, Color>(existingMap) : new Dictionary<int, Color>();
            UnmappedFallbackMode = Math.Max(0, Math.Min(2, fallbackMode));
            _livePreviewKb = livePreviewKb;

            Text = Loc.T("Цвета по клавишам", "Per-key colors");
            AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(836, 466);
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true; DoubleBuffered = true; BackColor = StudioTheme.Bg; ForeColor = StudioTheme.TextPrimary; Font = StudioTheme.BodyFont;

            BuildKeyboardLayout(); BuildUi(); UpdateInspector();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); DwmNative.ApplyStudioFrame(Handle, true, StudioTheme.HairlineStrong, StudioTheme.SidebarBg, StudioTheme.TextPrimary); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, Width - 1, Height - 1); }
        private void DragHeader(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { DwmNative.ReleaseCapture(); DwmNative.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); } }

        private void AddRow(float y, float h, float unit, float gap, object[][] defs)
        {
            float x = 14f;
            for (int i = 0; i < defs.Length; i++)
            {
                int vk = (int)defs[i][0]; string lbl = (string)defs[i][1];
                float wUnits = Convert.ToSingle(defs[i][2], CultureInfo.InvariantCulture);
                string fullName = defs[i].Length > 3 ? (string)defs[i][3] : lbl;
                float w = wUnits * unit + Math.Max(0f, wUnits - 1f) * gap;
                if (vk > 0) _keys.Add(new KeyCapDef { Vk = vk, Label = lbl, Name = fullName, Rect = new RectangleF(x, y, w, h) });
                x += w + gap;
            }
        }

        private void BuildKeyboardLayout()
        {
            float u = 47f, g = 5f, h = 38f;
            AddRow(12f, 30f, u, g, new object[][] {
                new object[] { 0x1B, "Esc", 1.0f, "Escape" }, new object[] { 0, "", 0.35f },
                new object[] { 0x70, "F1", 0.92f }, new object[] { 0x71, "F2", 0.92f }, new object[] { 0x72, "F3", 0.92f }, new object[] { 0x73, "F4", 0.92f }, new object[] { 0, "", 0.28f },
                new object[] { 0x74, "F5", 0.92f }, new object[] { 0x75, "F6", 0.92f }, new object[] { 0x76, "F7", 0.92f }, new object[] { 0x77, "F8", 0.92f }, new object[] { 0, "", 0.28f },
                new object[] { 0x78, "F9", 0.92f }, new object[] { 0x79, "F10", 0.92f }, new object[] { 0x7A, "F11", 0.92f }, new object[] { 0x7B, "F12", 0.92f }, new object[] { 0, "", 0.28f },
                new object[] { 0x2E, "Del", 1.15f, "Delete" }
            });
            AddRow(50f, h, u, g, new object[][] {
                new object[] { 0xC0, "~", 1.0f, "~ / `" },
                new object[] { 0x31, "1", 1.0f }, new object[] { 0x32, "2", 1.0f }, new object[] { 0x33, "3", 1.0f }, new object[] { 0x34, "4", 1.0f },
                new object[] { 0x35, "5", 1.0f }, new object[] { 0x36, "6", 1.0f }, new object[] { 0x37, "7", 1.0f }, new object[] { 0x38, "8", 1.0f },
                new object[] { 0x39, "9", 1.0f }, new object[] { 0x30, "0", 1.0f }, new object[] { 0xBD, "-", 1.0f }, new object[] { 0xBB, "=", 1.0f }, new object[] { 0x08, "Bksp", 1.95f, "Backspace" }
            });
            AddRow(93f, h, u, g, new object[][] {
                new object[] { 0x09, "Tab", 1.45f }, new object[] { 0x51, "Q", 1.0f }, new object[] { 0x57, "W", 1.0f }, new object[] { 0x45, "E", 1.0f }, new object[] { 0x52, "R", 1.0f },
                new object[] { 0x54, "T", 1.0f }, new object[] { 0x59, "Y", 1.0f }, new object[] { 0x55, "U", 1.0f }, new object[] { 0x49, "I", 1.0f }, new object[] { 0x4F, "O", 1.0f },
                new object[] { 0x50, "P", 1.0f }, new object[] { 0xDB, "[", 1.0f }, new object[] { 0xDD, "]", 1.0f }, new object[] { 0xDC, "\\", 1.50f }
            });
            AddRow(136f, h, u, g, new object[][] {
                new object[] { 0x14, "Caps", 1.75f, "Caps Lock" }, new object[] { 0x41, "A", 1.0f }, new object[] { 0x53, "S", 1.0f }, new object[] { 0x44, "D", 1.0f }, new object[] { 0x46, "F", 1.0f },
                new object[] { 0x47, "G", 1.0f }, new object[] { 0x48, "H", 1.0f }, new object[] { 0x4A, "J", 1.0f }, new object[] { 0x4B, "K", 1.0f }, new object[] { 0x4C, "L", 1.0f },
                new object[] { 0xBA, ";", 1.0f }, new object[] { 0xDE, "'", 1.0f }, new object[] { 0x0D, "Enter", 2.20f }
            });
            AddRow(179f, h, u, g, new object[][] {
                new object[] { 0x10, "Shift", 2.25f, "Shift" }, new object[] { 0x5A, "Z", 1.0f }, new object[] { 0x58, "X", 1.0f }, new object[] { 0x43, "C", 1.0f }, new object[] { 0x56, "V", 1.0f },
                new object[] { 0x42, "B", 1.0f }, new object[] { 0x4E, "N", 1.0f }, new object[] { 0x4D, "M", 1.0f }, new object[] { 0xBC, ",", 1.0f }, new object[] { 0xBE, ".", 1.0f },
                new object[] { 0xBF, "/", 1.0f }, new object[] { 0x26, "↑", 1.0f, Loc.T("Вверх", "Up") }, new object[] { 0, "", 0.05f }, new object[] { 0x24, "Home", 1.65f, "Home" }
            });
            AddRow(222f, h, u, g, new object[][] {
                new object[] { 0x11, "Ctrl", 1.35f, "Ctrl" }, new object[] { 0x5B, "Win", 1.15f, "Windows" }, new object[] { 0x12, "Alt", 1.25f, "Alt" },
                new object[] { 0x20, "Space", 5.20f, Loc.T("Пробел", "Space") },
                new object[] { 0x25, "←", 1.0f, Loc.T("Влево", "Left") }, new object[] { 0x28, "↓", 1.0f, Loc.T("Вниз", "Down") }, new object[] { 0x27, "→", 1.0f, Loc.T("Вправо", "Right") },
                new object[] { 0x21, "PgUp", 1.48f, "Page Up" }, new object[] { 0x22, "PgDn", 1.48f, "Page Down" }
            });
        }

        private void BuildUi()
        {
            var hdr = new BufferedPanel { Location = new Point(1, 1), Size = new Size(ClientSize.Width - 2, 40), BackColor = StudioTheme.SidebarBg };
            hdr.MouseDown += DragHeader;
            hdr.Paint += (s, e) => e.Graphics.DrawLine(StudioTheme.HairlinePen, 0, hdr.Height - 1, hdr.Width, hdr.Height - 1);
            var lblT = new Label { Text = Loc.T("Настройка цвета для каждой клавиши", "Per-key backlight color mapping"), Location = new Point(16, 8), Size = new Size(420, 24), Font = StudioTheme.HeadingFont, ForeColor = StudioTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft };
            lblT.MouseDown += DragHeader;
            _lblCount = new Label { Text = "", Location = new Point(450, 10), Size = new Size(330, 20), Font = StudioTheme.SmallFont, ForeColor = StudioTheme.TextMuted, TextAlign = ContentAlignment.MiddleRight };
            var btnX = new StudioButton { Text = "", Glyph = StudioGlyph.Close, Location = new Point(hdr.Width - 38, 6), Size = new Size(32, 28), Subtle = true, DangerHover = true, CornerRadius = 6 };
            btnX.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            hdr.Controls.AddRange(new Control[] { lblT, _lblCount, btnX });
            Controls.Add(hdr);

            Controls.Add(new Label
            {
                Text = Loc.T("Нажмите на клавишу мышью или прямо на вашей клавиатуре, затем выберите цвет. ПКМ по клавише — очистить.", "Click any key below or press a physical key on your keyboard, then pick a color. Right-click a key to clear it."),
                Location = new Point(18, 48), Size = new Size(800, 20), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont
            });

            _board = new BufferedPanel { Location = new Point(18, 72), Size = new Size(800, 272), BackColor = StudioTheme.RecessedBg, Cursor = Cursors.Hand };
            _board.Paint += Board_Paint;
            _board.MouseMove += (s, e) => { int vk = HitVk(e.Location); if (vk != _hoverVk) { _hoverVk = vk; _board.Invalidate(); } };
            _board.MouseLeave += (s, e) => { if (_hoverVk != 0) { _hoverVk = 0; _board.Invalidate(); } };
            _board.MouseDown += (s, e) => { int vk = HitVk(e.Location); if (vk <= 0) return; _selectedVk = vk; if (e.Button == MouseButtons.Right) _map.Remove(vk); UpdateInspector(); _board.Invalidate(); };
            _board.MouseDoubleClick += (s, e) => { int vk = HitVk(e.Location); if (vk > 0) { _selectedVk = vk; OpenPickerForSelected(); } };
            Controls.Add(_board);

            var insp = new StudioCard { Location = new Point(18, 354), Size = new Size(800, 48), CornerRadius = 8f };
            _pnlSelectedSwatch = new Panel { Location = new Point(12, 11), Size = new Size(26, 26), BackColor = StudioTheme.ControlBg };
            _pnlSelectedSwatch.Paint += (s, e) => e.Graphics.DrawRectangle(StudioTheme.HairlineStrongPen, 0, 0, _pnlSelectedSwatch.Width - 1, _pnlSelectedSwatch.Height - 1);
            _lblSelectedKey = new Label { Location = new Point(46, 13), Size = new Size(166, 22), Font = StudioTheme.BodySemiFont, ForeColor = StudioTheme.TextPrimary, TextAlign = ContentAlignment.MiddleLeft };

            for (int i = 0; i < QuickSwatches.Length; i++)
            {
                Color c = QuickSwatches[i];
                var sw = new StudioButton { Text = "", Location = new Point(216 + i * 34, 12), Size = new Size(28, 24), CustomFill = c, CornerRadius = 5 };
                sw.Click += (s, e) => AssignSelectedColor(c);
                insp.Controls.Add(sw);
            }

            var btnPick = new StudioButton { Text = Loc.T("Палитра...", "Palette..."), Glyph = StudioGlyph.Dropper, Location = new Point(496, 10), Size = new Size(116, 28), Font = StudioTheme.SmallSemiFont };
            btnPick.Click += (s, e) => OpenPickerForSelected();
            _btnClearKey = new StudioButton { Text = Loc.T("Убрать цвет", "Clear key"), Location = new Point(620, 10), Size = new Size(106, 28), Font = StudioTheme.SmallFont };
            _btnClearKey.Click += (s, e) => { _map.Remove(_selectedVk); UpdateInspector(); _board.Invalidate(); };
            var btnAllClear = new StudioButton { Text = Loc.T("Все ×", "All ×"), Location = new Point(732, 10), Size = new Size(56, 28), Subtle = true, Font = StudioTheme.SmallFont };
            btnAllClear.Click += (s, e) => { _map.Clear(); UpdateInspector(); _board.Invalidate(); };
            insp.Controls.AddRange(new Control[] { _pnlSelectedSwatch, _lblSelectedKey, btnPick, _btnClearKey, btnAllClear });
            Controls.Add(insp);

            Controls.Add(new Label { Text = Loc.T("Остальные клавиши:", "Other keys:"), Location = new Point(18, 421), Size = new Size(134, 22), ForeColor = StudioTheme.TextMuted, Font = StudioTheme.SmallFont, TextAlign = ContentAlignment.MiddleLeft });
            _segFallback = new StudioSegmented { Location = new Point(154, 417), Size = new Size(310, 30), Items = new[] { Loc.T("Цвет режима", "Mode color"), Loc.T("Не менять", "Ignore"), Loc.T("Случайно", "Random") }, SelectedIndex = UnmappedFallbackMode };
            _segFallback.SelectedIndexChanged += (s, e) => UnmappedFallbackMode = _segFallback.SelectedIndex;

            var btnWasd = new StudioButton { Text = Loc.T("Шаблон WASD", "WASD preset"), Location = new Point(480, 416), Size = new Size(140, 32), Font = StudioTheme.SmallSemiFont };
            btnWasd.Click += (s, e) => ApplyWasdTemplate();
            var btnDone = new StudioButton { Text = Loc.T("Готово", "Done"), Location = new Point(632, 416), Size = new Size(186, 32), Primary = true };
            btnDone.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            Controls.AddRange(new Control[] { _segFallback, btnWasd, btnDone });
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int vk = (int)(keyData & Keys.KeyCode);
            if (vk == 0xA0 || vk == 0xA1) vk = 0x10; else if (vk == 0xA2 || vk == 0xA3) vk = 0x11; else if (vk == 0xA4 || vk == 0xA5) vk = 0x12;
            if (vk > 0 && vk != (int)Keys.LButton && vk != (int)Keys.RButton) { _selectedVk = vk; UpdateInspector(); _board.Invalidate(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private int HitVk(Point pt) { for (int i = 0; i < _keys.Count; i++) if (_keys[i].Rect.Contains(pt)) return _keys[i].Vk; return 0; }
        private string GetVkDisplayName(int vk) { for (int i = 0; i < _keys.Count; i++) if (_keys[i].Vk == vk) return _keys[i].Name; return ((Keys)vk).ToString(); }

        private void AssignSelectedColor(Color c) { if (_selectedVk <= 0) return; _map[_selectedVk] = c; if (_livePreviewKb != null) _livePreviewKb(c); UpdateInspector(); _board.Invalidate(); }

        private void OpenPickerForSelected()
        {
            if (_selectedVk <= 0) return;
            Color init = _map.ContainsKey(_selectedVk) ? _map[_selectedVk] : StudioTheme.Accent;
            using (var dlg = new LiveColorPickerForm(init, GetVkDisplayName(_selectedVk), (col) => { if (_livePreviewKb != null) _livePreviewKb(col); }))
                if (dlg.ShowDialog(this) == DialogResult.OK) AssignSelectedColor(dlg.SelectedColor);
        }

        private void ApplyWasdTemplate()
        {
            _map[0x57] = Color.FromArgb(72, 224, 138); _map[0x41] = Color.FromArgb(56, 216, 224); _map[0x53] = Color.FromArgb(56, 163, 241); _map[0x44] = Color.FromArgb(56, 216, 224);
            _map[0x20] = Color.FromArgb(255, 255, 255); _map[0x10] = Color.FromArgb(148, 108, 255); _map[0x11] = Color.FromArgb(148, 108, 255);
            _map[0x52] = Color.FromArgb(255, 158, 56); _map[0x45] = Color.FromArgb(248, 224, 72); _map[0x46] = Color.FromArgb(248, 224, 72); _map[0x1B] = Color.FromArgb(245, 72, 108);
            UpdateInspector(); _board.Invalidate();
        }

        private void UpdateInspector()
        {
            bool has = _map.ContainsKey(_selectedVk);
            _lblSelectedKey.Text = GetVkDisplayName(_selectedVk) + (has ? (" · " + ColorUtils.ToHex(_map[_selectedVk])) : Loc.T(" · не задан", " · unset"));
            _pnlSelectedSwatch.BackColor = has ? _map[_selectedVk] : StudioTheme.ControlBg; _pnlSelectedSwatch.Invalidate();
            _btnClearKey.Enabled = has;
            _lblCount.Text = Loc.T("Настроено клавиш: ", "Mapped keys: ") + _map.Count;
        }

        private void Board_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(StudioTheme.Bg);
            using (GraphicsPath op = StudioTheme.RoundRect(new RectangleF(0.5f, 0.5f, _board.Width - 1f, _board.Height - 1f), 10f))
            { g.FillPath(StudioTheme.RecessedBrush, op); g.DrawPath(StudioTheme.HairlinePen, op); }

            for (int i = 0; i < _keys.Count; i++)
            {
                KeyCapDef k = _keys[i]; bool mapped = _map.ContainsKey(k.Vk), sel = (k.Vk == _selectedVk), hov = (k.Vk == _hoverVk);
                Color fill = mapped ? _map[k.Vk] : (hov ? StudioTheme.SurfaceHover : StudioTheme.SurfaceElevated);
                Color textCol = mapped ? ColorUtils.IdealTextColor(fill) : (sel || hov ? StudioTheme.TextPrimary : StudioTheme.TextMuted);
                Color borderCol = sel ? Color.White : (mapped ? Color.FromArgb(140, 255, 255, 255) : (hov ? StudioTheme.Accent : StudioTheme.Hairline));
                using (GraphicsPath kp = StudioTheme.RoundRect(k.Rect, 5f))
                using (var fb = new SolidBrush(fill))
                using (var bp = new Pen(borderCol, sel ? 2f : 1f)) { g.FillPath(fb, kp); g.DrawPath(bp, kp); }
                TextRenderer.DrawText(g, k.Label, k.Label.Length > 2 ? StudioTheme.SmallSemiFont : StudioTheme.BodySemiFont, Rectangle.Round(k.Rect), textCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }
}
