using System;
using System.Drawing;
using System.Windows.Forms;

namespace DJGopMixer.Controls
{
    public class StudioVuMeter : Control
    {
        private float _level;
        private float _peak;
        private int _peakHoldTicks;
        private int _lastLitCount = -1;
        private int _lastPeakIdx = -2;
        public string ChannelLabel { get; set; } = "L";

        private const int SegmentCount = 30;
        private static readonly Brush BgBrush = new SolidBrush(Color.FromArgb(8, 11, 18));
        private static readonly Pen BorderPen = new Pen(Color.FromArgb(35, 48, 68));
        private static readonly Brush PeakBrush = Brushes.White;
        private static readonly Brush TextBrush = new SolidBrush(Color.FromArgb(148, 163, 184));
        private static readonly Font LabelFont = new Font("Segoe UI", 6.5f, FontStyle.Bold);
        private static readonly StringFormat CenterSf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        private static readonly Brush[] OnBrushes = new Brush[SegmentCount];
        private static readonly Brush[] OffBrushes = new Brush[SegmentCount];

        static StudioVuMeter()
        {
            var gOn = new SolidBrush(Color.FromArgb(34, 197, 94));
            var yOn = new SolidBrush(Color.FromArgb(234, 179, 8));
            var oOn = new SolidBrush(Color.FromArgb(249, 115, 22));
            var rOn = new SolidBrush(Color.FromArgb(239, 68, 68));

            var gOff = new SolidBrush(Color.FromArgb(14, 40, 22));
            var yOff = new SolidBrush(Color.FromArgb(44, 36, 10));
            var oOff = new SolidBrush(Color.FromArgb(48, 24, 10));
            var rOff = new SolidBrush(Color.FromArgb(50, 14, 14));

            for (int i = 0; i < SegmentCount; i++)
            {
                float ratio = (i + 1) / (float)SegmentCount;
                if (ratio <= 0.60f) { OnBrushes[i] = gOn; OffBrushes[i] = gOff; }
                else if (ratio <= 0.80f) { OnBrushes[i] = yOn; OffBrushes[i] = yOff; }
                else if (ratio <= 0.90f) { OnBrushes[i] = oOn; OffBrushes[i] = oOff; }
                else { OnBrushes[i] = rOn; OffBrushes[i] = rOff; }
            }
        }

        public StudioVuMeter()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            Width = 14;
            Height = 140;
        }

        public void SetLevel(float rawPeak)
        {
            // Perceptual curve so music dances realistically even at moderate volumes
            float perceptual = rawPeak > 0.0005f ? MathF.Pow(Math.Clamp(rawPeak, 0f, 1f), 0.55f) : 0f;

            if (perceptual >= _level)
                _level = perceptual; // instant attack
            else
                _level = MathF.Max(perceptual, _level - 0.032f); // snappy decay at 60 FPS

            if (_level >= _peak)
            {
                _peak = _level;
                _peakHoldTicks = 28;
            }
            else if (_peakHoldTicks > 0)
            {
                _peakHoldTicks--;
            }
            else
            {
                _peak = MathF.Max(0f, _peak - 0.018f);
            }

            int litCount = (int)(_level * SegmentCount + 0.001f);
            int peakIdx = _peak > 0.02f ? (int)MathF.Floor(_peak * SegmentCount) - 1 : -2;

            if (litCount != _lastLitCount || peakIdx != _lastPeakIdx)
            {
                _lastLitCount = litCount;
                _lastPeakIdx = peakIdx;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int w = Width;
            int h = Height;
            g.FillRectangle(BgBrush, 0, 0, w, h);
            g.DrawRectangle(BorderPen, 0, 0, w - 1, h - 1);

            int padTop = 3;
            int padBottom = 13;
            int availH = Math.Max(10, h - padTop - padBottom);
            float step = availH / (float)SegmentCount;
            float segH = MathF.Max(1f, step - 1f);
            int innerW = Math.Max(1, w - 4);

            int litCount = _lastLitCount < 0 ? 0 : _lastLitCount;
            int peakIdx = _lastPeakIdx;

            for (int i = 0; i < SegmentCount; i++)
            {
                float y = padTop + availH - (i + 1) * step;
                Brush b = (i == peakIdx) ? PeakBrush : (i < litCount ? OnBrushes[i] : OffBrushes[i]);
                g.FillRectangle(b, 2, y, innerW, segH);
            }

            g.DrawString(ChannelLabel, LabelFont, TextBrush, new RectangleF(0, h - 12, w, 11), CenterSf);
        }
    }
}
