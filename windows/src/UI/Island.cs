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
        public Action<MorningEvening.Kind> OpenAdhkar;
        public Action<Alert> Show;
        public Action ConfirmOwed;
    }

    /// <summary>The notch island: a black shape with concave "shoulders" hanging from the top edge of the primary screen.
    /// Idle pill → hover widens (spring) then drops down → pages. Alerts reuse the same body.</summary>
    public sealed class IslandWindow : Window
    {
        const double S = 14;                 // shoulder radius
        const double IdleH = 34, OpenW = 620, OpenH = 506, AlertW = 540, R = 22;
        enum Mode { Idle, Open, Alert }

        readonly PrayerEngine engine; readonly IslandActions actions;
        readonly Canvas root = new Canvas { Background = Brushes.Transparent };
        readonly System.Windows.Shapes.Path shape = new System.Windows.Shapes.Path { Fill = Brushes.Black };
        readonly Canvas host = new Canvas { ClipToBounds = true };
        readonly Canvas idleLayer = new Canvas(), openLayer = new Canvas(), alertLayer = new Canvas();
        readonly Spring sw = new Spring(190) { Stiffness = 170, Damping = 17 }, sh = new Spring(IdleH) { Stiffness = 190, Damping = 20 };
        Mode mode = Mode.Idle;
        double winW, winH, idleW = 190, alertH = 100, layerWopen = OpenW, layerWalert = AlertW, layerWidle = 190;
        bool hooked, shrinkPending; DateTime last, hDelayAt, wDelayAt; double? pendingH, pendingW; Mode fadeInTarget = Mode.Idle; bool fadeInPending;
        DispatcherTimer hoverTimer, leaveTimer, alertTimer;
        Alert current; readonly Queue<Alert> queue = new Queue<Alert>();
        readonly List<Action> tickers = new List<Action>();
        int tab = 0, section = 0;
        Border tabPill; Grid tabStrip; Canvas tabHolder; List<Border> tabCells = new List<Border>(); Grid pageArea;
        TextBlock idleName, idleTime; Border idleFuel; Grid idleGrid; Border idleBar;
        public string OwedText;
        bool suppressed;

        public IslandWindow(PrayerEngine e, IslandActions a)
        {
            engine = e; actions = a;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true;
            ResizeMode = ResizeMode.NoResize; ShowActivated = false; Focusable = false; FlowDirection = FlowDirection.LeftToRight; FontFamily = AZ.Ui;
            UseLayoutRounding = true; SnapsToDevicePixels = true; Title = "AZ Itqan Island";
            Content = root;
            root.Children.Add(shape); root.Children.Add(host);
            host.Children.Add(idleLayer); host.Children.Add(openLayer); host.Children.Add(alertLayer);
            openLayer.Visibility = Visibility.Collapsed; alertLayer.Visibility = Visibility.Collapsed;
            idleLayer.FlowDirection = openLayer.FlowDirection = alertLayer.FlowDirection = Lang.Dir;   // the shell is LTR, the content follows the language
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            BuildIdle();
            MouseEnter += (s, ev) => OnEnter(); MouseLeave += (s, ev) => OnLeave();
            SourceInitialized += (s, ev) => { Native.MakeToolWindow(this, false); };   // no WS_EX_NOACTIVATE: the text fields inside need keyboard focus
            Deactivated += (s, ev) => { if (mode == Mode.Open && !IsMouseOver && Dropdown.OpenCount == 0) GoIdle(); };
            Dropdown.AnyClosed += () => { if (mode == Mode.Open && !IsMouseOver) OnLeave(); };
            Loaded += (s, ev) => { Reposition(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, ev) => Dispatcher.BeginInvoke(new Action(Reposition));
            RefreshIdle();
            sw.Value = sw.Target = idleW; sh.Value = sh.Target = IdleH;
            winW = idleW + 2 * S; winH = IdleH;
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
            double W = sw.Value, H = sh.Value, TW = W + 2 * S, x0 = (winW - TW) / 2;
            var g = new StreamGeometry();
            double r = Math.Min(R, H / 2);
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x0, 0), true, true);
                c.LineTo(new Point(x0 + TW, 0), true, false);
                c.ArcTo(new Point(x0 + TW - S, S), new Size(S, S), 0, false, SweepDirection.Counterclockwise, true, false);
                c.LineTo(new Point(x0 + TW - S, Math.Max(S, H - r)), true, false);
                c.ArcTo(new Point(x0 + TW - S - r, H), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(x0 + S + r, H), true, false);
                c.ArcTo(new Point(x0 + S, Math.Max(S, H - r)), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(x0 + S, S), true, false);
                c.ArcTo(new Point(x0, 0), new Size(S, S), 0, false, SweepDirection.Counterclockwise, true, false);
            }
            g.Freeze(); shape.Data = g;
            Canvas.SetLeft(host, x0 + S); Canvas.SetTop(host, 0);
            host.Width = W; host.Height = H;
            var clip = new StreamGeometry();
            using (var c = clip.Open())
            {
                c.BeginFigure(new Point(0, 0), true, true); c.LineTo(new Point(W, 0), true, false);
                c.LineTo(new Point(W, Math.Max(0, H - r)), true, false);
                c.ArcTo(new Point(W - r, H), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                c.LineTo(new Point(r, H), true, false);
                c.ArcTo(new Point(0, Math.Max(0, H - r)), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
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
            sw.Step(dt); sh.Step(dt);
            ApplyGeometry();
            if (fadeInPending)
            {
                double need = fadeInTarget == Mode.Open ? 0.55 : 0.5;
                double a = sh.Target - IdleH;
                bool ready = fadeInTarget == Mode.Idle || fadeInTarget == Mode.Alert ? true : (sh.Value - IdleH) >= need * (OpenH - IdleH);
                if (ready) { fadeInPending = false; FadeInLayer(fadeInTarget); }
            }
            if (sw.Settled && sh.Settled && !pendingH.HasValue && !pendingW.HasValue && !fadeInPending)
            {
                if (shrinkPending) { shrinkPending = false; ResizeWindow(TargetW() + 2 * S, TargetH()); }
                Unhook();
            }
        }

        double TargetW() { return mode == Mode.Open ? OpenW : mode == Mode.Alert ? AlertW : idleW; }
        double TargetH() { return mode == Mode.Open ? OpenH : mode == Mode.Alert ? alertH : IdleH; }

        Canvas LayerFor(Mode m) { return m == Mode.Open ? openLayer : m == Mode.Alert ? alertLayer : idleLayer; }
        void FadeInLayer(Mode m)
        {
            var l = LayerFor(m); l.Visibility = Visibility.Visible; l.Opacity = 0; UI.Fade(l, 1, 200);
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
            bool growing = tw + 2 * S > winW || th > winH;
            if (growing) ResizeWindow(Math.Max(winW, tw + 2 * S), Math.Max(winH, th)); shrinkPending = !growing && (tw + 2 * S < winW || th < winH);
            if (m == Mode.Open && prev == Mode.Idle)
            { sw.Target = tw; pendingH = th; hDelayAt = DateTime.UtcNow.AddMilliseconds(150); }
            else if (prev == Mode.Open)
            { sh.Target = th; pendingW = tw; wDelayAt = DateTime.UtcNow.AddMilliseconds(170); }
            else { sw.Target = tw; sh.Target = th; }
            fadeInTarget = m; fadeInPending = true;
            Hook();
        }

        // ---------- hover ----------
        void OnEnter()
        {
            if (leaveTimer != null) leaveTimer.Stop();
            if (mode == Mode.Alert) { if (alertTimer != null) alertTimer.Stop(); return; }
            if (mode != Mode.Idle || suppressed) return;
            if (hoverTimer == null) { hoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) }; hoverTimer.Tick += (s, e) => { hoverTimer.Stop(); if (IsMouseOver && mode == Mode.Idle) GoOpen(); }; }
            hoverTimer.Stop(); hoverTimer.Start();
        }
        void OnLeave()
        {
            if (hoverTimer != null) hoverTimer.Stop();
            if (mode == Mode.Alert) { if (current != null && !current.Sticky) RestartAlertTimer(4); return; }
            if (mode != Mode.Open) return;
            if (leaveTimer == null) { leaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) }; leaveTimer.Tick += (s, e) => { leaveTimer.Stop(); if (!IsMouseOver && !PopupOpen && Dropdown.OpenCount == 0 && mode == Mode.Open) GoIdle(); }; }
            leaveTimer.Stop(); leaveTimer.Start();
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
            sw.Value = sw.Target = idleW; sh.Value = sh.Target = IdleH; pendingH = pendingW = null; fadeInPending = false; Unhook();
            ResizeWindow(idleW + 2 * S, IdleH);
        }

        // ---------- idle pill ----------
        void BuildIdle()
        {
            idleName = UI.Text("", 12, Brushes.White, true, TextWrapping.NoWrap); idleTime = UI.Text("", 12, AZ.Lime, true, TextWrapping.NoWrap);
            var dot = UI.Text("·", 12, AZ.Muted, false, TextWrapping.NoWrap);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(idleName); dot.Margin = new Thickness(7, 0, 7, 0); row.Children.Add(dot); row.Children.Add(idleTime);
            idleGrid = new Grid { Height = IdleH }; idleGrid.Children.Add(row); row.Margin = new Thickness(0, -3, 0, 0);
            idleBar = new Border { Height = 3, CornerRadius = new CornerRadius(2), Background = AZ.Soft, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 14, 7) };
            idleFuel = new Border { Height = 3, CornerRadius = new CornerRadius(2), Background = AZ.Lime, HorizontalAlignment = HorizontalAlignment.Left };
            idleBar.Child = idleFuel;
            idleGrid.Children.Add(idleBar);
            idleLayer.Children.Add(idleGrid);
        }

        /// <summary>Called every minute (and on each tick while live).</summary>
        public void RefreshIdle()
        {
            var n = engine.Next; var p = n.Item1; double secs = (n.Item2 - engine.Now).TotalSeconds;
            if (!string.IsNullOrEmpty(OwedText)) { idleName.Text = OwedText; idleName.Foreground = AZ.Coral; idleTime.Text = ""; }
            else { idleName.Text = p.Arabic(engine.IsFriday && p == Prayer.Dhuhr); idleName.Foreground = Brushes.White; idleTime.Text = AR.Countdown(secs); }
            idleName.Measure(new Size(400, 40)); idleTime.Measure(new Size(400, 40));
            double tw = idleName.DesiredSize.Width + (string.IsNullOrEmpty(idleTime.Text) ? 0 : idleTime.DesiredSize.Width + 20) + 44;
            double nw = Math.Max(150, Math.Min(380, Math.Ceiling(tw)));
            double barW = Math.Max(4, (nw - 28) * engine.Fuel);
            idleFuel.Width = barW; idleFuel.Background = AZ.FuelBrush(engine.Fuel);
            layerWidle = nw; idleGrid.Width = nw; idleLayer.Width = nw; idleLayer.Height = IdleH;
            if (Math.Abs(nw - idleW) > 0.5)
            {
                idleW = nw;
                if (IsLoaded && mode == Mode.Idle && !suppressed) { sw.Value = sw.Target = idleW; ResizeWindow(idleW + 2 * S, IdleH); }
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
            tab = Math.Max(0, Math.Min(4, t)); section = 0;
            if (mode == Mode.Alert) { DismissAlert(); }
            if (mode == Mode.Idle) GoOpen();
            else if (mode == Mode.Open) { GoIdleNow(); GoOpen(); }
            if (leaveTimer == null) { leaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) }; leaveTimer.Tick += (s, e) => { leaveTimer.Stop(); if (!IsMouseOver && !PopupOpen && Dropdown.OpenCount == 0 && mode == Mode.Open) GoIdle(); }; }
            leaveTimer.Stop(); leaveTimer.Interval = TimeSpan.FromSeconds(25); leaveTimer.Start();
        }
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
            var grid = new Grid { Width = AlertW - 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            if (!a.Peek)
            {
                var ic = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = UI.Tint(a.Tint, 0.16), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 12, 0),
                    Child = new TextBlock { Text = a.Icon, FontFamily = AZ.Emoji, FontSize = 17, Foreground = a.Tint, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                grid.Children.Add(ic);
            }
            var col = new StackPanel();
            Grid.SetColumn(col, a.Peek ? 0 : 1); if (a.Peek) Grid.SetColumnSpan(col, 2);
            var title = UI.Text(a.TitleFn != null ? a.TitleFn() : a.Title, a.Peek ? 10.5 : 12.5, a.Tint, true);
            if (a.Title.Length > 0 || a.TitleFn != null) col.Children.Add(title);
            var text = UI.Text(a.TextFn != null ? a.TextFn() : a.Text, a.Peek ? 14.5 : 13.5, Brushes.White);
            text.FontWeight = a.Peek ? FontWeights.SemiBold : FontWeights.Normal; text.Margin = new Thickness(0, 2, 0, 0);
            if (a.Peek) text.TextAlignment = TextAlignment.Center;
            col.Children.Add(text);
            if (!string.IsNullOrEmpty(a.Source)) { var src = UI.Text(a.Source, 10.5, AZ.Muted); src.Margin = new Thickness(0, 3, 0, 0); if (a.Peek) src.TextAlignment = TextAlignment.Center; col.Children.Add(src); }
            if (a.Actions.Count > 0)
            {
                var row = new WrapPanel { Margin = new Thickness(0, 9, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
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
                col.Children.Add(row);
            }
            grid.Children.Add(col);
            if (a.TitleFn != null || a.TextFn != null)
                tickers.Add(() => { if (a.TitleFn != null) title.Text = a.TitleFn(); if (a.TextFn != null) text.Text = a.TextFn(); });
            var pad = new Border { Child = grid, Padding = new Thickness(18, a.Peek ? 8 : 10, 18, a.Peek ? 10 : 14), Width = AlertW };
            pad.Measure(new Size(AlertW, 2000));
            alertH = Math.Max(a.Peek ? 48 : 70, Math.Ceiling(pad.DesiredSize.Height)) + (a.Peek ? 0 : 4);
            alertLayer.Width = AlertW; alertLayer.Height = alertH; layerWalert = AlertW;
            alertLayer.Children.Add(pad);
            alertLayer.Visibility = Visibility.Collapsed;
        }

        // ---------- open panel ----------
        public static readonly string[] TabNames = new[] { "اليوم", "العطاء", "صلة الرحم", "همّتي", "التقرير" };

        void BuildOpen()
        {
            openLayer.Children.Clear(); tickers.Clear(); tabCells.Clear();
            var rootGrid = new Grid { Width = OpenW, Height = OpenH, Margin = new Thickness(0) };
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });
            rootGrid.RowDefinitions.Add(new RowDefinition());

            // header: gear · section switch · date
            var header = new Grid { Margin = new Thickness(16, 8, 16, 0) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var date = UI.Text(Hijri.Format(engine.LocalNow, engine.Adjust), 11.5, AZ.Gold, true, TextWrapping.NoWrap); date.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(date);
            var seg = new Border { CornerRadius = new CornerRadius(16), Background = AZ.Soft, Padding = new Thickness(3), Height = 30 };
            var segRow = new StackPanel { Orientation = Orientation.Horizontal };
            var segItems = new List<Border>();
            string[] segNames = { L.tr("العبادة"), L.tr("العمل") };
            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                var b = new Border { CornerRadius = new CornerRadius(13), Padding = new Thickness(18, 3, 18, 3), Cursor = Cursors.Hand, Child = UI.Text(segNames[i], 12, Brushes.White, true, TextWrapping.NoWrap) };
                b.MouseLeftButtonUp += (s, e) => { section = idx; foreach (var sI in segItems) StyleSeg(sI, segItems.IndexOf(sI) == section); ShowSection(); };
                segItems.Add(b); segRow.Children.Add(b);
            }
            foreach (var sI in segItems) StyleSeg(sI, segItems.IndexOf(sI) == section);
            seg.Child = segRow; Grid.SetColumn(seg, 1); header.Children.Add(seg);
            var gear = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = AZ.Soft, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "⚙", FontFamily = AZ.Emoji, FontSize = 14, Foreground = AZ.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            gear.MouseLeftButtonUp += (s, e) => { if (actions.OpenSettings != null) actions.OpenSettings(); };
            Grid.SetColumn(gear, 2); gear.HorizontalAlignment = HorizontalAlignment.Right; header.Children.Add(gear);
            rootGrid.Children.Add(header);

            // tabs
            tabHolder = new Canvas { Margin = new Thickness(16, 4, 16, 0), Height = 32, FlowDirection = FlowDirection.LeftToRight };
            tabStrip = new Grid { Width = OpenW - 32, Height = 32, FlowDirection = Lang.Dir };
            for (int i = 0; i < 5; i++) tabStrip.ColumnDefinitions.Add(new ColumnDefinition());
            tabPill = new Border { Background = AZ.AccentGradient, CornerRadius = new CornerRadius(16), Width = (OpenW - 32) / 5 - 6, Height = 28 };
            Canvas.SetTop(tabPill, 2);
            tabHolder.Children.Add(tabPill);
            tabHolder.Children.Add(tabStrip);
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var c = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = new TextBlock { Text = L.tr(TabNames[i]), FontSize = 12.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontFamily = AZ.Ui } };
                c.MouseLeftButtonUp += (s, e) => SelectTab(idx, true);
                Grid.SetColumn(c, i); tabStrip.Children.Add(c); tabCells.Add(c);
            }
            Grid.SetRow(tabHolder, 1); rootGrid.Children.Add(tabHolder);

            pageArea = new Grid { Margin = new Thickness(14, 6, 14, 14), ClipToBounds = true };
            Grid.SetRow(pageArea, 2); rootGrid.Children.Add(pageArea);
            openLayer.Children.Add(rootGrid); openLayer.Width = OpenW; openLayer.Height = OpenH; layerWopen = OpenW;
            openLayer.Visibility = Visibility.Collapsed;
            tabHolder.Loaded += (s, e) => { };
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
            tabStrip.Parent.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
            tickers.Clear(); pageArea.Children.Clear();
            var card = UI.Card(UI.VStack(
                new TextBlock { Text = "🛠", FontFamily = AZ.Emoji, FontSize = 30, HorizontalAlignment = HorizontalAlignment.Center, Foreground = AZ.Gold },
                Center(UI.Text(L.tr("قريبًا إن شاء الله"), 20, AZ.Gold, true), 8),
                Center(UI.Text(L.tr("«إن الله يحب إذا عمل أحدكم عملًا أن يتقنه»"), 15, Brushes.White), 14),
                Center(UI.Text(L.tr("إتقان في الشغل… وإتقان في الصلاة"), 11.5, AZ.Muted), 8)), 18, new Thickness(24, 40, 24, 40));
            card.VerticalAlignment = VerticalAlignment.Center;
            pageArea.Children.Add(card);
        }
        static UIElement Center(TextBlock t, double top) { t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, top, 0, 0); return t; }

        void StyleTabs() { for (int i = 0; i < tabCells.Count; i++) ((TextBlock)tabCells[i].Child).Foreground = i == tab ? AZ.Navy : AZ.Muted; }

        double PillX(int idx)
        {
            try
            {
                var c = tabCells[idx]; var p = c.TransformToAncestor(tabHolder).Transform(new Point(c.ActualWidth / 2, c.ActualHeight / 2));
                return p.X - tabPill.Width / 2;
            }
            catch { return 0; }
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
            var ctx = new PageCtx { Engine = engine, Actions = actions, Tickers = tickers, Rebuild = () => ShowPage(tab, false), Show = a => ShowAlert(a) };
            UIElement page;
            try { page = Pages.Build(tab, ctx); } catch (Exception ex) { AppLog.Write("page " + ex); page = UI.Text("…", 12); }
            var sv = UI.Scroll(page); sv.Padding = new Thickness(0, 0, 4, 0);
            pageArea.Children.Clear(); pageArea.Children.Add(sv);
            if (anim)
            {
                // RTL: the first tab is on the right, so moving to a later tab slides content in from the left.
                double dir = (tab > from) == Lang.En ? 1 : -1;
                sv.Opacity = 0; UI.Fade(sv, 1, 220); UI.Slide(sv, 46 * dir, 280);
            }
        }
    }
}
