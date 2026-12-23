using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DJGopMixer.Controls
{
    public class StudioFader : Control
    {
        private float _value = 1.0f;
        private bool _dragging;
        public event EventHandler<float>? ValueChanged;
        public Color AccentColor { get; set; } = Color.FromArgb(34, 211, 238);

        private static readonly Pen TickPen = new Pen(Color.FromArgb(65, 82, 108), 1);
        private static readonly Brush SlotBrush = new SolidBrush(Color.FromArgb(6, 9, 15));
        private static readonly Pen SlotBorder = new Pen(Color.FromArgb(40, 52, 72));
        private static readonly Pen CapPenOn = new Pen(Color.FromArgb(148, 163, 184));
        private static readonly Pen CapPenOff = new Pen(Color.FromArgb(55, 65, 81));
        private static readonly Brush CapBrushOn = new SolidBrush(Color.FromArgb(58, 72, 92));
        private static readonly Brush CapBrushOff = new SolidBrush(Color.FromArgb(30, 38, 50));

        public float Value
        {
            get => _value;
            set
            {
                float clamped = Math.Clamp(value, 0f, 1f);
                if (MathF.Abs(clamped - _value) > 0.0005f)
                {
                    _value = clamped;
                    Invalidate();
                }
            }
        }

        public StudioFader()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Width = 36;
            Height = 140;
            Cursor = Cursors.Hand;
        }

        private float YToValue(int y)
        {
            int capH = 20;
            int top = capH / 2 + 4;
            int bottom = Height - capH / 2 - 13;
            int span = Math.Max(1, bottom - top);
            return Math.Clamp(1f - (y - top) / (float)span, 0f, 1f);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Enabled && e.Button == MouseButtons.Left)
            {
                _dragging = true;
                SetFromUser(YToValue(e.Y));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging && Enabled) SetFromUser(YToValue(e.Y));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!Enabled) return;
            SetFromUser(_value + (e.Delta > 0 ? 0.03f : -0.03f));
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            if (Enabled) SetFromUser(1.0f);
        }

        private void SetFromUser(float v)
        {
            v = Math.Clamp(v, 0f, 1f);
            if (MathF.Abs(v - _value) > 0.0005f)
            {
                _value = v;
                Invalidate();
                ValueChanged?.Invoke(this, _value);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Color.FromArgb(14, 19, 30));

            int capH = 20;
            int capW = 26;
            int top = capH / 2 + 4;
            int bottom = Height - capH / 2 - 13;
            int span = Math.Max(1, bottom - top);
            int cx = Width / 2;

            for (int i = 0; i <= 10; i++)
            {
                int ty = top + (int)(span * (i / 10f));
                int len = (i % 2 == 0) ? 7 : 4;
                g.DrawLine(TickPen, cx - 5 - len, ty, cx - 5, ty);
                g.DrawLine(TickPen, cx + 5, ty, cx + 5 + len, ty);
            }

            var slotRect = new Rectangle(cx - 3, top - 2, 6, span + 4);
            g.FillRectangle(SlotBrush, slotRect);
            g.DrawRectangle(SlotBorder, slotRect);

            int capY = top + (int)(span * (1f - _value));
            if (Enabled && _value > 0.01f)
            {
                using var fillBrush = new SolidBrush(Color.FromArgb(170, AccentColor));
                g.FillRectangle(fillBrush, cx - 2, capY, 4, bottom - capY + 1);
            }

            var capRect = new Rectangle(cx - capW / 2, capY - capH / 2, capW, capH);
            g.FillRectangle(Enabled ? CapBrushOn : CapBrushOff, capRect);
            g.DrawRectangle(Enabled ? CapPenOn : CapPenOff, capRect);

            using var linePen = new Pen(Enabled ? AccentColor : Color.FromArgb(75, 85, 99), 2);
            g.DrawLine(linePen, capRect.Left + 3, capY, capRect.Right - 3, capY);
        }
    }

    /// <summary>
    /// Compact horizontal Balance slider (-1.0 L to +1.0 R). Double-click resets to center.
    /// </summary>
    public class StudioBalanceSlider : Control
    {
        private float _value; // -1..+1
        private bool _dragging;
        public event EventHandler<float>? ValueChanged;
        public Color AccentColor { get; set; } = Color.FromArgb(34, 211, 238);

        private static readonly Brush SlotBrush = new SolidBrush(Color.FromArgb(8, 12, 20));
        private static readonly Pen CenterPen = new Pen(Color.FromArgb(100, 116, 139));
        private static readonly Font TinyFont = new Font("Consolas", 6.2f, FontStyle.Bold);
        private static readonly Brush TextBrush = new SolidBrush(Color.FromArgb(148, 163, 184));

        public float Value
        {
            get => _value;
            set
            {
                float c = Math.Clamp(value, -1f, 1f);
                if (MathF.Abs(c - _value) > 0.005f) { _value = c; Invalidate(); }
            }
        }

        public StudioBalanceSlider()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Height = 16;
            Cursor = Cursors.Hand;
        }

        private float XToVal(int x)
        {
            int left = 12;
            int right = Width - 12;
            float t = Math.Clamp((x - left) / (float)Math.Max(1, right - left), 0f, 1f);
            float v = t * 2f - 1f;
            return MathF.Abs(v) < 0.08f ? 0f : v; // snap to center
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Enabled && e.Button == MouseButtons.Left) { _dragging = true; SetFromUser(XToVal(e.X)); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging && Enabled) SetFromUser(XToVal(e.X));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            if (Enabled) SetFromUser(0f);
        }

        private void SetFromUser(float v)
        {
            if (MathF.Abs(v - _value) > 0.005f)
            {
                _value = v;
                Invalidate();
                ValueChanged?.Invoke(this, _value);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Color.FromArgb(20, 27, 42));

            int left = 12;
            int right = Width - 12;
            int cy = Height / 2;
            int mid = (left + right) / 2;

            g.DrawString("L", TinyFont, TextBrush, 1, cy - 5);
            g.DrawString("R", TinyFont, TextBrush, Width - 10, cy - 5);

            g.FillRectangle(SlotBrush, left, cy - 2, Math.Max(1, right - left), 4);
            g.DrawLine(CenterPen, mid, cy - 5, mid, cy + 5);

            int thumbX = left + (int)(((_value + 1f) * 0.5f) * (right - left));
            using var b = new SolidBrush(Enabled ? AccentColor : Color.Gray);
            g.FillRectangle(b, thumbX - 3, cy - 5, 6, 10);
        }
    }

    public class ReactiveGlowPanel : Panel
    {
        private Color _glowColor = Color.FromArgb(34, 211, 238);
        private int _lastAlpha;
        public bool GlowEnabled { get; set; } = true;

        public ReactiveGlowPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.FromArgb(14, 19, 30);
        }

        public void SetGlow(Color color, float intensity)
        {
            _glowColor = color;
            int a = GlowEnabled ? (int)Math.Clamp(intensity * 255f, 0f, 255f) : 0;
            if (Math.Abs(a - _lastAlpha) >= 6)
            {
                _lastAlpha = a;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            int a = _lastAlpha;
            if (a > 8)
            {
                using var bgTint = new SolidBrush(Color.FromArgb(Math.Min(55, a / 4), _glowColor));
                g.FillRectangle(bgTint, 1, 1, Width - 2, Height - 2);

                using var penOuter = new Pen(Color.FromArgb(a, _glowColor), 2);
                g.DrawRectangle(penOuter, 1, 1, Width - 3, Height - 3);
            }
            else
            {
                using var penDim = new Pen(Color.FromArgb(35, 48, 68), 1);
                g.DrawRectangle(penDim, 0, 0, Width - 1, Height - 1);
            }
        }
    }
}
