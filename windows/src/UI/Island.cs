using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AZItqan
{
    public class AlertAction { public string Label; public bool Primary, Subtle; public Action Do; public bool KeepOpen; }

    public class Alert
    {
        public string Kind = "info", Icon = "✦", Title = "", Text = "", Source;
        public Func<string> TitleFn, TextFn;
        public Brush Tint = AZ.Lime;
        public double Seconds = 10;
        public bool Peek, Sticky;
        public List<AlertAction> Actions = new List<AlertAction>();
        public Action Closed;
        public Alert Add(string label, Action a, bool primary = false, bool subtle = false, bool keepOpen = false)
        { Actions.Add(new AlertAction { Label = label, Do = a, Primary = primary, Subtle = subtle, KeepOpen = keepOpen }); return this; }
    }

    /// <summary>Callbacks the island uses to open app windows (wired by AppController).</summary>
    public class IslandActions
    {
        public Action OpenSettings, OpenJournal, OpenGuide, OpenRamadan, TestLock, OpenUpdates;
        public Action<StoryItem> OpenStory;   // null = a card picked for the moment
        public Action<MorningEvening.Kind> OpenAdhkar;
        public Action<Alert> Show;
        public Action ConfirmOwed;
    }

    /// <summary>The notch island: a black shape with concave "shoulders" hanging from the top edge of the primary screen.
    /// Idle pill → hover widens (spring) then drops down → pages. Alerts reuse the same body.</summary>
    public sealed partial class IslandWindow : Window
    {
        // Sizes of the Mac island on a screen without a camera notch (Notch.swift: NotchModel).
        const double MaxS = 18;              // widest concave shoulder (open)
        const double IdleH = 26, OpenW = 520, OpenH = IdleH + 740, AlertW = 460, PeekW = 360;
        enum Mode { Idle, Open, Alert }
        // the open panel shrinks on short or zoomed screens, and is only as tall as the current page
        double openK = 1, openBaseH = OpenH, bannerH;
        bool hadithOpen;
        Grid openGrid;
        /// <summary>The tallest the open island may be on this screen, in its own (unscaled) units.</summary>
        double ScreenCap() { var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds; return (b.Height / Native.ScaleFor(b) - 70) / Math.Max(0.5, openK); }
        static double OpenScale()
        {
            var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            double sc = Native.ScaleFor(b), h = b.Height / sc, w = b.Width / sc;
            // never taller or wider than the screen itself, however small it is
            double fits = Math.Min((h - 60) / 430, (w - 2 * MaxS - 20) / OpenW);
            return Math.Min(fits, Math.Max(0.75, Math.Min(1, h / 1050.0)));
        }
        /// <summary>Follow the real height of the page once it has been laid out.</summary>
        void FitOpen(FrameworkElement page)
        {
            page.VerticalAlignment = VerticalAlignment.Top;
            page.SizeChanged += (s, e) =>
            {
                if (e.NewSize.Height < 20) return;
                // header 30 + tabs 40 + page margins 22
                double h = Math.Max(200, Math.Min(Math.Min(OpenH, ScreenCap()), Math.Ceiling(92 + bannerH + e.NewSize.Height)));
                if (Math.Abs(h - openBaseH) < 1) return;
                openBaseH = h; openGrid.Height = h; openLayer.Height = h * openK;
                Dispatcher.BeginInvoke(new Action(ResizeOpen), DispatcherPriority.Background);
            };
        }
        void ResizeOpen()
        {
            if (mode != Mode.Open) return;
            double th = openBaseH * openK;
            if (th > winH) ResizeWindow(winW, th); else shrinkPending = th < winH;
            sh.Tune(0.38, 0.86);
            if (pendingH.HasValue) pendingH = th; else sh.Target = th;
            Hook();
        }
        // shoulder and bottom radius per state: open 18/26, alert 12/20, idle 8/11
        readonly Spring flare = new Spring(8), radius = new Spring(11);
        readonly LinearGradientBrush body = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1),
            GradientStops = { new GradientStop(Colors.Black, 0), new GradientStop(Colors.Black, 0.5), new GradientStop(Colors.Black, 1) }
        };

        readonly PrayerEngine engine; readonly IslandActions actions;
        readonly Canvas root = new Canvas { Background = Brushes.Transparent };
        readonly System.Windows.Shapes.Path shape = new System.Windows.Shapes.Path();
        readonly Canvas host = new Canvas { ClipToBounds = true };
        readonly Canvas idleLayer = new Canvas(), openLayer = new Canvas(), alertLayer = new Canvas();
        readonly Spring sw = new Spring(196), sh = new Spring(IdleH);
        Mode mode = Mode.Idle;
        double winW, winH, idleW = 196, alertW = AlertW, alertH = 100, layerWopen = OpenW, layerWalert = AlertW, layerWidle = 196;
        bool hooked, shrinkPending; DateTime last, hDelayAt, wDelayAt; double? pendingH, pendingW; Mode fadeInTarget = Mode.Idle; bool fadeInPending;
        DispatcherTimer hoverTimer, leaveTimer, alertTimer;
        Alert current; readonly Queue<Alert> queue = new Queue<Alert>();
        readonly List<Action> tickers = new List<Action>();
        int tab = 0, section = 0;
        Border tabPill; Grid tabStrip; Canvas tabHolder; List<Border> tabCells = new List<Border>(); Grid pageArea;
        TextBlock idleName, idleTime; Grid idleGrid; System.Windows.Shapes.Path idleSwoosh, idleArc;
        public string OwedText;
        bool suppressed;

        public IslandWindow(PrayerEngine e, IslandActions a)
        {
            engine = e; actions = a;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true;
            ResizeMode = ResizeMode.NoResize; ShowActivated = false; Focusable = false; FlowDirection = FlowDirection.LeftToRight; FontFamily = AZ.Ui;
            UseLayoutRounding = true; SnapsToDevicePixels = true; Title = "AZ Itqan Island";
            Content = root;
            shape.Fill = body;
            root.Children.Add(shape); root.Children.Add(host);
            host.Children.Add(idleLayer); host.Children.Add(openLayer); host.Children.Add(alertLayer);
            openLayer.Visibility = Visibility.Collapsed; alertLayer.Visibility = Visibility.Collapsed;
            idleLayer.FlowDirection = openLayer.FlowDirection = alertLayer.FlowDirection = Lang.Dir;   // the shell is LTR, the content follows the language
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);   // stays crisp when scaled
            BuildIdle();
            MouseEnter += (s, ev) => OnEnter(); MouseLeave += (s, ev) => OnLeave();
            MouseLeftButtonUp += (s, ev) => { if (mode == Mode.Idle && !suppressed) GoOpen(); };   // a click opens at once
            SourceInitialized += (s, ev) => { Native.MakeToolWindow(this, false); };   // no WS_EX_NOACTIVATE: the text fields inside need keyboard focus
            Deactivated += (s, ev) => { if (mode == Mode.Open && !IsMouseOver && Dropdown.OpenCount == 0) GoIdle(); };
            Dropdown.AnyClosed += () => { if (mode == Mode.Open && !IsMouseOver) OnLeave(); };
            Loaded += (s, ev) => { Reposition(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, ev) => Dispatcher.BeginInvoke(new Action(Reposition));
            RefreshIdle();
            sw.Value = sw.Target = idleW; sh.Value = sh.Target = IdleH;
            winW = idleW + 2 * MaxS; winH = IdleH;
            var b0 = ScreenBounds; double sc0 = Native.ScaleFor(b0);
            root.Width = Width = winW; root.Height = Height = winH; Left = b0.X / sc0 + (b0.Width / sc0 - winW) / 2; Top = b0.Y / sc0;
            ApplyGeometry();
        }

        // ---------- placement ----------
        System.Drawing.Rectangle ScreenBounds { get { return System.Windows.Forms.Screen.PrimaryScreen.Bounds; } }
        void Reposition()
        {
            var b = ScreenBounds; double scale = Native.ScaleFor(b);
            root.Width = winW; root.Height = winH; Width = winW; Height = winH;
            int pw = (int)Math.Ceiling(winW * scale), ph = (int)Math.Ceiling(winH * scale);
            Left = b.X / scale + (b.Width / scale - winW) / 2; Top = b.Y / scale;
            Native.Place(this, b.X + (b.Width - pw) / 2, b.Y, pw, ph, true, true);
        }
        void ResizeWindow(double w, double h)
        {
            winW = w; winH = h; Reposition(); ApplyGeometry();
        }

        public void SuppressForLock(bool on)
        {
            suppressed = on;
            if (on) { GoIdleNow(); Visibility = Visibility.Hidden; }
            else { Visibility = Visibility.Visible; Reposition(); RefreshIdle(); }
        }

        // ---------- geometry ----------
        void ApplyGeometry()
        {
            double W = Math.Max(1, sw.Value), H = Math.Max(1, sh.Value);
            double S = Math.Max(0, Math.Min(flare.Value, H / 2)), TW = W + 2 * S, x0 = (winW - TW) / 2;
            double r = Math.Max(0, Math.Min(radius.Value, Math.Min(H / 2, W / 2)));
            double L0 = x0 + S, R0 = x0 + S + W;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                // NotchShape (Theme.swift): quadratic curves, concave shoulders at the top
                c.BeginFigure(new Point(x0, 0), true, true);
                c.QuadraticBezierTo(new Point(L0, 0), new Point(L0, S), true, false);
                c.LineTo(new Point(L0, Math.Max(S, H - r)), true, false);
                c.QuadraticBezierTo(new Point(L0, H), new Point(L0 + r, H), true, false);
                c.LineTo(new Point(R0 - r, H), true, false);
                c.QuadraticBezierTo(new Point(R0, H), new Point(R0, Math.Max(S, H - r)), true, false);
                c.LineTo(new Point(R0, S), true, false);
                c.QuadraticBezierTo(new Point(R0, 0), new Point(x0 + TW, 0), true, false);
            }
            g.Freeze(); shape.Data = g;
            Canvas.SetLeft(host, L0); Canvas.SetTop(host, 0);
            host.Width = W; host.Height = H;
            var clip = new StreamGeometry();
            using (var c = clip.Open())
            {
                c.BeginFigure(new Point(0, 0), true, true); c.LineTo(new Point(W, 0), true, false);
                c.LineTo(new Point(W, Math.Max(0, H - r)), true, false);
                c.QuadraticBezierTo(new Point(W, H), new Point(W - r, H), true, false);
                c.LineTo(new Point(r, H), true, false);
                c.QuadraticBezierTo(new Point(0, H), new Point(0, Math.Max(0, H - r)), true, false);
            }
            clip.Freeze(); host.Clip = clip;
            Canvas.SetLeft(idleLayer, (W - layerWidle) / 2); Canvas.SetLeft(openLayer, (W - layerWopen) / 2); Canvas.SetLeft(alertLayer, (W - layerWalert) / 2);
        }

        // ---------- animation loop ----------
        void Hook() { if (hooked) return; hooked = true; last = DateTime.UtcNow; CompositionTarget.Rendering += Frame; }
        void Unhook() { if (!hooked) return; hooked = false; CompositionTarget.Rendering -= Frame; }

        void Frame(object s, EventArgs e)
        {
            var now = DateTime.UtcNow; double dt = (now - last).TotalSeconds; last = now;
            if (pendingH.HasValue && now >= hDelayAt) { sh.Target = pendingH.Value; pendingH = null; }
            if (pendingW.HasValue && now >= wDelayAt) { sw.Target = pendingW.Value; pendingW = null; }
            sw.Step(dt); sh.Step(dt); flare.Step(dt); radius.Step(dt);
            ApplyGeometry();
            if (fadeInPending)
            {
                double need = fadeInTarget == Mode.Open ? 0.55 : 0.5;
                double a = sh.Target - IdleH;
                bool ready = fadeInTarget == Mode.Idle || fadeInTarget == Mode.Alert ? true : (sh.Value - IdleH) >= need * (openBaseH * openK - IdleH);
                if (ready) { fadeInPending = false; FadeInLayer(fadeInTarget); }
            }
            if (sw.Settled && sh.Settled && flare.Settled && radius.Settled && !pendingH.HasValue && !pendingW.HasValue && !fadeInPending)
            {
                if (shrinkPending) { shrinkPending = false; ResizeWindow(TargetW() + 2 * MaxS, TargetH()); }
                Unhook();
            }
        }

        double TargetW() { return mode == Mode.Open ? OpenW * openK : mode == Mode.Alert ? alertW : idleW; }
        double TargetH() { return mode == Mode.Open ? openBaseH * openK : mode == Mode.Alert ? alertH : IdleH; }

        Canvas LayerFor(Mode m) { return m == Mode.Open ? openLayer : m == Mode.Alert ? alertLayer : idleLayer; }
        void FadeInLayer(Mode m)
        {
            // never leave another state's content on top of this one
            foreach (var other in new[] { idleLayer, openLayer, alertLayer })
                if (other != LayerFor(m)) { other.BeginAnimation(UIElement.OpacityProperty, null); other.Visibility = Visibility.Collapsed; }
            var l = LayerFor(m); l.Visibility = Visibility.Visible; l.Opacity = 0;
            UI.Fade(l, 1, m == Mode.Open ? 260 : 160);
            if (m == Mode.Open)
            {
                var tt = new TranslateTransform(); l.RenderTransform = tt;
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
        }
        /// <summary>Black when idle; black → navy → indigo when open or alerting.</summary>
        void StyleBody(Mode m)
        {
            bool rich = m != Mode.Idle;
            var to = Ink.IslandStops(rich);
            for (int i = 0; i < 3; i++)
                body.GradientStops[i].BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(to[i], TimeSpan.FromMilliseconds(220)));
            if (!rich) { shape.Stroke = null; return; }
            var glow = AZ.C(IslandTheme.Current.Glow, 0.8);
            var edge = new LinearGradientBrush { StartPoint = new Point(0.5, 0.5), EndPoint = new Point(0.5, 1) };
            edge.GradientStops.Add(new GradientStop(Color.FromArgb(0, glow.R, glow.G, glow.B), 0)); edge.GradientStops.Add(new GradientStop(glow, 1));
            shape.Stroke = edge; shape.StrokeThickness = 1;
        }
        void HideLayer(Canvas l)
        {
            if (l.Visibility != Visibility.Visible) return;
            UI.Fade(l, 0, 110, () => { if (LayerFor(mode) != l) l.Visibility = Visibility.Collapsed; });
        }
        /// <summary>Move to a mode. Growing: window first, then spring. Shrinking: spring first, then the window.</summary>
        void Transition(Mode m)
        {
            var prev = mode; mode = m;
            engine.LiveSeconds = m != Mode.Idle;
            foreach (var md in new[] { Mode.Idle, Mode.Open, Mode.Alert }) if (md != m) HideLayer(LayerFor(md));
            double tw = TargetW(), th = TargetH();
            // the window is grown to the larger of both states in each direction, then shrunk when the springs settle
            double needW = Math.Max(winW, tw + 2 * MaxS), needH = Math.Max(winH, th);
            if (needW > winW || needH > winH) ResizeWindow(needW, needH);
            shrinkPending = tw + 2 * MaxS < winW || th < winH;
            pendingH = pendingW = null;
            flare.Target = m == Mode.Open ? 18 : m == Mode.Alert ? 12 : 8;
            radius.Target = m == Mode.Open ? 26 : m == Mode.Alert ? 20 : 11;
            if (m == Mode.Open && prev == Mode.Idle)
            {
                sw.Tune(0.34, 0.8); flare.Tune(0.34, 0.8); radius.Tune(0.34, 0.8); sh.Tune(0.46, 0.76);
                sw.Target = tw; pendingH = th; hDelayAt = DateTime.UtcNow.AddMilliseconds(170);
            }
            else if (prev == Mode.Open && m == Mode.Idle)
            {
                sh.Tune(0.28, 0.9); sw.Tune(0.3, 0.92); flare.Tune(0.3, 0.92); radius.Tune(0.3, 0.92);
                sh.Target = th; pendingW = tw; wDelayAt = DateTime.UtcNow.AddMilliseconds(120);
            }
            else
            {
                double resp = m == Mode.Idle ? 0.28 : 0.38, damp = m == Mode.Idle ? 0.92 : 0.82;
                foreach (var sp in new[] { sw, sh, flare, radius }) sp.Tune(resp, damp);
                sw.Target = tw; sh.Target = th;
            }
            StyleBody(m);
            fadeInTarget = m; fadeInPending = true;
            Hook();
        }

        // ---------- hover ----------
        /// <summary>Set while rendering snapshots, so the real mouse doesn't change what is captured.</summary>
        public static bool IgnoreHover;
        void OnEnter()
        {
            if (IgnoreHover) return;
            if (leaveTimer != null) leaveTimer.Stop();
            if (AppSettings.I.NotchOpen == "click" && mode == Mode.Idle) return;   // only a click opens it
            if (mode == Mode.Alert) { if (alertTimer != null) alertTimer.Stop(); return; }
            if (mode != Mode.Idle || suppressed) return;
            if (hoverTimer == null) { hoverTimer = new DispatcherTimer(); hoverTimer.Tick += (s, e) => { hoverTimer.Stop(); if (IsMouseOver && mode == Mode.Idle) GoOpen(); }; }
            hoverTimer.Stop(); hoverTimer.Interval = TimeSpan.FromMilliseconds(AppSettings.I.NotchOpen == "slow" ? 1000 : 500); hoverTimer.Start();
        }
        void OnLeave()
        {
            if (IgnoreHover) return;
            if (hoverTimer != null) hoverTimer.Stop();
            if (mode == Mode.Alert) { if (current != null && !current.Sticky) RestartAlertTimer(4); return; }
            if (mode != Mode.Open) return;
            if (leaveTimer == null) { leaveTimer = new DispatcherTimer(); leaveTimer.Tick += (s, e) => { leaveTimer.Stop(); if (!IsMouseOver && !PopupOpen && Dropdown.OpenCount == 0 && !Pages.KeepIslandOpen && mode == Mode.Open) GoIdle(); }; }
            leaveTimer.Stop(); leaveTimer.Interval = TimeSpan.FromMilliseconds(120); leaveTimer.Start();
        }
        bool PopupOpen { get { return Keyboard.FocusedElement is TextBox; } }

        public void GoOpen()
        {
            if (suppressed || mode != Mode.Idle) return;
            BuildOpen();
            Transition(Mode.Open);
        }
        public void GoIdle()
        {
            tickers.Clear();
            if (mode == Mode.Idle) return;
            if (current != null && mode == Mode.Alert) { var c = current; current = null; var cl = c.Closed; if (cl != null) cl(); }
            if (alertTimer != null) alertTimer.Stop();
            Transition(Mode.Idle);
            RefreshIdle();
            Dispatcher.BeginInvoke(new Action(NextAlert), DispatcherPriority.Background);
        }
        void GoIdleNow()
        {
            if (alertTimer != null) alertTimer.Stop(); queue.Clear(); current = null; tickers.Clear();
            mode = Mode.Idle; engine.LiveSeconds = false;
            openLayer.Visibility = Visibility.Collapsed; alertLayer.Visibility = Visibility.Collapsed; idleLayer.Visibility = Visibility.Visible; idleLayer.Opacity = 1;
            sw.Value = sw.Target = idleW; sh.Value = sh.Target = IdleH; flare.Value = flare.Target = 8; radius.Value = radius.Target = 11;
            pendingH = pendingW = null; fadeInPending = false; Unhook(); StyleBody(Mode.Idle);
            ResizeWindow(idleW + 2 * MaxS, IdleH);
        }

        // ---------- idle pill ----------
        void BuildIdle()
        {
            // CompactNotch (Notch.swift): swoosh + name on one wing, progress ring + countdown on the other
            idleName = UI.Semi("", 11, Brushes.White); idleName.TextWrapping = TextWrapping.NoWrap;
            idleTime = UI.Text("", 11, AZ.MutedF, false, TextWrapping.NoWrap); idleTime.FontWeight = FontWeights.Medium;
            idleSwoosh = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,4.27 L12,0.4 L0,7.6 Z"), Width = 12, Height = 8, Fill = AZ.B(0x5968F3), Margin = new Thickness(0, 1, 4, 0), VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(idleSwoosh); right.Children.Add(idleName);
            var ring = new Grid { Width = 10, Height = 10, Margin = new Thickness(0, 1, 4, 0), VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            ring.Children.Add(new Ellipse { Stroke = AZ.B(0xFFFFFF, 0.15), StrokeThickness = 1.8 });
            idleArc = new System.Windows.Shapes.Path { Stroke = AZ.LimeF, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            ring.Children.Add(idleArc);
            var left = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(ring); left.Children.Add(idleTime);
            idleGrid = new Grid { Width = idleW, Height = IdleH };
            idleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            idleGrid.ColumnDefinitions.Add(new ColumnDefinition());
            idleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            Grid.SetColumn(left, 2); idleGrid.Children.Add(right); idleGrid.Children.Add(left);
            idleLayer.Children.Add(idleGrid);
        }

        /// <summary>The thin ring that fills from the last adhan to the next.</summary>
        static Geometry Arc(double progress, double size, double stroke)
        {
            double p = Math.Max(0.001, Math.Min(0.999, progress)), r = (size - stroke) / 2, c = size / 2, a = p * 2 * Math.PI;
            var g = new StreamGeometry();
            using (var x = g.Open())
            {
                x.BeginFigure(new Point(c, c - r), false, false);
                x.ArcTo(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), new Size(r, r), 0, p > 0.5, SweepDirection.Clockwise, true, false);
            }
            g.Freeze(); return g;
        }

        /// <summary>Called every minute (and on each tick while live).</summary>
        public void RefreshIdle()
        {
            var n = engine.Next; var p = n.Item1; double secs = (n.Item2 - engine.Now).TotalSeconds;
            bool soon = secs < Math.Max(1, AppSettings.I.PreAlertMinutes) * 60;
            bool owed = !string.IsNullOrEmpty(OwedText);
            idleName.Text = owed ? OwedText : p.Arabic(engine.IsFriday && p == Prayer.Dhuhr);
            idleName.Foreground = owed ? AZ.Coral : soon ? AZ.LimeF : Brushes.White;
            idleTime.Text = owed ? "" : AR.Countdown(secs); idleTime.Foreground = soon ? AZ.LimeF : AZ.MutedF;
            idleSwoosh.Fill = soon ? AZ.LimeF : AZ.B(0x5968F3);
            idleArc.Data = Arc(engine.Progress, 10, 1.8);
            ((FrameworkElement)idleArc.Parent).Visibility = owed ? Visibility.Collapsed : Visibility.Visible;
            idleName.Measure(new Size(400, 40));
            double nw = owed ? Math.Max(196, Math.Min(380, Math.Ceiling(idleName.DesiredSize.Width + 60))) : 196;
            idleGrid.ColumnDefinitions[0].Width = owed ? new GridLength(1, GridUnitType.Star) : new GridLength(66);
            idleGrid.ColumnDefinitions[1].Width = owed ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            idleGrid.ColumnDefinitions[2].Width = new GridLength(owed ? 0 : 66);
            layerWidle = nw; idleGrid.Width = nw; idleLayer.Width = nw; idleLayer.Height = IdleH;
            if (Math.Abs(nw - idleW) > 0.5)
            {
                idleW = nw;
                if (IsLoaded && mode == Mode.Idle && !suppressed) { sw.Value = sw.Target = idleW; ResizeWindow(idleW + 2 * MaxS, IdleH); }
            }
        }

        public void OnEngineTick()
        {
            if (suppressed) return;
            RefreshIdle();
            if (mode == Mode.Open || mode == Mode.Alert)
                foreach (var t in tickers.ToList()) try { t(); } catch { }
        }

        // ---------- alerts ----------
        /// <summary>Open the panel at a tab without hovering (e.g. from an alert button); closes by itself after a while.</summary>
        public void OpenAtTab(int t)
        {
            if (suppressed) return;
            tab = Math.Max(0, Math.Min(4, t)); section = 0; reader = null;
            if (mode == Mode.Alert) { DismissAlert(); }
            if (mode == Mode.Idle) GoOpen();
            else if (mode == Mode.Open) { GoIdleNow(); GoOpen(); }
            if (leaveTimer == null) { leaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) }; leaveTimer.Tick += (s, e) => { leaveTimer.Stop(); if (!IsMouseOver && !PopupOpen && Dropdown.OpenCount == 0 && !Pages.KeepIslandOpen && mode == Mode.Open) GoIdle(); }; }
            leaveTimer.Stop(); leaveTimer.Interval = TimeSpan.FromSeconds(25); leaveTimer.Start();
        }
        public void OpenHadith(bool open) { hadithOpen = open; OpenAtTab(0); }
        public bool AlertIsEmpty { get { return current == null && queue.Count == 0; } }
        public bool IsBusy { get { return mode != Mode.Idle; } }

        public void ShowAlert(Alert a)
        {
            if (suppressed) return;
            if (a.Peek && (mode != Mode.Idle || current != null || queue.Count > 0)) return;
            if (mode == Mode.Idle && current == null) { StartAlert(a); return; }
            if (current != null && current.Peek) { DismissAlert(); StartAlert(a); return; }
            queue.Enqueue(a);
            if (mode == Mode.Open && !IsMouseOver) GoIdle();
        }
        public void DismissAlert()
        {
            if (current == null) return;
            if (alertTimer != null) alertTimer.Stop();
            var c = current; current = null; var cl = c.Closed; if (cl != null) cl();
            if (mode == Mode.Alert) { tickers.Clear(); Transition(Mode.Idle); RefreshIdle(); Dispatcher.BeginInvoke(new Action(NextAlert), DispatcherPriority.Background); }
        }
        void NextAlert() { if (mode == Mode.Idle && current == null && queue.Count > 0 && !suppressed) StartAlert(queue.Dequeue()); }

        void StartAlert(Alert a)
        {
            if (mode == Mode.Open) { tickers.Clear(); }
            current = a;
            BuildAlert(a);
            Transition(Mode.Alert);
            if (!a.Sticky) RestartAlertTimer(a.Seconds);
        }
        void RestartAlertTimer(double seconds)
        {
            if (alertTimer == null) { alertTimer = new DispatcherTimer(); alertTimer.Tick += (s, e) => { alertTimer.Stop(); if (!IsMouseOver) DismissAlert(); else RestartAlertTimer(3); }; }
            alertTimer.Stop(); alertTimer.Interval = TimeSpan.FromSeconds(Math.Max(2, seconds)); alertTimer.Start();
        }

        void BuildAlert(Alert a)
        {
            alertLayer.Children.Clear(); tickers.Clear();
            alertW = a.Peek ? PeekW : AlertW;
            var grid = new Grid { Width = alertW - 36 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });   // buttons, beside the text
            if (!a.Peek)
            {
                var ic = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = UI.Tint(a.Tint, 0.16), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0),
                    Child = new TextBlock { Text = a.Icon, FontFamily = AZ.Emoji, FontSize = 17, Foreground = a.Tint, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                grid.Children.Add(ic);
            }
            var col = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(col, a.Peek ? 0 : 1); if (a.Peek) Grid.SetColumnSpan(col, 3);
            var title = UI.Text(a.TitleFn != null ? a.TitleFn() : a.Title, a.Peek ? 10.5 : 12.5, a.Tint, true);
            if (a.Title.Length > 0 || a.TitleFn != null) col.Children.Add(title);
            var text = UI.Text(a.TextFn != null ? a.TextFn() : a.Text, a.Peek ? 12.5 : 13.5, Ink.Text);
            text.FontWeight = a.Peek ? FontWeights.SemiBold : FontWeights.Normal; text.Margin = new Thickness(0, 2, 0, 0);
            if (a.Peek) text.TextAlignment = TextAlignment.Center;
            col.Children.Add(text);
            if (!string.IsNullOrEmpty(a.Source)) { var src = UI.Text(a.Source, 10.5, AZ.Muted); src.Margin = new Thickness(0, 3, 0, 0); if (a.Peek) src.TextAlignment = TextAlignment.Center; col.Children.Add(src); }
            if (a.Actions.Count > 0)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                foreach (var act in a.Actions)
                {
                    var ac = act;
                    if (ac.Subtle)
                    {
                        var t = UI.Text(ac.Label, 11, AZ.Muted); t.TextDecorations = TextDecorations.Underline; t.Cursor = Cursors.Hand; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(8, 0, 8, 0);
                        t.MouseLeftButtonUp += (s, e) => { if (ac.Do != null) ac.Do(); if (!ac.KeepOpen) DismissAlert(); };
                        row.Children.Add(t);
                    }
                    else
                    {
                        var b = new PillButton(ac.Label, ac.Primary);
                        b.Click += () => { if (ac.Do != null) ac.Do(); if (!ac.KeepOpen) DismissAlert(); };
                        row.Children.Add(b);
                    }
                }
                Grid.SetColumn(row, 2); grid.Children.Add(row);
            }
            grid.Children.Add(col);
            if (a.Peek)
            {
                var share = UI.Round(new Border { Padding = new Thickness(8, 4, 8, 5), Background = AZ.B(Ink.AccentHex, 0.14), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), ToolTip = L.tr("شارك ستوري") });
                var shareText = UI.Text("⇪", 11, Ink.Accent, true, TextWrapping.NoWrap, AZ.Emoji);
                share.Child = shareText;
                share.MouseEnter += (s, e) => { shareText.Text = "⇪ " + L.tr("شارك"); share.Background = Ink.AccentGradient; shareText.Foreground = Ink.OnAccent; };
                share.MouseLeave += (s, e) => { shareText.Text = "⇪"; share.Background = AZ.B(Ink.AccentHex, 0.14); shareText.Foreground = Ink.Accent; };
                share.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (actions.OpenStory != null) actions.OpenStory(StoryPool.FromNotch(a.Text, a.Source, a.Tint == AZ.Green)); DismissAlert(); };
                Grid.SetColumn(share, 2); grid.Children.Add(share);
            }
            if (a.TitleFn != null || a.TextFn != null)
                tickers.Add(() => { if (a.TitleFn != null) title.Text = a.TitleFn(); if (a.TextFn != null) text.Text = a.TextFn(); });
            // a passing dhikr is as wide as its words; a card with no buttons as wide as its text; one with buttons has a fixed width
            col.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double words = col.DesiredSize.Width; int nb = a.Actions.Count;
            if (a.Peek) alertW = Math.Min(Math.Max(64 + 110, words + 130), 440);
            else if (nb == 0) alertW = Math.Min(Math.Max(290, words + 48 + 36 + 14), 460);
            else alertW = nb >= 2 ? 450 : 390;
            grid.Width = alertW - 36;
            var pad = new Border { Child = grid, Padding = new Thickness(18, a.Peek ? 7 : 12, 18, a.Peek ? 8 : 14), Width = alertW };
            pad.Measure(new Size(alertW, 2000));
            alertH = Math.Max(a.Peek ? 42 : 66, Math.Ceiling(pad.DesiredSize.Height));
            alertLayer.Width = alertW; alertLayer.Height = alertH; layerWalert = alertW;
            alertLayer.Children.Add(pad);
            alertLayer.Visibility = Visibility.Collapsed;
        }

        // ---------- open panel ----------
        public static readonly string[] TabNames = new[] { "اليوم", "العطاء", "صلة الرحم", "همّتي", "التقرير" };

        void BuildOpen()
        {
            openLayer.Children.Clear(); tickers.Clear(); tabCells.Clear();
            if (reader.HasValue) { BuildReader(reader.Value); return; }
            openK = OpenScale();
            var rootGrid = new Grid { Width = OpenW, Height = openBaseH, LayoutTransform = new ScaleTransform(openK, openK) };
            openGrid = rootGrid;
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(IdleH + 4) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });
            rootGrid.RowDefinitions.Add(new RowDefinition());

            // header (ExpandedNotch): section switch on the leading side, "weekday · day month" on the other
            var header = new Grid { Margin = new Thickness(22, 4, 22, 0) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition());
            int hd, hm, hy; Hijri.Components(engine.LocalNow, engine.Adjust, out hd, out hm, out hy);
            var date = UI.Text(AR.Weekday(engine.LocalNow) + " · " + AR.Num(hd) + " " + Hijri.MonthNames[Math.Max(0, Math.Min(11, hm - 1))], 10.5, AZ.Muted, false, TextWrapping.NoWrap);
            date.VerticalAlignment = VerticalAlignment.Center; date.HorizontalAlignment = HorizontalAlignment.Right; // "Right" mirrors to the far side in RTL
            Grid.SetColumn(date, 1); header.Children.Add(date);
            var seg = new Border { CornerRadius = new CornerRadius(UI.R), Background = AZ.Soft, Padding = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
            var segRow = new StackPanel { Orientation = Orientation.Horizontal };
            var segItems = new List<Border>();
            string[] segNames = { L.tr("العبادة"), L.tr("العمل") };
            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                var b = new Border { CornerRadius = new CornerRadius(UI.R), Padding = new Thickness(9, 2, 9, 3), Cursor = Cursors.Hand, Child = UI.Text(segNames[i], 10.5, Ink.Text, true, TextWrapping.NoWrap) };
                b.MouseLeftButtonUp += (s, e) => { section = idx; foreach (var sI in segItems) StyleSeg(sI, segItems.IndexOf(sI) == section); ShowSection(); };
                segItems.Add(b); segRow.Children.Add(b);
            }
            foreach (var sI in segItems) StyleSeg(sI, segItems.IndexOf(sI) == section);
            seg.Child = segRow; header.Children.Add(seg);
            rootGrid.Children.Add(header);

            // tabs: a centred capsule of 64-wide tabs, the gear on the trailing side
            const double TabW = 64, StripW = 5 * TabW;
            var tabRow = new Grid { Margin = new Thickness(22, 8, 22, 0), Height = 28 };
            var capsule = new Border { Width = StripW + 4, Height = 26, CornerRadius = new CornerRadius(UI.R), Background = Ink.Wash(0.06), HorizontalAlignment = HorizontalAlignment.Center };
            tabRow.Children.Add(capsule);
            tabHolder = new Canvas { Width = StripW, Height = 22, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            tabStrip = new Grid { Width = StripW, Height = 22, FlowDirection = Lang.Dir };
            for (int i = 0; i < 5; i++) tabStrip.ColumnDefinitions.Add(new ColumnDefinition());
            tabPill = new Border { Background = AZ.AccentGradient, CornerRadius = new CornerRadius(UI.R), Width = TabW - 2, Height = 22 };
            tabHolder.Children.Add(tabPill);
            tabHolder.Children.Add(tabStrip);
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var c = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = new TextBlock { Text = L.tr(TabNames[i]), FontSize = 11, FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontFamily = AZ.Ui } };
                c.MouseLeftButtonUp += (s, e) => SelectTab(idx, true);
                Grid.SetColumn(c, i); tabStrip.Children.Add(c); tabCells.Add(c);
            }
            tabRow.Children.Add(tabHolder);
            var gear = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Ink.Wash(0.06), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right,
                Child = new TextBlock { Text = "⚙", FontFamily = AZ.Emoji, FontSize = 12, Foreground = AZ.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            gear.MouseLeftButtonUp += (s, e) => { if (actions.OpenSettings != null) actions.OpenSettings(); };
            tabRow.Children.Add(gear);
            var shareBtn = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = AZ.B(0xFFFFFF, 0.06), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = L.tr("شارك ستوري"),
                Child = new TextBlock { Text = "⇪", FontFamily = AZ.Emoji, FontSize = 12, Foreground = AZ.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            shareBtn.Background = Ink.Wash(0.06);
            shareBtn.MouseLeftButtonUp += (s, e) => { if (actions.OpenStory != null) actions.OpenStory(null); };
            tabRow.Children.Add(shareBtn);
            Grid.SetRow(tabRow, 1); rootGrid.Children.Add(tabRow);

            pageArea = new Grid { Margin = new Thickness(18, 8, 18, 14), ClipToBounds = true };
            // the update banner sits under the tabs, above the page
            var pageStack = new Grid(); pageStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); pageStack.RowDefinitions.Add(new RowDefinition());
            var banner = Pages.UpdateBanner(); bannerH = 0;
            if (banner != null && reader == null) { pageStack.Children.Add(banner); banner.Measure(new Size(OpenW - 36, double.PositiveInfinity)); bannerH = Math.Ceiling(banner.DesiredSize.Height) + 4; }
            Grid.SetRow(pageArea, 1); pageStack.Children.Add(pageArea);
            Grid.SetRow(pageStack, 2); rootGrid.Children.Add(pageStack);
            openLayer.Children.Add(rootGrid); openLayer.Width = OpenW * openK; openLayer.Height = openBaseH * openK; layerWopen = OpenW * openK;
            openLayer.Visibility = Visibility.Collapsed;
            if (section == 0) { tab = Math.Max(0, Math.Min(4, tab)); StyleTabs(); rootGrid.Loaded += (s, e) => PlacePill(false); ShowPage(0, false); }
            else ShowSection();
        }

        void StyleSeg(Border b, bool on)
        {
            b.Background = on ? (Brush)AZ.AccentGradient : Brushes.Transparent;
            ((TextBlock)b.Child).Foreground = on ? AZ.Navy : AZ.Muted;
        }

        void ShowSection()
        {
            if (section == 0) { tabStrip.Parent.SetValue(UIElement.VisibilityProperty, Visibility.Visible); ShowPage(0, false); return; }
            // (the capsule behind the tabs stays, as the Mac keeps the settings button on the same row)
            tabStrip.Parent.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
            tickers.Clear(); pageArea.Children.Clear();
            var card = UI.Card(UI.VStack(
                new TextBlock { Text = "🛠", FontFamily = AZ.Emoji, FontSize = 30, HorizontalAlignment = HorizontalAlignment.Center, Foreground = AZ.Gold },
                Center(UI.Text(L.tr("قريبًا إن شاء الله"), 20, AZ.Gold, true), 8),
                Center(UI.Text(L.tr("«إن الله يحب إذا عمل أحدكم عملًا أن يتقنه»"), 15, Ink.Text), 14),
                Center(UI.Text(L.tr("إتقان في الشغل… وإتقان في الصلاة"), 11.5, AZ.Muted), 8)), 18, new Thickness(24, 40, 24, 40));
            FitOpen(card);
            pageArea.Children.Add(card);
        }
        static UIElement Center(TextBlock t, double top) { t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, top, 0, 0); return t; }

        static readonly int[] MacTab = { 0, 2, 3, 4, 1 };   // this island's tab order -> the Mac's tab ids
        static Color SectionColor(int winTab, double a = 1) { return AZ.C(IslandTheme.Section(MacTab[winTab]), a); }
        void StyleTabs()
        {
            for (int i = 0; i < tabCells.Count; i++)
                ((TextBlock)tabCells[i].Child).Foreground = i == tab ? AZ.Navy : new SolidColorBrush(SectionColor(i, 0.78));
            var c = SectionColor(tab);
            tabPill.Background = new LinearGradientBrush(c, SectionColor(tab, 0.78), 90);
        }
        double PillX(int idx)
        {
            // computed, not measured: the layer is still collapsed (unmeasured) when the panel is first built.
            // The strip is 5 equal cells; in Arabic the first tab is on the right.
            double cell = tabStrip.Width / 5;
            int slot = Lang.Dir == FlowDirection.RightToLeft ? 4 - idx : idx;
            return slot * cell + (cell - tabPill.Width) / 2;
        }
        void PlacePill(bool anim)
        {
            double x = PillX(tab);
            if (!anim) { Canvas.SetLeft(tabPill, x); return; }
            tabPill.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(280)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        void SelectTab(int idx, bool anim)
        {
            if (idx == tab && pageArea.Children.Count > 0) return;
            int old = tab; tab = idx; StyleTabs(); PlacePill(anim);
            ShowPage(old, anim);
        }

        void ShowPage(int from, bool anim)
        {
            tickers.Clear();
            var ctx = new PageCtx { HadithOpen = () => hadithOpen, SetHadithOpen = v => { hadithOpen = v; ShowPage(tab, false); }, OpenReader = OpenReader, OwedText = OwedText, Engine = engine, Actions = actions, Tickers = tickers, Rebuild = () => ShowPage(tab, false), Show = a => ShowAlert(a) };
            UIElement page;
            try { page = Pages.Build(tab, ctx); } catch (Exception ex) { AppLog.Write("page " + ex); page = UI.Text("…", 12); }
            // "Today" is laid out to fit without scrolling, like the Mac; the other pages scroll
            FrameworkElement sv;
            { var scroll = UI.Scroll(page); scroll.Padding = new Thickness(0, 0, 4, 0); sv = scroll; }
            pageArea.Children.Clear(); pageArea.Children.Add(sv);
            FitOpen((FrameworkElement)page);
            if (anim)
            {
                // RTL: the first tab is on the right, so moving to a later tab slides content in from the left.
                double dir = (tab > from) == Lang.En ? 1 : -1;
                sv.Opacity = 0; UI.Fade(sv, 1, 220); UI.Slide(sv, 46 * dir, 280);
            }
        }
    }
}
