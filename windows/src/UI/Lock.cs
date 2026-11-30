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
            Width = prominent ? 340 : 230; Height = prominent ? 54 : 38; CornerRadius = new CornerRadius(prominent ? 27 : 19); Cursor = Cursors.Hand; ClipToBounds = true; FlowDirection = FlowDirection.LeftToRight;
            Background = prominent ? AZ.B(0xFFFFFF, 0.10) : UI.Tint(this.tint, 0.10); BorderBrush = prominent ? UI.Tint(AZ.Lime, 0.5) : UI.Tint(this.tint, 0.4); BorderThickness = new Thickness(0.9);
            fill.Background = prominent ? (Brush)AZ.AccentGradient : UI.Tint(this.tint, 0.35);
            label = new TextBlock { Text = title, FontSize = prominent ? 16 : 12.5, FontWeight = prominent ? FontWeights.Bold : FontWeights.Medium, Foreground = prominent ? Brushes.White : this.tint,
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
        public Ring() { Width = 118; Height = 118; FlowDirection = FlowDirection.LeftToRight; }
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
            var ft = new FormattedText(Center, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(AZ.Ui, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 22, Brushes.White, 1.0);
            dc.DrawText(ft, new Point(c.X - ft.Width / 2, c.Y - ft.Height / 2));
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

    /// <summary>One full-screen prayer window (the primary one is interactive; others mirror the message).</summary>
    public sealed class LockWindow : Window
    {
        readonly LockModel model; readonly bool primary; readonly double sc; readonly Action<LockEnd> end; readonly Func<bool> adhanPlaying;
        readonly Grid layers = new Grid(); Grid mainPanel, snoozePanel, proofPanel;
        TextBlock ringNote; Ring ring; PillButton doneBtn, snoozeGo; TextBlock snoozeLink;
        StackPanel buddyHolder;
        public LockWindow(LockModel m, bool primary, double scale, Action<LockEnd> end, Func<bool> adhanPlaying)
        {
            model = m; this.primary = primary; sc = scale; this.end = end; this.adhanPlaying = adhanPlaying;
            WindowStyle = WindowStyle.None; AllowsTransparency = false; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = primary;
            WindowStartupLocation = WindowStartupLocation.Manual; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Title = "AZ Itqan";
            Background = BackgroundBrush(); UseLayoutRounding = true; Cursor = Cursors.Arrow;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            var root = new Grid { Opacity = 0 }; root.Children.Add(Decor()); root.Children.Add(layers); Content = root;
            Closing += (s, e) => { if (!allowClose) e.Cancel = true; };   // Alt+F4 can't close it
            Build();
        }
        bool allowClose;
        public void FadeTo(double to, int ms, Action done = null) { UI.Fade((UIElement)Content, to, ms, done); }
        public void ForceClose() { allowClose = true; Close(); }

        Brush BackgroundBrush()
        {
            if (model.Prayer == Prayer.Fajr) return AZ.Vertical(0x02040E, 0x060C26, 0x101A4A);
            return AZ.Vertical(AZ.NightHex, AZ.NavyHex, 0x1B2570);
        }

        UIElement Decor()
        {
            var g = new Grid { IsHitTestVisible = false };
            bool fajr = model.Prayer == Prayer.Fajr;
            // glow
            var glow = new System.Windows.Shapes.Ellipse { Width = 1300, Height = 700, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, -420) };
            uint gc = fajr ? 0xFF9A5Cu : 0x2F5CFFu;
            glow.Fill = new RadialGradientBrush(new GradientStopCollection { new GradientStop(AZ.C(gc, fajr ? 0.40 : 0.32), 0), new GradientStop(AZ.C(gc, 0), 1) });
            g.Children.Add(glow);
            // mihrab arch fading at the bottom
            double aw = 420, ah = 360;
            var arch = new StreamGeometry();
            using (var c = arch.Open())
            {
                c.BeginFigure(new Point(0, ah), false, false); c.LineTo(new Point(0, aw / 2), true, false);
                c.ArcTo(new Point(aw, aw / 2), new Size(aw / 2, aw / 2), 0, false, SweepDirection.Clockwise, true, false); c.LineTo(new Point(aw, ah), true, false);
            }
            arch.Freeze();
            var stroke = new LinearGradientBrush(new GradientStopCollection { new GradientStop(AZ.C(AZ.GoldHex, 0.55), 0), new GradientStop(AZ.C(AZ.GoldHex, 0), 1) }, 90);
            var archPath = new System.Windows.Shapes.Path { Data = arch, Stroke = stroke, StrokeThickness = 2.5, Width = aw, Height = ah, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Stretch = Stretch.None, Margin = new Thickness(0, 0, 0, 0) };
            var inner = new System.Windows.Shapes.Path { Data = arch, Stroke = new LinearGradientBrush(new GradientStopCollection { new GradientStop(AZ.C(AZ.GoldHex, 0.25), 0), new GradientStop(AZ.C(AZ.GoldHex, 0), 0.9) }, 90), StrokeThickness = 1.2,
                Width = aw, Height = ah, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Stretch = Stretch.None, RenderTransformOrigin = new Point(0.5, 1), RenderTransform = new ScaleTransform(0.86, 0.9) };
            g.Children.Add(archPath); g.Children.Add(inner);
            if (fajr) g.Children.Add(FajrSteps());
            return g;
        }

        /// <summary>Fajr: horizontal glowing steps leading to the mihrab.</summary>
        UIElement FajrSteps()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 34), FlowDirection = FlowDirection.LeftToRight };
            for (int i = 0; i < 7; i++)
            {
                var step = new Border { Width = 46 - i * 2, Height = 7, CornerRadius = new CornerRadius(4), Margin = new Thickness(7, 0, 7, 0), Opacity = 0.15,
                    Background = AZ.B(0xFFC78A), Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = AZ.C(0xFF9A5C), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 } };
                var a = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(4.2), BeginTime = TimeSpan.FromSeconds(i * 0.45) };
                a.KeyFrames.Add(new LinearDoubleKeyFrame(0.15, KeyTime.FromPercent(0))); a.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, KeyTime.FromPercent(0.18)));
                a.KeyFrames.Add(new LinearDoubleKeyFrame(0.15, KeyTime.FromPercent(0.45))); a.KeyFrames.Add(new LinearDoubleKeyFrame(0.15, KeyTime.FromPercent(1)));
                step.Loaded += (s, e) => step.BeginAnimation(OpacityProperty, a);
                row.Children.Add(step);
            }
            return row;
        }

        // ---------------------------------------------------------------- building
        void Build()
        {
            layers.Children.Clear();
            var host = new Grid { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, LayoutTransform = new ScaleTransform(sc, sc) };
            mainPanel = new Grid(); snoozePanel = new Grid { Visibility = Visibility.Collapsed }; proofPanel = new Grid { Visibility = Visibility.Collapsed };
            host.Children.Add(mainPanel); host.Children.Add(snoozePanel); host.Children.Add(proofPanel);
            layers.Children.Add(host);
            mainPanel.Children.Add(BuildMain());
            if (primary) { snoozePanel.Children.Add(BuildSnooze()); }
        }

        TextBlock Center(string s, double size, Brush fg, bool bold = false, double top = 0, FontFamily f = null)
        {
            var t = UI.Text(s, size, fg, bold, TextWrapping.Wrap, f); t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, top, 0, 0); return t;
        }

        UIElement BuildMain()
        {
            var col = new StackPanel { Width = 760, HorizontalAlignment = HorizontalAlignment.Center };
            if (model.IsTest) { var tp = new Border { Background = UI.Tint(AZ.Gold, 0.15), BorderBrush = AZ.Gold, BorderThickness = new Thickness(0.8), CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 3, 12, 3), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10), Child = UI.Text(L.tr("تجربة · مش هتتسجل"), 11, AZ.Gold, true) }; col.Children.Add(tp); }
            if (primary && adhanPlaying != null)
            {
                var mute = new PillButton("🔇 " + L.tr("اسكت الأذان"), false, AZ.Muted); mute.HorizontalAlignment = HorizontalAlignment.Center; mute.Margin = new Thickness(0, 0, 0, 8);
                mute.Click += () => { AdhanPlayer.Stop(); mute.Visibility = Visibility.Collapsed; };
                if (adhanPlaying()) col.Children.Add(mute);
            }
            col.Children.Add(Center(model.Note ?? L.tr("حان الآن موعد صلاة"), 18, AZ.Muted, false, 0));
            col.Children.Add(Center(model.Prayer.Arabic(model.Friday), 92, AZ.Gold, true, -4, AZ.Quran));
            col.Children.Add(Center(model.Headline, 24, Brushes.White, true, 0));
            var msg = UI.VStack(Center(model.Message.Text, 26, Brushes.White, false, 0, AZ.Quran));
            if (model.Message.Source != null) msg.Children.Add(Center(model.Message.Source, 12.5, AZ.Muted, false, 6));
            msg.Margin = new Thickness(40, 12, 40, 0); col.Children.Add(msg);
            if (!primary) return col;

            // ring + tip
            var mid = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0), FlowDirection = Lang.Dir };
            ring = new Ring { Margin = new Thickness(0, 0, 26, 0), VerticalAlignment = VerticalAlignment.Center };
            ringNote = UI.Text("", 10.5, AZ.Muted); ringNote.TextAlignment = TextAlignment.Center;
            var ringBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; ringBox.Children.Add(ring); ringBox.Children.Add(ringNote); ringNote.HorizontalAlignment = HorizontalAlignment.Center; ringNote.Margin = new Thickness(0, 6, 0, 0);
            mid.Children.Add(ringBox);
            var tips = AZItqan.Content.GuideTips; var tip = tips[model.TipIndex % tips.Count];
            var fig = new PrayerFigure(PrayerFigure.Motions[model.TipIndex % PrayerFigure.Motions.Length]) { Width = 150, Height = 142 };
            var tipText = UI.VStack(UI.Text(tip.Title, 14, AZ.Lime, true), Wrap(tip.Tip, 14, Brushes.White, 6), Wrap(tip.Source, 11, AZ.Muted, 6));
            tipText.Width = 320; tipText.VerticalAlignment = VerticalAlignment.Center;
            var tipRow = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = Lang.Dir };
            fig.Margin = new Thickness(0, 0, 14, 0); tipRow.Children.Add(fig); tipRow.Children.Add(tipText);
            var tipCard = UI.Card(tipRow, 18, new Thickness(14, 10, 18, 10)); mid.Children.Add(tipCard);
            col.Children.Add(mid);

            // palestine
            var pal = Center("🕊  " + L.tr("لا تنسَ فلسطين في سجودك") + " — " + model.Palestine.Text, 12, AZ.Muted, false, 16); col.Children.Add(pal);

            // buttons
            doneBtn = new PillButton("", true, null, 16); doneBtn.Padding = new Thickness(40, 14, 40, 14); doneBtn.CornerRadius = new CornerRadius(30); doneBtn.HorizontalAlignment = HorizontalAlignment.Center; doneBtn.Margin = new Thickness(0, 18, 0, 0);
            doneBtn.Click += () => { if ((DateTime.UtcNow - model.ShownAt).TotalSeconds >= model.DoneAfter) OpenProof(); };
            col.Children.Add(doneBtn);
            col.Children.Add(Center(L.tr("قوم اتوضّى") + " · " + L.tr("صلّيت؟ أكّد فوق"), 10.5, AZ.Muted, false, 6));
            snoozeLink = UI.Text("", 12, AZ.Muted); snoozeLink.TextDecorations = TextDecorations.Underline; snoozeLink.Cursor = Cursors.Hand; snoozeLink.HorizontalAlignment = HorizontalAlignment.Center; snoozeLink.Margin = new Thickness(0, 12, 0, 0);
            snoozeLink.MouseLeftButtonUp += (s, e) => { if (model.CanSnooze(DateTime.UtcNow)) OpenSnooze(); };
            col.Children.Add(snoozeLink);
            var emer = new HoldButton(model.EmergencyHold > 2 ? L.trf("طوارئ حقيقية (اضغط %@ ثواني)", AR.Num((int)model.EmergencyHold)) : L.tr("طوارئ حقيقية (اضغط مطوّل)"), L.tr("استمر…"), model.EmergencyHold, false, AZ.B(0xFFB4A6), () => end(LockEnd.Emergency));
            emer.HorizontalAlignment = HorizontalAlignment.Center; emer.Margin = new Thickness(0, 12, 0, 0); col.Children.Add(emer);
            if (Buddy.Enabled)
            {
                var link = UI.Text("👥 " + (Buddy.Name.Length == 0 ? L.tr("صلّي مع صاحبك") : L.trf("صلّي مع %@", Buddy.Name)), 12, AZ.Lime, true); link.Cursor = Cursors.Hand; link.HorizontalAlignment = HorizontalAlignment.Center; link.Margin = new Thickness(0, 14, 0, 0); link.FontFamily = AZ.Emoji;
                buddyHolder = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                link.MouseLeftButtonUp += (s, e) => ToggleBuddy();
                col.Children.Add(link); col.Children.Add(buddyHolder);
            }
            return col;
        }
        static TextBlock Wrap(string s, double size, Brush fg, double top) { var t = UI.Text(s, size, fg); t.Margin = new Thickness(0, top, 0, 0); return t; }

        void ToggleBuddy()
        {
            if (buddyHolder.Children.Count > 0) { buddyHolder.Children.Clear(); return; }
            var text = Buddy.Message(model.Prayer, model.Friday);
            var qr = new QrView(Buddy.WebUrl(text), 150) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 6) };
            buddyHolder.Children.Add(qr);
            buddyHolder.Children.Add(Center(Buddy.Phone.Length == 0 ? L.tr("امسح الكود بموبايلك واختار صاحبك") : L.tr("امسح الكود بموبايلك لتبعت الدعوة"), 11, AZ.Muted));
        }

        // ----- snooze -----
        UIElement BuildSnooze()
        {
            var col = new StackPanel { Width = 640, HorizontalAlignment = HorizontalAlignment.Center };
            col.Children.Add(Center(L.tr("مفيش حاجة أهم من الصلاة دلوقتي"), 26, Brushes.White, true));
            var l = Center(model.SnoozeLine.Text, 17, AZ.Muted, false, 16); col.Children.Add(l);
            if (model.SnoozeLine.Source != null) col.Children.Add(Center(model.SnoozeLine.Source, 12, AZ.Muted, false, 4));
            col.Children.Add(Center(model.SnoozeHadith.Text, 24, AZ.Gold, false, 22, AZ.Quran));
            if (model.SnoozeHadith.Source != null) col.Children.Add(Center(model.SnoozeHadith.Source, 12, AZ.Muted, false, 4));
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 30, 0, 0) };
            var go = new PillButton("🧎 " + L.tr("هقوم أصلّي"), true, null, 15); go.Padding = new Thickness(26, 11, 26, 11); go.Click += () => Back(); row.Children.Add(go);
            snoozeGo = new PillButton("", false, AZ.Muted, 13); snoozeGo.Padding = new Thickness(22, 11, 22, 11); snoozeGo.Click += () => { if (DateTime.UtcNow >= model.SnoozeUnlockAt) end(LockEnd.Snoozed); }; row.Children.Add(snoozeGo);
            col.Children.Add(row);
            col.Children.Add(Center(model.SnoozesLeft <= 1 ? L.tr("ده التأجيل الوحيد في الصلاة دي") : L.trf("باقي %@ تأجيل في الصلاة دي", AR.Num(model.SnoozesLeft)), 11, AZ.Muted, false, 12));
            return col;
        }

        void OpenSnooze()
        {
            model.SnoozeLine = SnoozeMotivation.Rot.Pick(SnoozeMotivation.Lines); model.SnoozeHadith = SnoozeMotivation.HadithRot.Pick(SnoozeMotivation.Hadith);
            model.SnoozeUnlockAt = DateTime.UtcNow.AddSeconds(8);
            snoozePanel.Children.Clear(); snoozePanel.Children.Add(BuildSnooze());
            model.Stage = LockStage.Snooze; Switch(snoozePanel);
        }
        public void Back() { model.Stage = LockStage.Main; Switch(mainPanel); }

        void Switch(Grid to)
        {
            foreach (var p in new[] { mainPanel, snoozePanel, proofPanel }) if (p != to && p.Visibility == Visibility.Visible) { var pp = p; UI.Fade(pp, 0, 140, () => pp.Visibility = Visibility.Collapsed); }
            to.Visibility = Visibility.Visible; to.Opacity = 0; UI.Fade(to, 1, 260);
        }

        // ----- proof ("الحمد لله… صلّيت") -----
        public void OpenProof()
        {
            int n = Kv.Open("state").Int("reflect.next"); Kv.Open("state").Set("reflect.next", n + 1);
            model.Reflect = (Reflect)(n % 3); model.ReflectSurahs = new List<string>(); model.ReflectText = "";
            proofPanel.Children.Clear(); proofPanel.Children.Add(BuildProof());
            model.Stage = LockStage.Proof; Switch(proofPanel);
        }

        UIElement BuildProof()
        {
            var col = new StackPanel { Width = 720, HorizontalAlignment = HorizontalAlignment.Center };
            col.Children.Add(Center(L.trf("الحمد لله… صلّيت %@", model.Prayer.Arabic(model.Friday)), 40, AZ.Gold, true, 0, AZ.Quran));
            col.Children.Add(Center(model.ProofDua.Text, 17, Brushes.White, false, 8));
            if (model.ProofDua.Source != null) col.Children.Add(Center(model.ProofDua.Source, 11.5, AZ.Muted, false, 2));
            var hold = new HoldButton(L.trf("اضغط ٣ ثواني: «%@»", model.Pledge), L.tr("تقبّل الله…"), 3, true, AZ.Lime, Finish); hold.Width = 420; hold.HorizontalAlignment = HorizontalAlignment.Center; hold.Margin = new Thickness(0, 22, 0, 0);
            col.Children.Add(hold);
            col.Children.Add(Center(model.PledgeNote.Text + (model.PledgeNote.Source != null ? " — " + model.PledgeNote.Source : ""), 11.5, AZ.Muted, false, 8));

            // today's dots + streak
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };
            foreach (var p in Prayers.Fard)
            {
                bool done = model.TodayDone.Contains(p) || p == model.Prayer && false;
                var d = new StackPanel { Margin = new Thickness(7, 0, 7, 0) };
                d.Children.Add(new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = done ? AZ.Lime : AZ.B(0xFFFFFF, 0.18), HorizontalAlignment = HorizontalAlignment.Center });
                d.Children.Add(Center(p.Arabic(), 9.5, AZ.Muted, false, 3)); dots.Children.Add(d);
            }
            col.Children.Add(dots);
            col.Children.Add(Center(model.Streak > 0 ? L.trf("%@ أيام متتالية ما فاتتكش صلاة — الحمد لله", AR.Num(model.Streak)) : L.tr("ابدأ سلسلتك النهارده… خمس صلوات في وقتها"), 12.5, AZ.Lime, true, 8));

            // reflection
            string q = model.Reflect == Reflect.Read ? L.tr("قريت بإيه في الصلاة دي؟") : model.Reflect == Reflect.Ayah ? L.tr("في آية لمستك في الصلاة دي؟") : L.tr("دعيت بإيه في الصلاة دي؟");
            var rbox = new StackPanel();
            rbox.Children.Add(UI.Text(q, 14, Brushes.White, true)); rbox.Children.Add(UI.Text(L.tr("اختياري · بيتحفظ في يومياتك"), 10.5, AZ.Muted));
            if (model.Reflect == Reflect.Read)
            {
                var chips = new WrapPanel { Margin = new Thickness(0, 8, 0, 6) };
                foreach (var s in AZItqan.Content.SurahChips)
                {
                    string name = s; var chip = new PillButton(AZItqan.Content.SurahDisplay(name), false, AZ.Gold, 11.5);
                    chip.Click += () => { if (!model.ReflectSurahs.Remove(name)) model.ReflectSurahs.Add(name); Restyle(chip, model.ReflectSurahs.Contains(name)); };
                    chips.Children.Add(chip);
                }
                rbox.Children.Add(chips);
            }
            TextBox tb; var field = UI.Field(out tb, "", null, double.NaN); field.Margin = new Thickness(0, 8, 0, 0);
            tb.TextChanged += (s, e) => model.ReflectText = tb.Text; tb.Tag = "hint";
            rbox.Children.Add(field);
            rbox.Children.Add(UI.Text(model.Reflect == Reflect.Read ? L.tr("أو اكتب سورة / آيات تانية…") : model.Reflect == Reflect.Ayah ? L.tr("اكتب الآية أو معناها…") : L.tr("اكتب دعوتك…"), 10.5, AZ.Muted));
            var rc = UI.Card(rbox, 16, new Thickness(16, 12, 16, 12)); rc.Margin = new Thickness(0, 16, 0, 0); col.Children.Add(rc);

            var back = UI.Text(L.tr("لسه هصلّي"), 12, AZ.Muted); back.TextDecorations = TextDecorations.Underline; back.Cursor = Cursors.Hand; back.HorizontalAlignment = HorizontalAlignment.Center; back.Margin = new Thickness(0, 12, 0, 0);
            back.MouseLeftButtonUp += (s, e) => Back(); col.Children.Add(back);
            col.Children.Add(Center(L.tr("السجل ده على جهازك بس، ومحدش بيشوفه غيرك"), 10.5, AZ.B(0xA9B5D6, 0.7), false, 8));
            return col;
        }
        static void Restyle(PillButton b, bool on) { b.Opacity = 1; b.Background = on ? AZ.B(AZ.GoldHex, 0.45) : UI.Tint(AZ.Gold, 0.12); }

        void Finish() { model.SaveReflection(); end(LockEnd.Prayed); }

        // ----- per-second refresh -----
        public void Tick()
        {
            if (!primary || ring == null) return;
            var now = DateTime.UtcNow; double wait = model.ShownAt.AddSeconds(model.DoneAfter).Subtract(now).TotalSeconds;
            double total = Math.Max(1, model.DoneAfter);
            ring.Progress = wait > 0 ? 1 - wait / total : 1; ring.Center = wait > 0 ? AR.Clock(wait) : "✓";
            ringNote.Text = wait > 0 ? L.tr("قوم اتوضّى") : L.tr("صلّيت؟ أكّد تحت");
            doneBtn.Label = wait > 0 ? L.trf("صلّيت (متاح بعد %@)", AR.Clock(wait)) : L.tr("صلّيت، الحمد لله"); doneBtn.Enabled = wait <= 0;
            if (model.CanSnooze(now)) { snoozeLink.Text = L.tr("محتاج تأجّل؟"); snoozeLink.Visibility = Visibility.Visible; }
            else { snoozeLink.Text = model.SnoozesLeft <= 0 ? L.tr("مفيش تأجيل… قوم صلّي دلوقتي") : ""; snoozeLink.TextDecorations = null; snoozeLink.Cursor = Cursors.Arrow; snoozeLink.Foreground = AZ.B(0xA9B5D6, 0.6); }
            if (snoozeGo != null && model.Stage == LockStage.Snooze)
            {
                double w = model.SnoozeUnlockAt.Subtract(now).TotalSeconds;
                snoozeGo.Label = w > 0 ? L.trf("أأجّل %@ دقايق (استنى %@)", AR.Num(model.SnoozeMinutes), AR.Num((int)Math.Ceiling(w))) : L.trf("أأجّل %@ دقايق", AR.Num(model.SnoozeMinutes)); snoozeGo.Enabled = w <= 0;
            }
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

        public void Show(Prayer p, DateTime adhanUtc, AppSettings s, int snoozesLeft, bool friday, string note, bool test, TimeZoneInfo tz, double? doneAfterSeconds = null)
        {
            string head; Msg msg; MessagePicker.AdhanMessage(p, friday, out head, out msg);
            var m = Model; m.Prayer = p; m.Friday = friday; m.AdhanTime = adhanUtc; m.ShownAt = DateTime.UtcNow; m.Headline = head; m.Message = msg;
            m.Palestine = MessagePicker.PalestineR.Pick(Content.PalestineItems); m.SnoozesLeft = snoozesLeft; m.DoneAfter = doneAfterSeconds ?? s.DoneAfterMinutes * 60; m.EmergencyHold = s.EmergencyHoldSeconds;
            var st = Kv.Open("state"); int n = st.Int("guide.next"); st.Set("guide.next", n + 1); m.TipIndex = n % PrayerFigure.Motions.Length;
            m.SnoozeMinutes = s.SnoozeMinutes; m.SnoozeWindowEnd = adhanUtc.AddMinutes(s.SnoozeWindowMinutes); m.TimeZone = tz;
            m.Stage = LockStage.Main; m.IsTest = test; m.ShowBuddy = false; m.ProofDua = LockModel.ProofRot.Pick(LockModel.ProofDuas);
            m.Pledge = LockModel.PledgeRot.Pick(LockModel.Pledges).Text; m.PledgeNote = LockModel.PledgeNoteRot.Pick(LockModel.PledgeNotes); m.Note = note;
            m.Streak = PrayerLog.Streak(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz)); m.TodayDone = PrayerLog.Prayed(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz));

            if (windows.Count == 0)
            {
                shownAt = DateTime.UtcNow;
                foreach (var scr in System.Windows.Forms.Screen.AllScreens)
                {
                    var b = scr.Bounds; double scale = Native.ScaleFor(b);
                    double sc = Math.Min(1, Math.Max(0.6, (b.Height / scale - 230) / 700));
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
