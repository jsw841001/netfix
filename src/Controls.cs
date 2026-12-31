using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NetFix
{
    public sealed class CardPanel : Panel
    {
        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            float scale = g.DpiX / 96f;
            Theme.DrawCard(g, Width, Height, 12f * scale, scale);
        }
    }

    public sealed class FlatButton : Button
    {
        private Color _fill;
        private Color _hover;
        private Color _press;
        private Color _border;
        private Color _fore;
        private bool _over;
        private bool _down;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            UseMnemonic = false;
            BackColor = Theme.Bg;
            ForeColor = Color.White;
            Font = Theme.Font(9.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            SetColors(Theme.Primary, Theme.PrimaryHover, Theme.PrimaryDown, Theme.Primary, Color.White);
        }

        public void SetColors(Color fill, Color hover, Color press, Color border, Color fore)
        {
            _fill = fill;
            _hover = hover;
            _press = press;
            _border = border;
            _fore = fore;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _over = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _over = false;
            _down = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _down = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _down = false;
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            _over = false;
            _down = false;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float scale = g.DpiX / 96f;

            Color fill;
            Color border;
            Color fore;
            if (!Enabled)
            {
                fill = Color.FromArgb(241, 245, 249);
                border = Color.FromArgb(226, 232, 240);
                fore = Color.FromArgb(148, 163, 184);
            }
            else
            {
                fill = _down ? _press : (_over ? _hover : _fill);
                border = _border;
                fore = _fore;
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1f), Math.Max(1f, Height - 1f));
            using (GraphicsPath path = Theme.RoundRect(rect, 8f * scale))
            using (SolidBrush brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
                if (border.A > 0)
                {
                    using (Pen pen = new Pen(border, Math.Max(1f, scale)))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                new Rectangle(0, 0, Width, Height),
                fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            if (Focused && ShowFocusCues)
            {
                RectangleF focusRect = new RectangleF(4f * scale, 4f * scale, Math.Max(1f, Width - 8f * scale), Math.Max(1f, Height - 8f * scale));
                using (GraphicsPath path = Theme.RoundRect(focusRect, 5f * scale))
                using (Pen pen = new Pen(Color.FromArgb(150, fore), Math.Max(1f, scale)))
                {
                    pen.DashStyle = DashStyle.Dot;
                    g.DrawPath(pen, path);
                }
            }
        }
    }

    public sealed class BrandMark : Control
    {
        public BrandMark()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color background = Parent != null ? Parent.BackColor : Theme.Bg;
            g.Clear(background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float w = Width;
            float h = Height;
            float size = Math.Min(w, h);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, w - 1f), Math.Max(1f, h - 1f));
            using (GraphicsPath path = Theme.RoundRect(rect, size * 0.25f))
            using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(0f, 0f, w, h), Color.FromArgb(37, 99, 235), Color.FromArgb(14, 165, 233), 50f))
            {
                g.FillPath(brush, path);
            }

            float cx = w * 0.5f;
            float cy = h * 0.755f;
            using (Pen pen = new Pen(Color.White, Math.Max(1.6f, size * 0.085f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float[] radii = { 0.20f, 0.34f, 0.48f };
                foreach (float factor in radii)
                {
                    float radius = size * factor;
                    g.DrawArc(pen, cx - radius, cy - radius, radius * 2f, radius * 2f, 225f, 90f);
                }
            }

            float dot = size * 0.075f;
            using (SolidBrush white = new SolidBrush(Color.White))
            {
                g.FillEllipse(white, cx - dot, cy - dot, dot * 2f, dot * 2f);
            }

            float badge = size * 0.36f;
            float bx = w - badge - 1f;
            float by = h - badge - 1f;
            using (SolidBrush green = new SolidBrush(Color.FromArgb(34, 197, 94)))
            {
                g.FillEllipse(green, bx, by, badge, badge);
            }
            using (Pen ring = new Pen(Color.White, Math.Max(1.4f, size * 0.06f)))
            {
                g.DrawEllipse(ring, bx, by, badge, badge);
            }
            using (Pen checkPen = new Pen(Color.White, Math.Max(1.5f, size * 0.07f)))
            {
                checkPen.StartCap = LineCap.Round;
                checkPen.EndCap = LineCap.Round;
                checkPen.LineJoin = LineJoin.Round;
                PointF[] points =
                {
                    new PointF(bx + badge * 0.26f, by + badge * 0.53f),
                    new PointF(bx + badge * 0.44f, by + badge * 0.70f),
                    new PointF(bx + badge * 0.75f, by + badge * 0.31f)
                };
                g.DrawLines(checkPen, points);
            }
        }
    }

    public sealed class StatusGlyph : Control
    {
        private CheckState _state = CheckState.Unknown;

        public StatusGlyph()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            TabStop = false;
        }

        public CheckState State
        {
            get { return _state; }
            set
            {
                if (_state != value)
                {
                    _state = value;
                    Invalidate();
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float scale = g.DpiX / 96f;
            float d = Math.Min(Width, Height) - 2f * scale;
            float x = (Width - d) / 2f;
            float y = (Height - d) / 2f;
            Color tone = Theme.ToneFg(_state);

            using (SolidBrush circle = new SolidBrush(Theme.ToneBg(_state)))
            {
                g.FillEllipse(circle, x, y, d, d);
            }

            float cx = x + d * 0.5f;
            float cy = y + d * 0.5f;
            using (Pen pen = new Pen(tone, Math.Max(2.2f, d * 0.085f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                switch (_state)
                {
                    case CheckState.Ok:
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(x + d * 0.27f, y + d * 0.52f),
                            new PointF(x + d * 0.43f, y + d * 0.68f),
                            new PointF(x + d * 0.74f, y + d * 0.32f)
                        });
                        break;
                    case CheckState.Fail:
                        g.DrawLine(pen, x + d * 0.34f, y + d * 0.34f, x + d * 0.66f, y + d * 0.66f);
                        g.DrawLine(pen, x + d * 0.66f, y + d * 0.34f, x + d * 0.34f, y + d * 0.66f);
                        break;
                    case CheckState.Warn:
                        g.DrawLine(pen, cx, y + d * 0.28f, cx, y + d * 0.55f);
                        using (SolidBrush dot = new SolidBrush(tone))
                        {
                            float r = d * 0.065f;
                            g.FillEllipse(dot, cx - r, y + d * 0.70f - r, r * 2f, r * 2f);
                        }
                        break;
                    case CheckState.Running:
                        using (SolidBrush dots = new SolidBrush(tone))
                        {
                            float r = d * 0.055f;
                            g.FillEllipse(dots, cx - d * 0.18f - r, cy - r, r * 2f, r * 2f);
                            g.FillEllipse(dots, cx - r, cy - r, r * 2f, r * 2f);
                            g.FillEllipse(dots, cx + d * 0.18f - r, cy - r, r * 2f, r * 2f);
                        }
                        break;
                    default:
                        g.DrawLine(pen, cx - d * 0.16f, cy, cx + d * 0.16f, cy);
                        break;
                }
            }
        }
    }

    public sealed class CheckStrip : Control
    {
        private readonly CheckState[] _states = new CheckState[4];
        private readonly string[] _values = new string[4];
        private readonly string[] _labels = { "网卡", "网关", "DNS", "互联网" };
        private readonly Font _labelFont;
        private readonly Font _valueFont;

        public CheckStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            TabStop = false;
            _labelFont = Theme.Font(8.25f, FontStyle.Regular);
            _valueFont = Theme.Font(9.75f, FontStyle.Bold);
            for (int i = 0; i < 4; i++)
            {
                _states[i] = CheckState.Unknown;
                _values[i] = "—";
            }
        }

        public void SetCheck(int index, CheckState state, string value)
        {
            if (index < 0 || index > 3)
            {
                return;
            }
            _states[index] = state;
            _values[index] = string.IsNullOrEmpty(value) ? "—" : value;
            Invalidate();
        }

        public void SetAll(CheckState state, string value)
        {
            for (int i = 0; i < 4; i++)
            {
                _states[i] = state;
                _values[i] = string.IsNullOrEmpty(value) ? "—" : value;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float scale = g.DpiX / 96f;
            Theme.DrawCard(g, Width, Height, 12f * scale, scale);

            float inset = 6f * scale;
            float columnWidth = (Width - inset * 2f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                float x = inset + i * columnWidth;
                if (i > 0)
                {
                    using (Pen separator = new Pen(Theme.Border, Math.Max(1f, scale)))
                    {
                        g.DrawLine(separator, x, 17f * scale, x, Height - 19f * scale);
                    }
                }

                CheckState state = _states[i];
                Color tone = state == CheckState.Unknown ? Theme.Faint : Theme.ToneFg(state);
                float dotX = x + 22f * scale;
                float dotY = 25f * scale;
                using (SolidBrush halo = new SolidBrush(Theme.ToneBg(state)))
                {
                    g.FillEllipse(halo, dotX - 10f * scale, dotY - 10f * scale, 20f * scale, 20f * scale);
                }
                using (SolidBrush dot = new SolidBrush(tone))
                {
                    g.FillEllipse(dot, dotX - 3.5f * scale, dotY - 3.5f * scale, 7f * scale, 7f * scale);
                }

                int textX = (int)Math.Round(x + 40f * scale);
                int textW = (int)Math.Round(Math.Max(20f, columnWidth - 50f * scale));
                Rectangle labelRect = new Rectangle(textX, (int)Math.Round(12f * scale), textW, (int)Math.Round(25f * scale));
                Rectangle valueRect = new Rectangle(textX, (int)Math.Round(34f * scale), textW + (int)Math.Round(4f * scale), (int)Math.Round(30f * scale));

                const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, _labels[i], _labelFont, labelRect, Theme.Muted, flags);
                TextRenderer.DrawText(g, _values[i], _valueFont, valueRect, tone, flags);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _labelFont.Dispose();
                _valueFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public sealed class PillLabel : Control
    {
        private readonly Font _font;
        private string _value = "";
        private CheckState _state = CheckState.Unknown;

        public PillLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            TabStop = false;
            _font = Theme.Font(8.5f, FontStyle.Bold);
        }

        public void SetValue(string text, CheckState state)
        {
            _value = text ?? "";
            _state = state;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1f), Math.Max(1f, Height - 1f));
            using (GraphicsPath path = Theme.RoundRect(rect, Height / 2f))
            using (SolidBrush brush = new SolidBrush(Theme.ToneBg(_state)))
            {
                g.FillPath(brush, path);
            }

            TextRenderer.DrawText(
                g,
                _value,
                _font,
                new Rectangle(0, 0, Width, Height),
                Theme.ToneFg(_state),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _font.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public sealed class ActivityBar : Control
    {
        private readonly Timer _timer;
        private bool _active;
        private float _phase;

        public ActivityBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            TabStop = false;
            _timer = new Timer();
            _timer.Interval = 30;
            _timer.Tick += delegate
            {
                _phase += 0.028f;
                if (_phase > 1f)
                {
                    _phase -= 1f;
                }
                Invalidate();
            };
        }

        public bool Active
        {
            get { return _active; }
            set
            {
                if (_active == value)
                {
                    return;
                }
                _active = value;
                if (_active)
                {
                    _phase = 0f;
                    _timer.Start();
                }
                else
                {
                    _timer.Stop();
                }
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            if (!_active)
            {
                return;
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float scale = g.DpiX / 96f;
            float h = Math.Max(2f, Height - 1f);
            RectangleF trackRect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1f), h);
            using (GraphicsPath track = Theme.RoundRect(trackRect, h / 2f))
            {
                using (SolidBrush trackBrush = new SolidBrush(Theme.Border))
                {
                    g.FillPath(trackBrush, track);
                }

                float segmentWidth = Math.Max(70f * scale, Width * 0.24f);
                float travel = Width + segmentWidth;
                float x = -segmentWidth + travel * _phase;
                RectangleF segmentRect = new RectangleF(x, 0.5f, segmentWidth, h);
                g.SetClip(track, CombineMode.Intersect);
                using (GraphicsPath segment = Theme.RoundRect(segmentRect, h / 2f))
                using (LinearGradientBrush brush = new LinearGradientBrush(segmentRect, Color.FromArgb(96, 165, 250), Theme.Primary, 0f))
                {
                    g.FillPath(brush, segment);
                }
                g.ResetClip();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
