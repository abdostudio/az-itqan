using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace AZItqan
{
    /// <summary>After «صلّيت»: the adhkar drop out of the island one by one — a black pill stretches out of the notch on a neck,
    /// detaches, shows its words, then flows back. Drawn directly (no layout) and only while playing; hovering pauses it.</summary>
    public sealed class DropWindow : Window
    {
        class Pill { public string Text, Badge; public Size Size; public double Hold; }
        const double Down = 0.55, Up = 0.42, Gap = 0.06, MaxW = 360, GapY = 10, WinW = 460, WinH = 150;

        readonly Surface surface = new Surface();
        List<Pill> pills = new List<Pill>();
        double clock, total; bool hooked, frozen; DateTime last; Action onFinish;
        double scale = 1;

        public DropWindow()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true;
            ResizeMode = ResizeMode.NoResize; ShowActivated = false; Focusable = false; IsHitTestVisible = false; Width = WinW; Height = WinH; Title = "AZ Itqan Drop";
            Content = surface; surface.Owner = this;
            SourceInitialized += (s, e) =>
            {
                Native.MakeToolWindow(this, true);
                var h = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                Native.SetExStyle(h, Native.GetExStyle(h) | Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED);
            };
        }

        public bool IsPlaying { get { return hooked; } }

        public void Play(List<Content.DhikrLine> lines, Action finished)
        {
            Stop(false);
            onFinish = finished; pills = new List<Pill>();
            foreach (var l in lines)
            {
                string whole = string.Join(l.Counts == null ? (Lang.En ? ", " : "، ") : " · ", l.Phrases);
                string badge = l.Badge ?? (l.Counts != null ? (l.Counts.Count > 1 ? L.tr("٣٣ مرة") : L.trf("%@ مرات", AR.Num(l.Counts[0]))) : null);
                var size = Measure(whole, badge == null ? 0 : 64);
                int words = whole.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
                double hold = Math.Max(2.0, Math.Min(8, 1.6 + words * 0.4));
                int reps = l.Counts == null ? Math.Max(1, l.Times) : 1;
                for (int i = 0; i < reps; i++) pills.Add(new Pill { Text = whole, Badge = badge, Size = size, Hold = l.Times > 1 && l.Counts == null ? 1.0 : hold });
            }
            total = pills.Sum(p => Down + p.Hold + Up + Gap);
            clock = 0; frozen = false;
            var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds; scale = Native.ScaleFor(b);
            Left = b.X / scale + (b.Width / scale - WinW) / 2; Top = b.Y / scale + 30;
            Visibility = Visibility.Visible;
            Native.Place(this, b.X + (b.Width - (int)(WinW * scale)) / 2, b.Y + (int)(30 * scale), (int)(WinW * scale), (int)(WinH * scale), true, true);
            last = DateTime.UtcNow; hooked = true; CompositionTarget.Rendering += Frame;
        }

        public void Stop(bool callFinish)
        {
            if (hooked) { CompositionTarget.Rendering -= Frame; hooked = false; }
            Visibility = Visibility.Hidden; surface.Clear();
            if (callFinish) { var f = onFinish; onFinish = null; if (f != null) f(); }
        }

        static Size Measure(string text, double extra)
        {
            var ft = Format(text, MaxW - 32 - extra, Brushes.White);
            int lines = Math.Max(1, Math.Min(3, (int)Math.Ceiling(ft.Height / 17)));
            return new Size(Math.Min(MaxW, Math.Max(100, Math.Ceiling(ft.WidthIncludingTrailingWhitespace) + 32 + extra)), 14 + lines * 19);
        }
        static FormattedText Format(string text, double maxW, Brush fg)
        {
            var ft = new FormattedText(text, CultureInfo.CurrentUICulture, Lang.Dir, new Typeface(AZ.Ui, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12.5, fg, 1.0)
            { MaxTextWidth = Math.Max(60, maxW), MaxTextHeight = 80, TextAlignment = TextAlignment.Center, Trimming = TextTrimming.CharacterEllipsis };
            return ft;
        }

        void Frame(object s, EventArgs ev)
        {
            var now = DateTime.UtcNow; double dt = Math.Min(0.05, (now - last).TotalSeconds); last = now;
            // hover pauses the clock (the cursor over the visible pill)
            frozen = surface.PillRect.HasValue && HoverIn(surface.PillRect.Value);
            if (!frozen) clock += dt;
            if (clock >= total) { Stop(true); return; }
            double t = clock;
            foreach (var p in pills)
            {
                double len = Down + p.Hold + Up + Gap;
                if (t < len) { surface.Update(p, t); return; }
                t -= len;
            }
        }

        bool HoverIn(Rect r)
        {
            try
            {
                var m = System.Windows.Forms.Control.MousePosition;
                var tl = PointToScreen(new Point(0, 0));
                double x = (m.X - tl.X) / scale, y = (m.Y - tl.Y) / scale;
                r.Inflate(6, 6); return r.Contains(x, y);
            }
            catch { return false; }
        }

        sealed class Surface : FrameworkElement
        {
            public DropWindow Owner; Pill pill; double t; public Rect? PillRect;
            public void Clear() { pill = null; PillRect = null; InvalidateVisual(); }
            public void Update(Pill p, double time) { pill = p; t = time; InvalidateVisual(); }
            static double Ease(double x) { x = Math.Max(0, Math.Min(1, x)); return x < 0.5 ? 2 * x * x : 1 - Math.Pow(-2 * x + 2, 2) / 2; }

            protected override void OnRender(DrawingContext dc)
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, WinW, WinH));
                if (pill == null) return;
                double e, textA;
                if (t < Down) { double x = t / Down; e = Ease(x); textA = Math.Max(0, (x - 0.75) * 4); }
                else if (t < Down + pill.Hold) { e = 1; textA = 1; }
                else { double x = Math.Min(1, (t - Down - pill.Hold) / Up); e = Ease(1 - x); textA = Math.Max(0, (0.55 - x) * 4); if (t >= Down + pill.Hold + Up) { e = 0; textA = 0; } }
                double pw = pill.Size.Width, ph = pill.Size.Height, cx = WinW / 2;
                // the pill rises out of the notch (y=-ph .. GapY) on a neck that thins and snaps
                double top = -ph * (1 - e) + GapY * e - (e < 1 ? 2 : 0);
                double hold = t >= Down && t < Down + pill.Hold ? Math.Sin((t - Down) * 2.2) * 1.2 : 0;
                top += hold;
                double visible = Math.Min(e * 1.4, 1);
                double neckW = Math.Max(0, 54 * (1 - Math.Pow(e, 1.6)));
                if (neckW > 1.5)
                {
                    var neck = new StreamGeometry();
                    using (var c = neck.Open())
                    {
                        double y0 = -2, y1 = top + ph * 0.5, mid = Math.Max(2, neckW * 0.45);
                        c.BeginFigure(new Point(cx - neckW / 2, y0), true, true);
                        c.LineTo(new Point(cx + neckW / 2, y0), true, false);
                        c.BezierTo(new Point(cx + mid / 2, y0 + (y1 - y0) * 0.35), new Point(cx + mid / 2, y0 + (y1 - y0) * 0.65), new Point(cx + Math.Min(pw / 2 - 20, neckW * 0.8), y1), true, false);
                        c.LineTo(new Point(cx - Math.Min(pw / 2 - 20, neckW * 0.8), y1), true, false);
                        c.BezierTo(new Point(cx - mid / 2, y0 + (y1 - y0) * 0.65), new Point(cx - mid / 2, y0 + (y1 - y0) * 0.35), new Point(cx - neckW / 2, y0), true, false);
                    }
                    neck.Freeze(); dc.DrawGeometry(Brushes.Black, null, neck);
                }
                var rect = new Rect(cx - pw / 2, top, pw, ph);
                PillRect = top > -ph * 0.5 && e > 0.3 ? rect : (Rect?)null;
                dc.DrawRoundedRectangle(Brushes.Black, new Pen(new SolidColorBrush(Color.FromArgb((byte)(40 * Math.Min(1, e * 2)), 255, 255, 255)), 0.8), rect, UI.R, UI.R);
                if (textA > 0.01)
                {
                    double extra = pill.Badge == null ? 0 : 64;
                    var ft = Format(pill.Text, pw - 32 - extra, new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Min(1, textA)), 255, 255, 255)));
                    double tx = cx - pw / 2 + 24 + (Lang.En ? 0 : 0);
                    // centre the text block in the area not used by the badge
                    double areaX = cx - pw / 2 + 16 + (Lang.En ? 0 : extra), areaW = pw - 32 - extra;
                    ft.MaxTextWidth = areaW; ft.TextAlignment = TextAlignment.Center;
                    dc.DrawText(ft, new Point(areaX, top + (ph - ft.Height) / 2));
                    if (pill.Badge != null)
                    {
                        var bt = new FormattedText(pill.Badge, CultureInfo.CurrentUICulture, Lang.Dir, new Typeface(AZ.Ui, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 11, new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Min(1, textA)), 5, 11, 36)), 1.0);
                        double bw = bt.WidthIncludingTrailingWhitespace + 18, bh = 22;
                        double bx = Lang.En ? cx + pw / 2 - 14 - bw : cx - pw / 2 + 14;
                        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Min(1, textA)), 212, 255, 36)), null, new Rect(bx, top + (ph - bh) / 2, bw, bh), 6, 6);
                        dc.DrawText(bt, new Point(bx + 9, top + (ph - bt.Height) / 2));
                    }
                }
            }
        }
    }
}
