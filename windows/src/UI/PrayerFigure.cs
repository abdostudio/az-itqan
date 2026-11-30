using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace AZItqan
{
    /// <summary>A simple line figure (no face) showing one prayer movement, in the AZ colours (port of PrayerFigure.swift).
    /// Joints live in a 200x190 box and are blended between keyframes. It only animates while visible (~30 fps).</summary>
    public sealed class PrayerFigure : FrameworkElement
    {
        public enum Motion { Takbir, Gaze, Qiyam, Recite, Ruku, Itidal, Sujud, BetweenSujud, Calm, Imam, Tashahhud, Taslim }
        public static readonly Motion[] Motions = { Motion.Takbir, Motion.Gaze, Motion.Qiyam, Motion.Recite, Motion.Ruku, Motion.Itidal, Motion.Sujud, Motion.BetweenSujud, Motion.Calm, Motion.Imam, Motion.Tashahhud, Motion.Taslim };

        public Motion Kind { get { return motion; } set { motion = value; keys = BuildKeys(); InvalidateVisual(); } }
        Motion motion;
        class Key { public Dictionary<string, Point> Pose; public double Move, Hold; }
        List<Key> keys; readonly DateTime t0 = DateTime.UtcNow; DateTime lastDraw; bool hooked;

        static Point P(double x, double y) { return new Point(x, y); }
        static Dictionary<string, Point> Merge(Dictionary<string, Point> a, params KeyValuePair<string, Point>[] kv)
        { var d = new Dictionary<string, Point>(a); foreach (var k in kv) d[k.Key] = k.Value; return d; }
        static KeyValuePair<string, Point> J(string k, double x, double y) { return new KeyValuePair<string, Point>(k, P(x, y)); }

        static readonly Dictionary<string, Point> Stand = new Dictionary<string, Point> { { "head", P(100, 38) }, { "neck", P(100, 56) }, { "hip", P(100, 108) }, { "knee", P(100, 140) }, { "ankle", P(100, 170) }, { "toe", P(88, 171) }, { "sh", P(100, 62) }, { "el", P(94, 84) }, { "ha", P(96, 90) } };
        static readonly Dictionary<string, Point> TakbirPose = Merge(Stand, J("el", 86, 70), J("ha", 88, 50));
        static readonly Dictionary<string, Point> LookDown = Merge(Stand, J("head", 97, 40));
        static readonly Dictionary<string, Point> RukuPose = new Dictionary<string, Point> { { "head", P(46, 104) }, { "neck", P(62, 108) }, { "hip", P(112, 108) }, { "knee", P(112, 140) }, { "ankle", P(110, 170) }, { "toe", P(98, 171) }, { "sh", P(66, 110) }, { "el", P(86, 124) }, { "ha", P(108, 136) } };
        static readonly Dictionary<string, Point> SujudPose = new Dictionary<string, Point> { { "head", P(52, 158) }, { "neck", P(70, 146) }, { "hip", P(132, 118) }, { "knee", P(112, 166) }, { "ankle", P(150, 168) }, { "toe", P(146, 171) }, { "sh", P(74, 148) }, { "el", P(90, 150) }, { "ha", P(68, 168) } };
        static readonly Dictionary<string, Point> Sit = new Dictionary<string, Point> { { "head", P(100, 76) }, { "neck", P(100, 94) }, { "hip", P(108, 146) }, { "knee", P(70, 166) }, { "ankle", P(118, 168) }, { "toe", P(130, 170) }, { "sh", P(100, 100) }, { "el", P(86, 128) }, { "ha", P(70, 150) } };
        static readonly Dictionary<string, Point> SitRight = Merge(Sit, J("head", 108, 76));
        static readonly Dictionary<string, Point> SitLeft = Merge(Sit, J("head", 92, 76));

        public PrayerFigure(Motion m) { IsHitTestVisible = false; FlowDirection = FlowDirection.LeftToRight; Kind = m; Loaded += (s, e) => Hook(); Unloaded += (s, e) => Unhook(); IsVisibleChanged += (s, e) => { if (IsVisible) Hook(); else Unhook(); }; }

        void Hook() { if (hooked || !IsVisible) return; hooked = true; CompositionTarget.Rendering += OnFrame; }
        void Unhook() { if (!hooked) return; hooked = false; CompositionTarget.Rendering -= OnFrame; }
        void OnFrame(object s, EventArgs e) { var n = DateTime.UtcNow; if ((n - lastDraw).TotalMilliseconds < 32) return; lastDraw = n; InvalidateVisual(); }

        List<Key> BuildKeys()
        {
            Func<Dictionary<string, Point>, double, double, Key> k = (p, m, h) => new Key { Pose = p, Move = m, Hold = h };
            switch (motion)
            {
                case Motion.Takbir: return new List<Key> { k(Stand, 0, .8), k(TakbirPose, .7, 1.4), k(Stand, .7, .8) };
                case Motion.Gaze: return new List<Key> { k(Stand, 0, .8), k(LookDown, .6, 2.6), k(Stand, .6, .4) };
                case Motion.Qiyam: case Motion.Recite: return new List<Key> { k(Stand, 0, 4.5) };
                case Motion.Ruku: case Motion.Calm: return new List<Key> { k(Stand, 0, .8), k(RukuPose, 1.0, 2.0), k(Stand, .8, .6) };
                case Motion.Itidal: return new List<Key> { k(RukuPose, 0, .8), k(Stand, 1.0, 2.0), k(RukuPose, .8, .4) };
                case Motion.Sujud: return new List<Key> { k(Stand, 0, .6), k(SujudPose, 1.4, 2.4), k(Stand, .9, .4) };
                case Motion.BetweenSujud: return new List<Key> { k(SujudPose, 0, .8), k(Sit, 1.0, 1.8), k(SujudPose, 1.0, .6) };
                case Motion.Imam: return new List<Key> { k(Stand, 0, .8), k(RukuPose, 1.0, 1.6), k(Stand, .8, .6) };
                case Motion.Tashahhud: return new List<Key> { k(Sit, 0, 4.5) };
                default: return new List<Key> { k(Sit, 0, .8), k(SitRight, .6, 1.0), k(Sit, .5, .2), k(SitLeft, .6, 1.0), k(Sit, .5, .6) };
            }
        }

        static double Ease(double x) { return x < 0.5 ? 2 * x * x : 1 - Math.Pow(-2 * x + 2, 2) / 2; }
        Dictionary<string, Point> Pose(double t, out bool holding)
        {
            var prev = keys[0].Pose;
            foreach (var k in keys)
            {
                if (t < k.Move) { holding = false; return Blend(prev, k.Pose, Ease(t / Math.Max(0.001, k.Move))); }
                t -= k.Move;
                if (t < k.Hold) { holding = true; return k.Pose; }
                t -= k.Hold; prev = k.Pose;
            }
            holding = false; return keys.Last().Pose;
        }
        static Dictionary<string, Point> Blend(Dictionary<string, Point> a, Dictionary<string, Point> b, double x)
        {
            var o = new Dictionary<string, Point>();
            foreach (var kv in a) { var w = b.ContainsKey(kv.Key) ? b[kv.Key] : kv.Value; o[kv.Key] = new Point(kv.Value.X + (w.X - kv.Value.X) * x, kv.Value.Y + (w.Y - kv.Value.Y) * x); }
            return o;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (keys == null) return;
            double W = ActualWidth, H = ActualHeight; if (W < 10 || H < 10) return;
            double total = keys.Sum(x => x.Move + x.Hold);
            double t = ((DateTime.UtcNow - t0).TotalSeconds) % total;
            double s = Math.Min(W / 200, H / 190);
            Func<Point, Point> pt = q => new Point(q.X * s + (W - 200 * s) / 2, q.Y * s);
            bool holding; var cur = Pose(t, out holding);
            var lime = AZ.Lime;
            if (motion == Motion.Imam)
            {
                bool h2; var lag = Pose(Math.Max(0, t - 0.6), out h2);
                Draw(dc, lag, pt, s, 46, false, 0.55);
            }
            Draw(dc, cur, pt, s, 0, holding && (motion == Motion.Ruku || motion == Motion.Itidal), 1);
            Action<Point, double, double> dot = (q, rx, ry) => { var c = pt(q); dc.DrawEllipse(lime, null, c, rx, ry); };
            if (motion == Motion.Sujud && holding) foreach (var q in new[] { P(48, 168), P(68, 169), P(112, 169), P(146, 171) }) dot(q, 5.6 * s, 5.6 * s);
            if (motion == Motion.Gaze && holding) dot(P(70, 172), 5 * s, 3 * s);
            if (motion == Motion.Recite) { int n = (int)(t / 0.9) % 4; for (int i = 0; i <= n; i++) dot(P(70 - i * 12, 40), 3 * s, 3 * s); }
            if (motion == Motion.Calm && holding)
            {
                double prog = Math.Min(1, Math.Max(0, (t - 1.8) / 2.0)); var c = pt(P(100, 70)); double r = 70 * s;
                if (prog > 0.01)
                {
                    var g = new StreamGeometry();
                    using (var ctx = g.Open())
                    {
                        double a0 = -Math.PI / 2, a1 = a0 + 2 * Math.PI * Math.Min(0.999, prog);
                        ctx.BeginFigure(new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0)), false, false);
                        ctx.ArcTo(new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1)), new Size(r, r), 0, prog > 0.5, SweepDirection.Clockwise, true, false);
                    }
                    dc.DrawGeometry(null, new Pen(lime, 3 * s) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
                }
            }
            if (motion == Motion.Tashahhud) dc.DrawLine(new Pen(lime, 5 * s) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, pt(P(70, 150)), pt(P(70, 140)));
        }

        void Draw(DrawingContext dc, Dictionary<string, Point> q, Func<Point, Point> pt, double s, double offset, bool glowBack, double alpha)
        {
            Func<string, Point> Pp = k => { var c = pt(q[k]); c.X += offset * s; return c; };
            var white = new SolidColorBrush(Color.FromArgb((byte)(255 * alpha), 255, 255, 255));
            Action<string, string, double, Brush> line = (a, b, w, col) => dc.DrawLine(new Pen(col, Math.Max(2.2, w * s * 1.7)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Pp(a), Pp(b));
            line("neck", "hip", 6, glowBack ? AZ.Lime : white);
            line("hip", "knee", 6, white); line("knee", "ankle", 6, white); line("ankle", "toe", 5, white);
            line("sh", "el", 5, white); line("el", "ha", 5, white);
            var h = Pp("head"); double r = Math.Max(4.5, 12 * s * 1.3);
            dc.DrawEllipse(white, null, h, r, r);
        }
    }
}
