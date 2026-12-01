using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AZItqan
{
    public enum LockEnd { Prayed, TimeUp, Snoozed, Emergency }
    public enum LockStage { Main, Snooze, Proof }
    public enum Reflect { Read, Ayah, Dua }

    public sealed class LockModel
    {
        public Prayer Prayer = Prayer.Dhuhr; public bool Friday, IsTest, ShowBuddy;
        public DateTime AdhanTime = DateTime.UtcNow, ShownAt = DateTime.UtcNow, SnoozeUnlockAt = DateTime.UtcNow, SnoozeWindowEnd = DateTime.UtcNow;
        public string Headline = "", Note, Pledge = "", Tz;
        public Msg Message = new Msg(""), Palestine = new Msg(""), SnoozeLine = new Msg(""), SnoozeHadith = new Msg(""), ProofDua = new Msg(""), PledgeNote = new Msg("");
        public int SnoozesLeft = 1, SnoozeMinutes = 5, TipIndex, Streak;
        public LockStage Stage = LockStage.Main; public Reflect Reflect = Reflect.Read;
        public List<string> ReflectSurahs = new List<string>(); public string ReflectText = "";
        public HashSet<Prayer> TodayDone = new HashSet<Prayer>();
        public double DoneAfter = 180, EmergencyHold = 2;
        public bool AllowEmergency = true;
        public TimeZoneInfo TimeZone = TimeZoneInfo.Local;

        public bool CanSnooze(DateTime now) { return SnoozesLeft > 0 && now < SnoozeWindowEnd; }

        public static readonly List<Msg> ProofDuas = new List<Msg> {
            new Msg(L.tr("ربنا تقبّل منّا إنك أنت السميع العليم"), L.tr("البقرة ١٢٧")),
            new Msg(L.tr("ربِّ اجعلني مقيم الصلاة ومن ذريتي، ربنا وتقبّل دعاء"), L.tr("إبراهيم ٤٠")),
            new Msg(L.tr("اللهم أعنّي على ذكرك وشكرك وحسن عبادتك"), L.tr("رواه أبو داود")),
            new Msg(L.tr("اللهم اجعلها خالصة لوجهك الكريم")),
            new Msg(L.tr("الحمد لله الذي هدانا لهذا وما كنا لنهتدي لولا أن هدانا الله"), L.tr("الأعراف ٤٣")) };
        public static readonly List<Msg> Pledges = new[] { "والله صلّيت", "أُشهد الله إني صلّيت", "الحمد لله… صلّيت", "ربنا شاهد إني صلّيت", "صلّيت، والله على ما أقول شهيد",
            "قمت وصلّيت، الحمد لله", "صلّيتها بفضل الله", "أُشهد الله إني صلّيت في وقتها", "والله قمت وصلّيت", "الله يشهد إني صلّيت" }.Select(x => new Msg(L.tr(x))).ToList();
        public static readonly List<Msg> PledgeNotes = new List<Msg> {
            new Msg(L.tr("الصلاة بينك وبين ربنا… الأداة بتفكّرك بس")), new Msg(L.tr("ألم يعلم بأن الله يرى"), L.tr("العلق ١٤")),
            new Msg(L.tr("ما يلفظ من قول إلا لديه رقيب عتيد"), L.tr("ق ١٨")), new Msg(L.tr("الكلمة دي أمانة… وربنا مطّلع")),
            new Msg(L.tr("يعلم خائنة الأعين وما تخفي الصدور"), L.tr("غافر ١٩")), new Msg(L.tr("لو لسه مصلّيتش، مفيش مشكلة… قوم صلّي وارجع")) };
        public static readonly Rotator ProofRot = new Rotator("recent.proofDua", 2), PledgeRot = new Rotator("recent.pledge", 4), PledgeNoteRot = new Rotator("recent.pledgeNote", 3);

        /// <summary>Adds what was picked/written to today's journal (merging).</summary>
        public void SaveReflection()
        {
            string text = (ReflectText ?? "").Trim();
            if (ReflectSurahs.Count == 0 && text.Length == 0) return;
            var e = Journal.Entry(DateTime.Now);
            foreach (var n in ReflectSurahs) if (!e.Surahs.Contains(n)) e.Surahs.Add(n);
            Func<string, string> add = old => old.Length == 0 ? text : (text.Length == 0 ? old : old + "\n" + text);
            switch (Reflect) { case Reflect.Read: if (text.Length > 0) e.ReadNext = add(e.ReadNext); break; case Reflect.Ayah: e.Ayah = add(e.Ayah); break; default: e.DuaSelf = add(e.DuaSelf); break; }
            Journal.Save(e, DateTime.Now);
        }
    }

    /// <summary>A capsule that fills while pressed and fires after N seconds.</summary>
    public sealed class HoldButton : Border
    {
        readonly Border fill = new Border { HorizontalAlignment = HorizontalAlignment.Right, Width = 0 }; readonly TextBlock label; readonly bool prominent; readonly Brush tint;
        readonly string title, holdingTitle; readonly double seconds; DispatcherTimer timer; DateTime start; Action action; bool fired;
        public HoldButton(string title, string holdingTitle, double seconds, bool prominent, Brush tint, Action action)
        {
            this.title = title; this.holdingTitle = holdingTitle; this.seconds = seconds; this.prominent = prominent; this.tint = tint ?? AZ.Lime; this.action = action;
            Width = prominent ? 360 : 200; Height = prominent ? 50 : 36; CornerRadius = new CornerRadius(UI.R); Clip = new RectangleGeometry(new Rect(0, 0, Width, Height), UI.R, UI.R); Cursor = Cursors.Hand; ClipToBounds = true; FlowDirection = FlowDirection.LeftToRight;
            Background = prominent ? AZ.B(0xFFFFFF, 0.10) : UI.Tint(this.tint, 0.10); BorderBrush = prominent ? UI.Tint(AZ.Lime, 0.5) : UI.Tint(this.tint, 0.4); BorderThickness = new Thickness(0.9);
            fill.Background = prominent ? (Brush)AZ.AccentGradient : UI.Tint(this.tint, 0.35);
            label = new TextBlock { Text = title, FontSize = prominent ? 15 : 12, FontWeight = prominent ? FontWeights.Bold : FontWeights.Medium, Foreground = prominent ? Brushes.White : this.tint,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontFamily = AZ.Ui, FlowDirection = Lang.Dir };
            var g = new Grid(); g.Children.Add(fill); g.Children.Add(label); Child = g;
            MouseLeftButtonDown += (s, e) => Begin(); MouseLeftButtonUp += (s, e) => Cancel(); MouseLeave += (s, e) => Cancel();
        }
        void Begin()
        {
            fired = false; start = DateTime.UtcNow; label.Text = holdingTitle;
            if (timer == null) { timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; timer.Tick += (s, e) => Step(); }
            timer.Start(); CaptureMouse();
        }
        void Step()
        {
            double p = Math.Min(1, (DateTime.UtcNow - start).TotalSeconds / seconds);
            fill.Width = ActualWidth * p;
            if (prominent) label.Foreground = p > 0.5 ? AZ.Navy : Brushes.White;
            if (p >= 1 && !fired) { fired = true; timer.Stop(); ReleaseMouseCapture(); var a = action; if (a != null) a(); }
        }
        void Cancel()
        {
            if (timer != null) timer.Stop(); if (IsMouseCaptured) ReleaseMouseCapture();
            fill.Width = 0; label.Text = title; label.Foreground = prominent ? Brushes.White : tint;
        }
        public void SetTitle(string t) { if (!fired && fill.Width == 0) label.Text = t; }
    }

    /// <summary>Thin progress ring.</summary>
    public sealed class Ring : FrameworkElement
    {
        public double Progress { get { return p; } set { p = Math.Max(0, Math.Min(1, value)); InvalidateVisual(); } }
        double p; public Brush Stroke = AZ.Lime; public string Center = "";
        public string Caption = "";
        public Ring() { Width = 116; Height = 116; FlowDirection = FlowDirection.LeftToRight; Stroke = new LinearGradientBrush(AZ.C(0x5968F3), AZ.C(AZ.LimeHex), 45); }
        protected override void OnRender(DrawingContext dc)
        {
            var c = new Point(ActualWidth / 2, ActualHeight / 2); double r = Math.Min(ActualWidth, ActualHeight) / 2 - 5;
            dc.DrawEllipse(null, new Pen(AZ.B(0xFFFFFF, 0.10), 5), c, r, r);
            if (p > 0.005)
            {
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    double a0 = -Math.PI / 2, a1 = a0 + 2 * Math.PI * Math.Min(0.9995, p);
                    ctx.BeginFigure(new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0)), false, false);
                    ctx.ArcTo(new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1)), new Size(r, r), 0, p > 0.5, SweepDirection.Clockwise, true, false);
                }
                dc.DrawGeometry(null, new Pen(Stroke, 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
            }
            var ft = new FormattedText(Center, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(AZ.Ui, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 26, AZ.Lime, 1.0);
            var cap = new FormattedText(Caption, System.Globalization.CultureInfo.CurrentCulture, Lang.Dir, new Typeface(AZ.Ui, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 10, AZ.Muted, 1.0) { TextAlignment = TextAlignment.Center };
            dc.DrawText(ft, new Point(c.X - ft.Width / 2, c.Y - ft.Height / 2 - 7));
            dc.DrawText(cap, new Point(c.X, c.Y + 13));
        }
    }

    /// <summary>QR code drawn from QRCoder's module matrix (no System.Drawing).</summary>
    public sealed class QrView : FrameworkElement
    {
        readonly bool[,] m; readonly int n;
        public QrView(string text, double size)
        {
            Width = Height = size; FlowDirection = FlowDirection.LeftToRight;
            try
            {
                using (var gen = new QRCoder.QRCodeGenerator())
                using (var data = gen.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M))
                {
                    var mm = data.ModuleMatrix; n = mm.Count; m = new bool[n, n];
                    for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) m[y, x] = mm[y][x];
                }
            }
            catch { n = 0; }
        }
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRoundedRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight), 10, 10);
            if (n == 0) return;
            double pad = 10, cell = (ActualWidth - 2 * pad) / n;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (m[y, x]) dc.DrawRectangle(Brushes.Black, null, new Rect(pad + x * cell, pad + y * cell, cell + 0.4, cell + 0.4));
        }
    }

    /// <summary>Shows the prayer screen on every monitor; blocks Alt+Tab/Alt+F4/Win; emergency always ends it.</summary>
    public sealed class LockController
    {
        public readonly LockModel Model = new LockModel();
        readonly List<LockWindow> windows = new List<LockWindow>(); readonly KeyboardBlocker blocker = new KeyboardBlocker();
        DispatcherTimer timer; DateTime shownAt; LockWindow primary;
        public event Action<LockEnd> Ended;
        public bool IsShowing { get { return windows.Count > 0; } }
        const double MaxMinutes = 45;     // absolute safety net: never trap the user
        /// <summary>Same rule as the Mac: the arch takes whatever the buttons and footer (~330) leave.</summary>
        public static double ArchScale(double screenHeight) { return Math.Min(1, Math.Max(0.55, (screenHeight - 330) / 790)); }

        public void Show(Prayer p, DateTime adhanUtc, AppSettings s, int snoozesLeft, bool friday, string note, bool test, TimeZoneInfo tz, double? doneAfterSeconds = null, bool allowEmergency = true)
        {
            string head; Msg msg; MessagePicker.AdhanMessage(p, friday, out head, out msg);
            var m = Model; m.Prayer = p; m.Friday = friday; m.AdhanTime = adhanUtc; m.ShownAt = DateTime.UtcNow; m.Headline = head; m.Message = msg;
            m.Palestine = MessagePicker.PalestineR.Pick(Content.PalestineItems); m.SnoozesLeft = snoozesLeft; m.DoneAfter = doneAfterSeconds ?? s.DoneAfterMinutes * 60; m.EmergencyHold = s.EmergencyHoldSeconds;
            var st = Kv.Open("state"); int n = st.Int("guide.next"); st.Set("guide.next", n + 1); m.TipIndex = n % PrayerFigure.Motions.Length;
            m.SnoozeMinutes = s.SnoozeMinutes; m.SnoozeWindowEnd = adhanUtc.AddMinutes(s.SnoozeWindowMinutes); m.TimeZone = tz;
            m.Stage = LockStage.Main; m.IsTest = test; m.ShowBuddy = false; m.AllowEmergency = allowEmergency; m.ProofDua = LockModel.ProofRot.Pick(LockModel.ProofDuas);
            m.Pledge = LockModel.PledgeRot.Pick(LockModel.Pledges).Text; m.PledgeNote = LockModel.PledgeNoteRot.Pick(LockModel.PledgeNotes); m.Note = note;
            m.Streak = PrayerLog.Streak(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz)); m.TodayDone = PrayerLog.Prayed(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz));

            if (windows.Count == 0)
            {
                shownAt = DateTime.UtcNow;
                foreach (var scr in System.Windows.Forms.Screen.AllScreens)
                {
                    var b = scr.Bounds; double scale = Native.ScaleFor(b);
                    double sc = ArchScale(b.Height / scale);
                    bool prim = scr.Primary;
                    var w = new LockWindow(m, prim, sc, Finish, () => AdhanPlayer.IsPlaying);
                    w.Left = b.X / scale; w.Top = b.Y / scale; w.Width = b.Width / scale; w.Height = b.Height / scale;
                    windows.Add(w); if (prim) primary = w;
                }
                if (primary == null) primary = windows[0];
                foreach (var w in windows) w.Show();
                // exact physical placement
                int i = 0;
                foreach (var scr in System.Windows.Forms.Screen.AllScreens) { var b = scr.Bounds; Native.Place(windows[i], b.X, b.Y, b.Width, b.Height, true, true); i++; }
                foreach (var w in windows) w.FadeTo(1, 450);
                blocker.Start();
                primary.Activate(); Native.SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(primary).Handle);
            }
            else foreach (var w in windows) { /* a follow-up lock reuses the open windows */ }
            if (timer == null) { timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; timer.Tick += (a, b) => Tick(); }
            timer.Start(); Tick();
        }

        void Tick()
        {
            if (!IsShowing) { timer.Stop(); return; }
            foreach (var w in windows) w.Tick();
            if ((DateTime.UtcNow - shownAt).TotalMinutes > MaxMinutes) { Finish(LockEnd.TimeUp); return; }
            // stay in front (some apps grab topmost); only steal focus if we lost it
            foreach (var w in windows) { var h = new System.Windows.Interop.WindowInteropHelper(w).Handle; Native.SetWindowPos(h, Native.HWND_TOPMOST, 0, 0, 0, 0, 0x1 | 0x2 | Native.SWP_NOACTIVATE); }
            if (primary != null && !primary.IsActive) { try { primary.Activate(); } catch { } }
        }

        public void OpenProofDirect() { if (primary != null) primary.OpenProof(); }

        public void Finish(LockEnd reason)
        {
            if (!IsShowing) return;
            if (!Model.IsTest)
            {
                if (reason == LockEnd.Prayed) PrayerLog.Mark(Model.Prayer, Model.AdhanTime, Model.TimeZone, false);
                else if (reason == LockEnd.Emergency) PrayerLog.Mark(Model.Prayer, Model.AdhanTime, Model.TimeZone, true);
            }
            if (timer != null) timer.Stop();
            blocker.Stop();
            var closing = windows.ToList(); windows.Clear(); primary = null;
            foreach (var w in closing) { var ww = w; ww.FadeTo(0, 380, () => { try { ww.ForceClose(); } catch { } }); }
            var e = Ended; if (e != null) e(reason);
        }
    }
}
