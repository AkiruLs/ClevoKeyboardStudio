using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClevoKeyboardStudio
{
    internal static class Loc
    {
        public static bool IsEn = false;
        public static string T(string ru, string en) { return IsEn ? en : ru; }
    }

    internal static class StudioTheme
    {
        // Deep carbon ink & matte graphite — clean hardware instrument palette
        public static readonly Color Bg = Color.FromArgb(16, 18, 22);
        public static readonly Color Surface = Color.FromArgb(23, 26, 33);
        public static readonly Color SurfaceHover = Color.FromArgb(31, 36, 46);
        public static readonly Color ControlBg = Color.FromArgb(33, 38, 48);
        public static readonly Color Hairline = Color.FromArgb(39, 45, 57);
        public static readonly Color HairlineStrong = Color.FromArgb(56, 64, 80);

        public static readonly Color TextPrimary = Color.FromArgb(236, 238, 242);
        public static readonly Color TextMuted = Color.FromArgb(147, 155, 170); // >5.4:1 contrast on Surface
        public static readonly Color TextDim = Color.FromArgb(118, 127, 143);

        public static readonly Color Accent = Color.FromArgb(56, 163, 241);
        public static readonly Color AccentSoft = Color.FromArgb(28, 72, 108);
        public static readonly Color AccentHover = Color.FromArgb(84, 180, 248);
        public static readonly Color Danger = Color.FromArgb(228, 86, 94);

        // Typography: single family (Segoe UI), 3 body sizes + exempt header wordmark
        public static readonly Font WordmarkFont = new Font("Segoe UI", 14.5f, FontStyle.Bold);
        public static readonly Font HeadingFont = new Font("Segoe UI Semibold", 10.25f, FontStyle.Regular);
        public static readonly Font BodyFont = new Font("Segoe UI", 9.25f, FontStyle.Regular);
        public static readonly Font BodySemiFont = new Font("Segoe UI Semibold", 9.25f, FontStyle.Regular);
        public static readonly Font SmallFont = new Font("Segoe UI", 8.25f, FontStyle.Regular);

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0.1f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
    }

    internal sealed class StudioButton : Control
    {
        private bool _hover = false;
        private bool _down = false;

        public bool Primary { get; set; }
        public bool Subtle { get; set; }
        public int CornerRadius { get; set; }
        public Color? CustomFill { get; set; }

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
            else if (Primary)
            {
                if (!Enabled) fill = StudioTheme.ControlBg;
                else if (_down) fill = Color.FromArgb(40, 140, 218);
                else if (_hover) fill = StudioTheme.AccentHover;
                else fill = StudioTheme.Accent;
                textCol = Enabled ? Color.White : StudioTheme.TextDim;
            }
            else if (Subtle)
            {
                fill = (_hover && Enabled) ? StudioTheme.SurfaceHover : Color.Transparent;
                textCol = Enabled ? (_hover ? StudioTheme.TextPrimary : StudioTheme.TextMuted) : StudioTheme.TextDim;
            }
            else
            {
                if (!Enabled) fill = Color.FromArgb(26, 30, 38);
                else if (_down) fill = Color.FromArgb(42, 48, 60);
                else if (_hover) fill = Color.FromArgb(39, 45, 57);
                else fill = StudioTheme.ControlBg;
                drawBorder = true;
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = StudioTheme.RoundRect(rect, CornerRadius))
            {
                using (var br = new SolidBrush(fill)) g.FillPath(br, path);
                if (drawBorder)
                {
                    using (var pen = new Pen(CustomFill.HasValue ? Color.FromArgb(90, 255, 255, 255) : StudioTheme.HairlineStrong, 1f))
                        g.DrawPath(pen, path);
                }
            }

            int hPad = Width <= 28 ? 0 : 4;
            TextRenderer.DrawText(
                g, Text, Font,
                new Rectangle(hPad, 0, Width - hPad * 2, Height),
                textCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | (Width <= 28 ? TextFormatFlags.NoPrefix : TextFormatFlags.EndEllipsis));
        }
    }

    internal sealed class StudioSegmented : Control
    {
        private string[] _items = new string[0];
        private int _selectedIndex = 0;
        private int _hoverIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public string[] Items
        {
            get { return _items; }
            set { _items = value ?? new string[0]; if (_selectedIndex >= _items.Length) _selectedIndex = Math.Max(0, _items.Length - 1); Invalidate(); }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int next = Math.Max(0, Math.Min(Math.Max(0, _items.Length - 1), value));
                if (next != _selectedIndex)
                {
                    _selectedIndex = next;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        public StudioSegmented()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = StudioTheme.BodySemiFont;
            Cursor = Cursors.Hand;
            Size = new Size(360, 32);
        }

        private int IndexAt(int x)
        {
            if (_items.Length == 0) return -1;
            int idx = (int)Math.Floor((x / (double)Width) * _items.Length);
            return Math.Max(0, Math.Min(_items.Length - 1, idx));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = IndexAt(e.X);
            if (h != _hoverIndex) { _hoverIndex = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                int idx = IndexAt(e.X);
                if (idx >= 0) SelectedIndex = idx;
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);

            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath op = StudioTheme.RoundRect(outer, 7f))
            using (var bg = new SolidBrush(Color.FromArgb(14, 16, 20)))
            using (var border = new Pen(StudioTheme.Hairline, 1f))
            {
                g.FillPath(bg, op);
                g.DrawPath(border, op);
            }

            if (_items.Length == 0) return;
            float segW = (Width - 6f) / _items.Length;

            for (int i = 0; i < _items.Length; i++)
            {
                float sx = 3f + i * segW;
                RectangleF segRect = new RectangleF(sx, 3f, segW, Height - 6f);
                bool active = (i == _selectedIndex);
                bool hover = (i == _hoverIndex && !active && Enabled);

                if (active)
                {
                    using (GraphicsPath sp = StudioTheme.RoundRect(segRect, 5f))
                    using (var ab = new SolidBrush(Enabled ? StudioTheme.Accent : StudioTheme.ControlBg))
                        g.FillPath(ab, sp);
                }
                else if (hover)
                {
                    using (GraphicsPath sp = StudioTheme.RoundRect(segRect, 5f))
                    using (var hb = new SolidBrush(StudioTheme.SurfaceHover))
                        g.FillPath(hb, sp);
                }

                Color tc = !Enabled ? StudioTheme.TextDim : (active ? Color.White : (hover ? StudioTheme.TextPrimary : StudioTheme.TextMuted));
                TextRenderer.DrawText(
                    g, _items[i], active ? StudioTheme.BodySemiFont : StudioTheme.BodyFont,
                    Rectangle.Round(segRect),
                    tc,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }

    internal sealed class StudioToggle : Control
    {
        private bool _checked = false;
        private bool _hover = false;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public StudioToggle()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = StudioTheme.BodyFont;
            ForeColor = StudioTheme.TextPrimary;
            Cursor = Cursors.Hand;
            Size = new Size(190, 26);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            if (Enabled) Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);

            int tw = 36, th = 20;
            int ty = (Height - th) / 2;
            RectangleF pill = new RectangleF(0.5f, ty + 0.5f, tw - 1f, th - 1f);
            Color trackCol = !Enabled
                ? StudioTheme.ControlBg
                : (_checked ? (_hover ? StudioTheme.AccentHover : StudioTheme.Accent) : (_hover ? Color.FromArgb(52, 60, 74) : Color.FromArgb(41, 47, 59)));

            using (GraphicsPath pp = StudioTheme.RoundRect(pill, th / 2f))
            using (var pb = new SolidBrush(trackCol))
                g.FillPath(pb, pp);

            float knobSize = th - 6f;
            float kx = _checked ? (tw - knobSize - 3f) : 3f;
            using (var kb = new SolidBrush(Enabled ? Color.White : StudioTheme.TextDim))
                g.FillEllipse(kb, kx, ty + 3f, knobSize, knobSize);

            if (!string.IsNullOrEmpty(Text))
            {
                TextRenderer.DrawText(
                    g, Text, Font,
                    new Rectangle(tw + 9, 0, Width - tw - 9, Height),
                    Enabled ? (_checked ? StudioTheme.TextPrimary : StudioTheme.TextMuted) : StudioTheme.TextDim,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }

    internal sealed class StudioSlider : Control
    {
        private int _min = 0;
        private int _max = 100;
        private int _value = 50;
        private bool _dragging = false;
        private bool _hover = false;

        public event EventHandler ValueChanged;

        public int Minimum
        {
            get { return _min; }
            set { _min = value; if (_max < _min) _max = _min; Value = _value; Invalidate(); }
        }

        public int Maximum
        {
            get { return _max; }
            set { _max = Math.Max(_min, value); Value = _value; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int nv = Math.Max(_min, Math.Min(_max, value));
                if (nv != _value)
                {
                    _value = nv;
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        public Color AccentColor { get; set; }

        public StudioSlider()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Size = new Size(200, 24);
            AccentColor = StudioTheme.Accent;
        }

        private void UpdateFromX(int x)
        {
            if (!Enabled || _max <= _min) return;
            int pad = 8;
            int usable = Math.Max(1, Width - pad * 2);
            double t = Math.Max(0.0, Math.Min(1.0, (x - pad) / (double)usable));
            Value = (int)Math.Round(_min + t * (_max - _min));
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _dragging = true;
                UpdateFromX(e.X);
            }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) UpdateFromX(e.X);
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);

            int pad = 8;
            int usable = Math.Max(1, Width - pad * 2);
            int cy = Height / 2;
            float trackH = 4f;
            double frac = (_max > _min) ? (_value - _min) / (double)(_max - _min) : 0.0;
            float tx = pad + (float)(frac * usable);

            using (GraphicsPath tp = StudioTheme.RoundRect(new RectangleF(pad, cy - trackH / 2f, usable, trackH), 2f))
            using (var tb = new SolidBrush(Color.FromArgb(40, 46, 58)))
                g.FillPath(tb, tp);

            if (tx > pad + 1)
            {
                using (GraphicsPath fp = StudioTheme.RoundRect(new RectangleF(pad, cy - trackH / 2f, tx - pad, trackH), 2f))
                using (var fb = new SolidBrush(Enabled ? AccentColor : StudioTheme.TextDim))
                    g.FillPath(fb, fp);
            }

            float r = (_dragging || _hover) && Enabled ? 7f : 5.8f;
            if ((_dragging || _hover) && Enabled)
            {
                using (var glow = new SolidBrush(Color.FromArgb(48, AccentColor)))
                    g.FillEllipse(glow, tx - r - 3f, cy - r - 3f, (r + 3f) * 2f, (r + 3f) * 2f);
            }
            using (var kb = new SolidBrush(Enabled ? Color.White : StudioTheme.TextDim))
            using (var kp = new Pen(Enabled ? AccentColor : StudioTheme.HairlineStrong, 1.5f))
            {
                g.FillEllipse(kb, tx - r, cy - r, r * 2f, r * 2f);
                g.DrawEllipse(kp, tx - r, cy - r, r * 2f, r * 2f);
            }
        }
    }

    internal sealed class EqualizerCurveControl : Control
    {
        private readonly float[] _weights = new float[AudioSpectrumMonitor.BandCount];
        private readonly float[] _spectrum = new float[AudioSpectrumMonitor.BandCount];
        private readonly float[] _peaks = new float[AudioSpectrumMonitor.BandCount];
        private int _activeBand = -1;
        private int _hoverBand = -1;
        private bool _dragging = false;

        public event EventHandler CurveChanged;

        public float[] Weights
        {
            get { return _weights; }
        }

        public EqualizerCurveControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            for (int i = 0; i < _weights.Length; i++) _weights[i] = 1.0f;
            Size = new Size(640, 146);
        }

        public void SetWeights(float[] values, bool raiseEvent = false)
        {
            if (values == null) return;
            for (int i = 0; i < _weights.Length; i++)
            {
                float v = (i < values.Length) ? values[i] : 1.0f;
                _weights[i] = Math.Max(0f, Math.Min(2.0f, v));
            }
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
                if (Math.Abs(_spectrum[i] - val) > 0.006f)
                {
                    _spectrum[i] = val;
                    changed = true;
                }
                if (val >= _peaks[i])
                {
                    _peaks[i] = val;
                    changed = true;
                }
                else if (_peaks[i] > 0.002f)
                {
                    _peaks[i] = Math.Max(0f, _peaks[i] - 0.018f);
                    changed = true;
                }
            }
            if (changed) Invalidate();
        }

        public void ClearSpectrum()
        {
            Array.Clear(_spectrum, 0, _spectrum.Length);
            Array.Clear(_peaks, 0, _peaks.Length);
            Invalidate();
        }

        private Rectangle PlotRect()
        {
            return new Rectangle(56, 18, Math.Max(60, Width - 82), Math.Max(40, Height - 44));
        }

        private PointF BandPoint(Rectangle plot, int idx)
        {
            float x = plot.Left + (idx / (float)(_weights.Length - 1)) * plot.Width;
            float y = plot.Bottom - (_weights[idx] / 2.0f) * plot.Height;
            return new PointF(x, y);
        }

        private void ApplyPointer(Point pt)
        {
            Rectangle plot = PlotRect();
            int idx = (int)Math.Round(((pt.X - plot.Left) / (double)plot.Width) * (_weights.Length - 1));
            idx = Math.Max(0, Math.Min(_weights.Length - 1, idx));
            float w = (float)((plot.Bottom - pt.Y) / (double)plot.Height * 2.0);
            w = Math.Max(0f, Math.Min(2.0f, w));
            _activeBand = idx;
            _hoverBand = idx;
            if (Math.Abs(_weights[idx] - w) > 0.004f)
            {
                _weights[idx] = w;
                Invalidate();
                if (CurveChanged != null) CurveChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                ApplyPointer(e.Location);
            }
            else if (e.Button == MouseButtons.Right)
            {
                ResetBandAt(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
            {
                ApplyPointer(e.Location);
            }
            else
            {
                Rectangle plot = PlotRect();
                int idx = (int)Math.Round(((e.X - plot.Left) / (double)plot.Width) * (_weights.Length - 1));
                idx = Math.Max(0, Math.Min(_weights.Length - 1, idx));
                if (idx != _hoverBand) { _hoverBand = idx; Invalidate(); }
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            _activeBand = -1;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (!_dragging) { _hoverBand = -1; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            ResetBandAt(e.X);
            base.OnMouseDoubleClick(e);
        }

        private void ResetBandAt(int x)
        {
            Rectangle plot = PlotRect();
            int idx = (int)Math.Round(((x - plot.Left) / (double)plot.Width) * (_weights.Length - 1));
            idx = Math.Max(0, Math.Min(_weights.Length - 1, idx));
            _weights[idx] = 1.0f;
            Invalidate();
            if (CurveChanged != null) CurveChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : StudioTheme.Surface);

            Rectangle plot = PlotRect();
            RectangleF bed = new RectangleF(plot.Left - 24, plot.Top - 8, plot.Width + 48, plot.Height + 16);

            // Recessed studio analyzer bed with subtle top-to-bottom depth
            using (GraphicsPath bgp = StudioTheme.RoundRect(bed, 8f))
            {
                using (var bgGrad = new LinearGradientBrush(
                    new PointF(0, bed.Top), new PointF(0, bed.Bottom),
                    Color.FromArgb(13, 15, 20), Color.FromArgb(17, 20, 26)))
                {
                    g.FillPath(bgGrad, bgp);
                }
                using (var border = new Pen(StudioTheme.Hairline, 1f))
                    g.DrawPath(border, bgp);
            }

            // Horizontal quarter grid (2×, 1.5×, 1×, 0.5×, 0)
            using (var minorPen = new Pen(Color.FromArgb(26, 31, 40), 1f))
            using (var midPen = new Pen(Color.FromArgb(52, 62, 78), 1f) { DashStyle = DashStyle.Custom, DashPattern = new[] { 3f, 3f } })
            {
                for (int q = 0; q <= 4; q++)
                {
                    float gy = plot.Top + (q / 4f) * plot.Height;
                    g.DrawLine(q == 2 ? midPen : minorPen, plot.Left - 4, gy, plot.Right + 4, gy);
                }
                // Subtle vertical frequency guides
                for (int i = 0; i < _weights.Length; i++)
                {
                    float gx = plot.Left + (i / (float)(_weights.Length - 1)) * plot.Width;
                    g.DrawLine(minorPen, gx, plot.Top, gx, plot.Bottom);
                }
            }

            TextRenderer.DrawText(g, "2×", StudioTheme.SmallFont, new Rectangle(0, plot.Top - 7, 26, 14), StudioTheme.TextDim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "1×", StudioTheme.SmallFont, new Rectangle(0, plot.Top + plot.Height / 2 - 7, 26, 14), StudioTheme.TextMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "0", StudioTheme.SmallFont, new Rectangle(0, plot.Bottom - 7, 26, 14), StudioTheme.TextDim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            // Segmented studio LED spectrum bars + floating peak-hold caps
            int segCount = 18;
            float segGap = 2f;
            float segH = Math.Max(2f, (plot.Height - segGap * (segCount - 1)) / segCount);
            float barW = Math.Max(16f, Math.Min(34f, plot.Width / (float)(_weights.Length * 1.55f)));

            for (int i = 0; i < _weights.Length; i++)
            {
                float cx = plot.Left + (i / (float)(_weights.Length - 1)) * plot.Width;
                float bx = cx - barW / 2f;
                float amp = Math.Max(0f, Math.Min(1f, _spectrum[i]));
                float pk = Math.Max(0f, Math.Min(1f, _peaks[i]));
                float gainScale = Math.Min(1.25f, 0.35f + _weights[i] * 0.45f);
                int litSegs = (int)Math.Round(amp * segCount);

                for (int s = 0; s < segCount; s++)
                {
                    float sy = plot.Bottom - (s + 1) * segH - s * segGap;
                    bool lit = s < litSegs;
                    if (lit)
                    {
                        float t = s / (float)(segCount - 1);
                        int a = (int)Math.Round((36 + t * 88) * gainScale);
                        a = Math.Max(18, Math.Min(175, a));
                        // Cool blue bottom -> bright ice-cyan top
                        Color col = Color.FromArgb(a,
                            (int)(46 + t * 88),
                            (int)(136 + t * 78),
                            (int)(224 + t * 28));
                        using (var br = new SolidBrush(col))
                            g.FillRectangle(br, bx, sy, barW, segH);
                    }
                    else
                    {
                        // Very faint recessed LED slot
                        using (var br = new SolidBrush(Color.FromArgb(14, 255, 255, 255)))
                            g.FillRectangle(br, bx, sy, barW, segH);
                    }
                }

                // Floating peak-hold cap
                if (pk > 0.04f)
                {
                    float py = plot.Bottom - pk * plot.Height;
                    using (var capBrush = new SolidBrush(Color.FromArgb(Math.Min(215, (int)(160 * gainScale)), 150, 222, 255)))
                        g.FillRectangle(capBrush, bx, py - 1f, barW, 2f);
                }
            }

            // Build curve points
            var pts = new PointF[_weights.Length];
            for (int i = 0; i < _weights.Length; i++) pts[i] = BandPoint(plot, i);

            // Soft area fill beneath equalizer line (clipped inside bed)
            using (var area = new GraphicsPath())
            {
                area.AddLine(pts[0].X, plot.Bottom, pts[0].X, pts[0].Y);
                area.AddCurve(pts, 0.36f);
                area.AddLine(pts[pts.Length - 1].X, pts[pts.Length - 1].Y, pts[pts.Length - 1].X, plot.Bottom);
                area.CloseFigure();
                using (var lgb = new LinearGradientBrush(
                    new Point(0, plot.Top), new Point(0, plot.Bottom),
                    Color.FromArgb(52, 56, 163, 241), Color.FromArgb(3, 56, 163, 241)))
                {
                    g.FillPath(lgb, area);
                }
            }

            // Hover vertical highlight guide
            if (_hoverBand >= 0 && _hoverBand < pts.Length)
            {
                using (var hp = new Pen(Color.FromArgb(72, StudioTheme.Accent), 1f) { DashStyle = DashStyle.Dot })
                    g.DrawLine(hp, pts[_hoverBand].X, plot.Top, pts[_hoverBand].X, plot.Bottom);
            }

            // Glowing outer halo + crisp bright core curve
            using (var haloPen = new Pen(Color.FromArgb(58, StudioTheme.Accent), 6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawCurve(haloPen, pts, 0.36f);
            using (var linePen = new Pen(Color.FromArgb(105, 198, 255), 2.1f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawCurve(linePen, pts, 0.36f);

            // Nodes, hover tooltip pill, & frequency labels
            for (int i = 0; i < _weights.Length; i++)
            {
                bool active = (i == _activeBand);
                bool hover = (i == _hoverBand);
                float r = active ? 6f : (hover ? 5.2f : 3.8f);

                if (active || hover)
                {
                    using (var glow = new SolidBrush(Color.FromArgb(62, StudioTheme.Accent)))
                        g.FillEllipse(glow, pts[i].X - r - 4f, pts[i].Y - r - 4f, (r + 4f) * 2f, (r + 4f) * 2f);
                }

                using (var fb = new SolidBrush(active ? Color.White : Color.FromArgb(16, 19, 25)))
                using (var fp = new Pen(active || hover ? Color.White : StudioTheme.Accent, 2f))
                {
                    g.FillEllipse(fb, pts[i].X - r, pts[i].Y - r, r * 2f, r * 2f);
                    g.DrawEllipse(fp, pts[i].X - r, pts[i].Y - r, r * 2f, r * 2f);
                }

                if (active || hover)
                {
                    string lbl = _weights[i].ToString("0.00", CultureInfo.InvariantCulture) + "×";
                    float tw = 44f, th = 18f;
                    float tx = Math.Max(4f, Math.Min(Width - tw - 4f, pts[i].X - tw / 2f));
                    float ty = Math.Max(1f, pts[i].Y - 26f);
                    using (GraphicsPath tp = StudioTheme.RoundRect(new RectangleF(tx, ty, tw, th), 4f))
                    using (var tb = new SolidBrush(Color.FromArgb(230, 14, 17, 23)))
                    using (var tpen = new Pen(StudioTheme.HairlineStrong, 1f))
                    {
                        g.FillPath(tb, tp);
                        g.DrawPath(tpen, tp);
                    }
                    TextRenderer.DrawText(
                        g, lbl, StudioTheme.SmallFont,
                        Rectangle.Round(new RectangleF(tx, ty, tw, th)),
                        Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }

                TextRenderer.DrawText(
                    g, AudioSpectrumMonitor.BandLabels[i], StudioTheme.SmallFont,
                    new Rectangle((int)pts[i].X - 20, plot.Bottom + 10, 40, 14),
                    hover || active ? StudioTheme.TextPrimary : StudioTheme.TextDim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    internal sealed class LiveColorPickerForm : Form
    {
        private readonly Action<Color, bool> _onPreview;
        private double _hue;
        private double _sat;
        private double _val;
        private Color _selectedColor;
        private readonly Color _originalColor;
        private bool _draggingSv = false;
        private bool _draggingHue = false;
        private bool _suppressInputs = false;
        private bool _confirmed = false;

        private Panel _pnlSv;
        private Panel _pnlHue;
        private Bitmap _svBmp;
        private Bitmap _hueBmp;
        private byte[] _svBuf;
        private Panel _pnlNew;
        private Panel _pnlOld;
        private NumericUpDown _numR, _numG, _numB;
        private TextBox _txtHex;

        public Color SelectedColor { get { return _selectedColor; } }

        public LiveColorPickerForm(Color initialColor, string titleHint, Action<Color, bool> onPreview)
        {
            _originalColor = initialColor;
            _selectedColor = initialColor;
            _onPreview = onPreview;
            ColorUtils.ColorToHsv(initialColor, out _hue, out _sat, out _val);

            Text = Loc.T("Выбор цвета — ", "Pick color — ") + titleHint;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(510, 326);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = StudioTheme.Bg;
            ForeColor = StudioTheme.TextPrimary;
            Font = StudioTheme.BodyFont;

            BuildUi();
            RenderHueBar();
            RenderSvSquareFast();
            SyncNumericFromColor();
            TriggerPreview(sendToMouse: false);
        }

        private void BuildUi()
        {
            _pnlSv = new BufferedPanel
            {
                Location = new Point(18, 18),
                Size = new Size(228, 228),
                Cursor = Cursors.Cross
            };
            _pnlSv.Paint += (s, e) =>
            {
                if (_svBmp != null) e.Graphics.DrawImageUnscaled(_svBmp, 0, 0);
                using (var border = new Pen(StudioTheme.HairlineStrong, 1f))
                    e.Graphics.DrawRectangle(border, 0, 0, _pnlSv.ClientSize.Width - 1, _pnlSv.ClientSize.Height - 1);

                int cx = (int)Math.Round(_sat * (_pnlSv.ClientSize.Width - 1));
                int cy = (int)Math.Round((1.0 - _val) * (_pnlSv.ClientSize.Height - 1));
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var p1 = new Pen(Color.FromArgb(200, 0, 0, 0), 2.5f))
                using (var p2 = new Pen(Color.White, 1.6f))
                {
                    e.Graphics.DrawEllipse(p1, cx - 7, cy - 7, 14, 14);
                    e.Graphics.DrawEllipse(p2, cx - 6, cy - 6, 12, 12);
                }
            };
            _pnlSv.MouseDown += (s, e) => { _draggingSv = true; UpdateSvFromPoint(e.Location); };
            _pnlSv.MouseMove += (s, e) => { if (_draggingSv) UpdateSvFromPoint(e.Location); };
            _pnlSv.MouseUp += (s, e) =>
            {
                if (_draggingSv)
                {
                    _draggingSv = false;
                    TriggerPreview(sendToMouse: true);
                }
            };
            Controls.Add(_pnlSv);

            _pnlHue = new BufferedPanel
            {
                Location = new Point(258, 18),
                Size = new Size(26, 228),
                Cursor = Cursors.Hand
            };
            _pnlHue.Paint += (s, e) =>
            {
                if (_hueBmp != null) e.Graphics.DrawImageUnscaled(_hueBmp, 0, 0);
                using (var border = new Pen(StudioTheme.HairlineStrong, 1f))
                    e.Graphics.DrawRectangle(border, 0, 0, _pnlHue.ClientSize.Width - 1, _pnlHue.ClientSize.Height - 1);

                int hy = (int)Math.Round((_hue / 360.0) * (_pnlHue.ClientSize.Height - 1));
                using (var p = new Pen(Color.White, 2f))
                using (var pb = new Pen(Color.Black, 1f))
                {
                    e.Graphics.DrawRectangle(pb, 0, hy - 3, _pnlHue.ClientSize.Width - 1, 6);
                    e.Graphics.DrawRectangle(p, 1, hy - 2, _pnlHue.ClientSize.Width - 3, 4);
                }
            };
            _pnlHue.MouseDown += (s, e) => { _draggingHue = true; UpdateHueFromY(e.Y); };
            _pnlHue.MouseMove += (s, e) => { if (_draggingHue) UpdateHueFromY(e.Y); };
            _pnlHue.MouseUp += (s, e) =>
            {
                if (_draggingHue)
                {
                    _draggingHue = false;
                    TriggerPreview(sendToMouse: true);
                }
            };
            Controls.Add(_pnlHue);

            int rx = 304;
            Controls.Add(new Label
            {
                Text = Loc.T("Было / стало", "Before / after"),
                Location = new Point(rx, 16),
                Size = new Size(188, 20),
                ForeColor = StudioTheme.TextMuted,
                Font = StudioTheme.SmallFont
            });

            _pnlOld = new Panel
            {
                Location = new Point(rx, 38),
                Size = new Size(92, 36),
                BackColor = _originalColor
            };
            Controls.Add(_pnlOld);

            _pnlNew = new Panel
            {
                Location = new Point(rx + 96, 38),
                Size = new Size(92, 36),
                BackColor = _selectedColor
            };
            Controls.Add(_pnlNew);

            _numR = MakeRgbSpin(rx, 92, "R", Color.FromArgb(245, 118, 122));
            _numG = MakeRgbSpin(rx, 124, "G", Color.FromArgb(120, 224, 148));
            _numB = MakeRgbSpin(rx, 156, "B", Color.FromArgb(112, 182, 250));

            Controls.Add(new Label
            {
                Text = "HEX",
                Location = new Point(rx, 194),
                Size = new Size(34, 22),
                ForeColor = StudioTheme.TextMuted,
                Font = StudioTheme.BodySemiFont
            });
            _txtHex = new TextBox
            {
                Location = new Point(rx + 36, 191),
                Size = new Size(152, 25),
                BackColor = StudioTheme.Surface,
                ForeColor = StudioTheme.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = StudioTheme.BodyFont
            };
            _txtHex.TextChanged += (s, e) =>
            {
                if (_suppressInputs) return;
                string txt = _txtHex.Text.Trim().TrimStart('#');
                int val;
                if (txt.Length == 6 && int.TryParse(txt, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out val))
                {
                    Color c = Color.FromArgb((val >> 16) & 0xFF, (val >> 8) & 0xFF, val & 0xFF);
                    SetColorFromInputs(c);
                }
            };
            Controls.Add(_txtHex);

            Controls.Add(new Label
            {
                Text = Loc.T(
                    "Цвет клавиатуры обновляется плавно в фоне при перетаскивании.",
                    "Keyboard color updates smoothly in the background while dragging."),
                Location = new Point(18, 253),
                Size = new Size(474, 18),
                ForeColor = StudioTheme.TextDim,
                Font = StudioTheme.SmallFont
            });

            var btnOk = new StudioButton
            {
                Text = Loc.T("Применить цвет", "Apply color"),
                Location = new Point(18, 276),
                Size = new Size(320, 36),
                Primary = true
            };
            btnOk.Click += (s, e) =>
            {
                _confirmed = true;
                TriggerPreview(sendToMouse: true);
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(btnOk);

            var btnCancel = new StudioButton
            {
                Text = Loc.T("Отмена", "Cancel"),
                Location = new Point(348, 276),
                Size = new Size(144, 36)
            };
            btnCancel.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(btnCancel);
        }

        private NumericUpDown MakeRgbSpin(int x, int y, string label, Color lblColor)
        {
            Controls.Add(new Label
            {
                Text = label,
                Location = new Point(x, y + 3),
                Size = new Size(22, 20),
                ForeColor = lblColor,
                Font = StudioTheme.BodySemiFont
            });
            var num = new NumericUpDown
            {
                Location = new Point(x + 36, y),
                Size = new Size(152, 25),
                Minimum = 0,
                Maximum = 255,
                BackColor = StudioTheme.Surface,
                ForeColor = StudioTheme.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = StudioTheme.BodyFont
            };
            num.ValueChanged += (s, e) =>
            {
                if (_suppressInputs) return;
                Color c = Color.FromArgb((int)_numR.Value, (int)_numG.Value, (int)_numB.Value);
                SetColorFromInputs(c);
            };
            Controls.Add(num);
            return num;
        }

        private void SetColorFromInputs(Color c)
        {
            _selectedColor = c;
            ColorUtils.ColorToHsv(c, out _hue, out _sat, out _val);
            RenderSvSquareFast();
            _pnlHue.Invalidate();
            _pnlSv.Invalidate();
            SyncNumericFromColor();
            TriggerPreview(sendToMouse: false);
        }

        private void UpdateSvFromPoint(Point pt)
        {
            int w = Math.Max(1, _pnlSv.ClientSize.Width - 1);
            int h = Math.Max(1, _pnlSv.ClientSize.Height - 1);
            double sat = Math.Max(0.0, Math.Min(1.0, pt.X / (double)w));
            double val = 1.0 - Math.Max(0.0, Math.Min(1.0, pt.Y / (double)h));
            if (Math.Abs(sat - _sat) < 0.002 && Math.Abs(val - _val) < 0.002) return;

            _sat = sat;
            _val = val;
            _selectedColor = ColorUtils.HsvToColor(_hue, _sat, _val);
            _pnlSv.Invalidate();
            SyncNumericFromColor();
            TriggerPreview(sendToMouse: false);
        }

        private void UpdateHueFromY(int y)
        {
            int h = Math.Max(1, _pnlHue.ClientSize.Height - 1);
            double hue = Math.Max(0.0, Math.Min(359.99, (y / (double)h) * 360.0));
            if (Math.Abs(hue - _hue) < 0.2) return;

            _hue = hue;
            _selectedColor = ColorUtils.HsvToColor(_hue, _sat, _val);
            RenderSvSquareFast();
            _pnlHue.Invalidate();
            _pnlSv.Invalidate();
            SyncNumericFromColor();
            TriggerPreview(sendToMouse: false);
        }

        private void TriggerPreview(bool sendToMouse)
        {
            if (_onPreview != null) _onPreview(_selectedColor, sendToMouse);
        }

        private void SyncNumericFromColor()
        {
            _suppressInputs = true;
            if ((int)_numR.Value != _selectedColor.R) _numR.Value = _selectedColor.R;
            if ((int)_numG.Value != _selectedColor.G) _numG.Value = _selectedColor.G;
            if ((int)_numB.Value != _selectedColor.B) _numB.Value = _selectedColor.B;
            string hex = ColorUtils.ToHex(_selectedColor);
            if (_txtHex.Text != hex) _txtHex.Text = hex;
            if (_pnlNew.BackColor != _selectedColor) _pnlNew.BackColor = _selectedColor;
            _suppressInputs = false;
        }

        private void RenderHueBar()
        {
            int w = _pnlHue.ClientSize.Width;
            int h = _pnlHue.ClientSize.Height;
            if (_hueBmp != null) _hueBmp.Dispose();
            _hueBmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            var bd = _hueBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = Math.Abs(bd.Stride);
                byte[] buf = new byte[stride * h];
                for (int y = 0; y < h; y++)
                {
                    Color c = ColorUtils.HsvToColor((y / (double)(h - 1)) * 360.0, 1.0, 1.0);
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        int idx = row + x * 3;
                        buf[idx] = c.B;
                        buf[idx + 1] = c.G;
                        buf[idx + 2] = c.R;
                    }
                }
                Marshal.Copy(buf, 0, bd.Scan0, buf.Length);
            }
            finally
            {
                _hueBmp.UnlockBits(bd);
            }
        }

        // Fast integer/float RGB interpolation with reused buffer — 10x faster than HsvToColor per pixel
        private void RenderSvSquareFast()
        {
            int w = _pnlSv.ClientSize.Width;
            int h = _pnlSv.ClientSize.Height;
            if (_svBmp == null || _svBmp.Width != w || _svBmp.Height != h)
            {
                if (_svBmp != null) _svBmp.Dispose();
                _svBmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
                _svBuf = null;
            }

            Color pure = ColorUtils.HsvToColor(_hue, 1.0, 1.0);
            float pr = pure.R, pg = pure.G, pb = pure.B;

            var bd = _svBmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = Math.Abs(bd.Stride);
                if (_svBuf == null || _svBuf.Length != stride * h) _svBuf = new byte[stride * h];

                float invW = 1f / Math.Max(1, w - 1);
                float invH = 1f / Math.Max(1, h - 1);
                for (int y = 0; y < h; y++)
                {
                    float v = 1f - y * invH;
                    float baseR = 255f * v;
                    float dR = (pr - 255f) * v * invW;
                    float dG = (pg - 255f) * v * invW;
                    float dB = (pb - 255f) * v * invW;
                    float cr = baseR, cg = baseR, cb = baseR;
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        int idx = row + x * 3;
                        _svBuf[idx] = (byte)(cb < 0 ? 0 : (cb > 255 ? 255 : cb));
                        _svBuf[idx + 1] = (byte)(cg < 0 ? 0 : (cg > 255 ? 255 : cg));
                        _svBuf[idx + 2] = (byte)(cr < 0 ? 0 : (cr > 255 ? 255 : cr));
                        cr += dR;
                        cg += dG;
                        cb += dB;
                    }
                }
                Marshal.Copy(_svBuf, 0, bd.Scan0, _svBuf.Length);
            }
            finally
            {
                _svBmp.UnlockBits(bd);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_confirmed && _onPreview != null)
            {
                _onPreview(_originalColor, true);
            }
            if (_svBmp != null) _svBmp.Dispose();
            if (_hueBmp != null) _hueBmp.Dispose();
            base.OnFormClosing(e);
        }
    }

    internal sealed class ScreenRegionSelectorForm : Form
    {
        private readonly Rectangle _screenBounds;
        private readonly Bitmap _snapshot;
        private readonly RectangleF _initialNorm;
        private bool _dragging = false;
        private Point _startPt;
        private Rectangle _selRect = Rectangle.Empty;

        public RectangleF SelectedNormalized { get; private set; }

        public ScreenRegionSelectorForm(RectangleF currentNorm)
        {
            _screenBounds = Screen.PrimaryScreen.Bounds;
            _initialNorm = currentNorm;
            SelectedNormalized = currentNorm;

            // Capture crisp backdrop once so the selection area shines clearly while surrounding screen dims
            _snapshot = new Bitmap(_screenBounds.Width, _screenBounds.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(_snapshot))
            {
                g.CopyFromScreen(_screenBounds.Left, _screenBounds.Top, 0, 0, _screenBounds.Size, CopyPixelOperation.SourceCopy);
            }

            if (currentNorm.Width > 0.01f && currentNorm.Height > 0.01f)
            {
                _selRect = new Rectangle(
                    (int)Math.Round(currentNorm.X * _screenBounds.Width),
                    (int)Math.Round(currentNorm.Y * _screenBounds.Height),
                    (int)Math.Round(currentNorm.Width * _screenBounds.Width),
                    (int)Math.Round(currentNorm.Height * _screenBounds.Height));
            }

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = _screenBounds;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
        }

        private Rectangle MakeRect(Point a, Point b)
        {
            int x1 = Math.Max(0, Math.Min(_screenBounds.Width, Math.Min(a.X, b.X)));
            int y1 = Math.Max(0, Math.Min(_screenBounds.Height, Math.Min(a.Y, b.Y)));
            int x2 = Math.Max(0, Math.Min(_screenBounds.Width, Math.Max(a.X, b.X)));
            int y2 = Math.Max(0, Math.Min(_screenBounds.Height, Math.Max(a.Y, b.Y)));
            return new Rectangle(x1, y1, x2 - x1, y2 - y1);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _startPt = e.Location;
                _selRect = new Rectangle(e.X, e.Y, 0, 0);
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
            {
                _selRect = MakeRect(_startPt, e.Location);
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging && e.Button == MouseButtons.Left)
            {
                _dragging = false;
                _selRect = MakeRect(_startPt, e.Location);
                if (_selRect.Width >= 16 && _selRect.Height >= 16)
                {
                    SelectedNormalized = new RectangleF(
                        _selRect.X / (float)_screenBounds.Width,
                        _selRect.Y / (float)_screenBounds.Height,
                        _selRect.Width / (float)_screenBounds.Width,
                        _selRect.Height / (float)_screenBounds.Height);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    Invalidate();
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            if (e.KeyCode == Keys.Enter && _selRect.Width >= 16 && _selRect.Height >= 16)
            {
                SelectedNormalized = new RectangleF(
                    _selRect.X / (float)_screenBounds.Width,
                    _selRect.Y / (float)_screenBounds.Height,
                    _selRect.Width / (float)_screenBounds.Width,
                    _selRect.Height / (float)_screenBounds.Height);
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(_snapshot, 0, 0);

            using (var dim = new SolidBrush(Color.FromArgb(148, 10, 12, 16)))
                g.FillRectangle(dim, ClientRectangle);

            if (_selRect.Width > 0 && _selRect.Height > 0)
            {
                // Draw clear un-dimmed snapshot inside selected region
                g.DrawImage(_snapshot, _selRect, _selRect, GraphicsUnit.Pixel);

                using (var border = new Pen(StudioTheme.Accent, 2f))
                {
                    if (!_dragging) border.DashStyle = DashStyle.Dash;
                    g.DrawRectangle(border, _selRect);
                }

                // Size badge above/inside selection
                string sizeTxt = _selRect.Width + " × " + _selRect.Height + " px";
                int bw = 112, bh = 24;
                int bx = Math.Max(8, Math.Min(Width - bw - 8, _selRect.X));
                int by = _selRect.Y > bh + 12 ? (_selRect.Y - bh - 6) : (_selRect.Y + 8);
                using (GraphicsPath bp = StudioTheme.RoundRect(new RectangleF(bx, by, bw, bh), 5f))
                using (var bb = new SolidBrush(Color.FromArgb(230, 14, 17, 23)))
                using (var bpen = new Pen(StudioTheme.Accent, 1f))
                {
                    g.FillPath(bb, bp);
                    g.DrawPath(bpen, bp);
                }
                TextRenderer.DrawText(g, sizeTxt, StudioTheme.SmallFont, new Rectangle(bx, by, bw, bh), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            // Clean top hint pill
            string hint = Loc.T("Выделите область экрана мышью  ·  Esc или ПКМ — отмена", "Drag to select screen region  ·  Esc or Right-click to cancel");
            int hw = 430, hh = 34;
            int hx = (Width - hw) / 2, hy = 24;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath hp = StudioTheme.RoundRect(new RectangleF(hx, hy, hw, hh), 8f))
            using (var hb = new SolidBrush(Color.FromArgb(230, 16, 19, 25)))
            using (var hpen = new Pen(StudioTheme.HairlineStrong, 1f))
            {
                g.FillPath(hb, hp);
                g.DrawPath(hpen, hp);
            }
            TextRenderer.DrawText(g, hint, StudioTheme.BodyFont, new Rectangle(hx, hy, hw, hh), StudioTheme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _snapshot != null) _snapshot.Dispose();
            base.Dispose(disposing);
        }
    }
}
