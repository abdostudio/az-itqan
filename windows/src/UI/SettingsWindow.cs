using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AZItqan
{
    /// <summary>Settings, laid out like SettingsView.swift: a side bar with six pages, and inside each page a few parts.
    /// The AZ mark and the maker's links sit at the foot of the side bar.</summary>
    public sealed class SettingsWindow : Window
    {
        class PageDef { public string Title, Icon; public Func<uint> Color; public string[] Parts; }

        readonly AppSettings s = AppSettings.I; readonly PrayerEngine engine; readonly Action testLock; readonly Action<string> restart;
        readonly List<PageDef> pages;
        readonly Dictionary<int, int> subs = new Dictionary<int, int>();
        readonly StackPanel side = new StackPanel(); readonly ContentControl sideFoot = new ContentControl(); readonly ContentControl paneHost = new ContentControl();
        int page;

        public SettingsWindow(PrayerEngine e, Action testLock, Action<string> restart)
        {
            engine = e; this.testLock = testLock; this.restart = restart;
            pages = new List<PageDef>
            {
                new PageDef { Title = L.tr("مدينتي"), Icon = "📍", Color = () => Ink.AccentHex, Parts = new[] { L.tr("المدينة"), L.tr("اللغة") } },
                new PageDef { Title = L.tr("شاشة الصلاة"), Icon = "🔒", Color = () => Ink.Deepen(0x9DB0FF), Parts = new[] { L.tr("القفل"), L.tr("التأجيل"), L.tr("المشاركة") } },
                new PageDef { Title = L.tr("المظهر"), Icon = "🎨", Color = () => Ink.Deepen(0xC79BFF), Parts = new[] { L.tr("اللون"), L.tr("الفتح") } },
                new PageDef { Title = L.tr("التذكير"), Icon = "🔔", Color = () => Ink.GoldHex, Parts = new[] { L.tr("الأذان"), L.tr("التذكيرات"), L.tr("الورد") } },
                new PageDef { Title = L.tr("العطاء"), Icon = "♥", Color = () => Ink.Deepen(0xFF9E8A), Parts = new[] { L.tr("الصدقة والزكاة"), L.tr("صلة الرحم") } },
                new PageDef { Title = L.tr("متقدم"), Icon = "⚙", Color = () => Ink.Deepen(0x5EEAD4), Parts = new[] { L.tr("الحساب"), L.tr("المواعيد"), L.tr("عام") } },
            };
            Title = L.tr("الإعدادات") + " — AZ Itqan"; Width = 800; Height = 640; MinWidth = 640; MinHeight = 420;
            MaxHeight = SystemParameters.WorkArea.Height - 8; MaxWidth = SystemParameters.WorkArea.Width - 8;
            Background = AZ.DeepGradient; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf; Foreground = Ink.Text;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true; SourceInitialized += (a, b) => Native.DarkTitleBar(this);

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.6) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            var sideGrid = new Grid(); sideGrid.RowDefinitions.Add(new RowDefinition()); sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sideGrid.Children.Add(side); Grid.SetRow(sideFoot, 1); sideGrid.Children.Add(sideFoot);
            var sideBg = new Border { Background = Ink.Light ? AZ.B(0x000000, 0.03) : AZ.B(0x000000, 0.18), Child = sideGrid, Padding = new Thickness(12, 18, 12, 14) };
            root.Children.Add(sideBg);
            var line = new Border { Background = Ink.Line }; Grid.SetColumn(line, 1); root.Children.Add(line);
            Grid.SetColumn(paneHost, 2); root.Children.Add(paneHost);
            Content = root;
            Closing += (a, c) => { c.Cancel = true; Hide(); };
            Refresh();
        }

        public void ShowTab(int t, int part = 0) { page = Math.Max(0, Math.Min(pages.Count - 1, t)); subs[page] = part; Refresh(); ShowIt(); }
        public void ShowIt() { Background = AZ.DeepGradient; Foreground = Ink.Text; Refresh(); if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); Topmost = true; Topmost = false; }

        int Sub { get { int v; return subs.TryGetValue(page, out v) ? Math.Min(v, pages[page].Parts.Length - 1) : 0; } }
        void Refresh() { BuildSide(); BuildPane(); }

        // ---------------------------------------------------------------- side bar
        void BuildSide()
        {
            side.Children.Clear();
            var mark = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(UI.R), Background = new LinearGradientBrush(AZ.C(AZ.RoyalHex), AZ.C(AZ.IndigoHex), 90),
                Child = new TextBlock { Text = "☾", FontSize = 18, Foreground = AZ.LimeF, FontFamily = AZ.Emoji, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var name = UI.Text("AZ Itqan", 15, Ink.Text, true, TextWrapping.NoWrap); var ver = UI.Text("v" + UpdateChecker.Current, 10, Ink.Muted, false, TextWrapping.NoWrap);
            var title = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0) }; title.Children.Add(name); title.Children.Add(ver);
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 14) }; head.Children.Add(mark); head.Children.Add(title);
            side.Children.Add(head);
            for (int i = 0; i < pages.Count; i++)
            {
                int idx = i; var p = pages[i]; bool on = idx == page; uint col = p.Color();
                var icon = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(7), Background = on ? (Brush)AZ.B(col) : AZ.B(col, 0.14),
                    Child = new TextBlock { Text = p.Icon, FontFamily = AZ.Emoji, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = on ? Ink.OnAccent : AZ.B(col), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                var label = UI.Text(p.Title, 12.5, on ? Ink.Text : Ink.Muted, on, TextWrapping.NoWrap); label.Margin = new Thickness(9, 0, 0, 0); label.VerticalAlignment = VerticalAlignment.Center;
                var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(icon); row.Children.Add(label);
                var entry = new Border { Child = row, Padding = new Thickness(7, 6, 7, 6), CornerRadius = new CornerRadius(UI.R), Background = on ? Ink.Wash(0.09) : Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 4) };
                entry.MouseLeftButtonUp += (a, b) => { page = idx; Refresh(); };
                side.Children.Add(entry);
            }
            // the AZ mark and the three links, one row at the foot
            var foot = new Grid(); foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); foot.ColumnDefinitions.Add(new ColumnDefinition()); foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var links = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
            links.Children.Add(Social("Bē", "Behance", "https://www.behance.net/Abdostudio")); links.Children.Add(Social("in", "LinkedIn", "https://www.linkedin.com/in/abdostudio/")); links.Children.Add(Social("✉", Pages.MakerEmail, "mailto:" + Pages.MakerEmail));
            foot.Children.Add(links);
            var az = new Image { Source = AppIcon.Wpf, Width = 24, Height = 24, ToolTip = "Abdelrahman Ahmed", FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
            Grid.SetColumn(az, 2); foot.Children.Add(az);
            sideFoot.Content = new Border { Child = foot, Background = Brushes.White, CornerRadius = new CornerRadius(UI.R), Padding = new Thickness(3, 3, 5, 3) };
        }

        static FrameworkElement Social(string glyph, string tip, string url)
        {
            var t = new TextBlock { Text = glyph, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = AZ.B(0x162950), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontFamily = AZ.Emoji };
            var b = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(7), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = t, ToolTip = tip };
            b.MouseEnter += (a, c) => { b.Background = AZ.B(0xEDF2FF); t.Foreground = AZ.B(0x1356D4); }; b.MouseLeave += (a, c) => { b.Background = Brushes.Transparent; t.Foreground = AZ.B(0x162950); };
            b.MouseLeftButtonUp += (a, c) => W.Open(url);
            return b;
        }

        // ---------------------------------------------------------------- pane
        void BuildPane()
        {
            var p = pages[page]; uint color = p.Color(); int sub = Sub;
            var col = new StackPanel { Margin = new Thickness(22, 26, 22, 20) };
            col.Children.Add(UI.Text(p.Title, 20, Ink.Text, true));
            // the parts of this page
            var bar = new UniformGrid { Rows = 1 };
            for (int i = 0; i < p.Parts.Length; i++)
            {
                int idx = i; bool on = idx == sub;
                var t = UI.Text(p.Parts[i], 12, on ? Ink.OnAccent : Ink.Muted, on, TextWrapping.NoWrap); t.HorizontalAlignment = HorizontalAlignment.Center;
                var b = new Border { Child = t, Padding = new Thickness(0, 7, 0, 7), CornerRadius = new CornerRadius(UI.R), Background = on ? (Brush)AZ.B(color) : Brushes.Transparent, Cursor = Cursors.Hand };
                b.MouseLeftButtonUp += (a, c) => { subs[page] = idx; BuildPane(); };
                bar.Children.Add(b);
            }
            var barBox = new Border { Child = bar, Padding = new Thickness(3), CornerRadius = new CornerRadius(UI.R), Background = Ink.Wash(0.06), Margin = new Thickness(0, 12, 0, 8) };
            col.Children.Add(barBox);
            UIElement content;
            try { content = PageContent(page, sub); } catch (Exception ex) { AppLog.Write("settings " + ex); content = UI.Text("…", 12); }
            col.Children.Add(content);
            var sv = UI.Scroll(col); sv.Padding = new Thickness(0, 0, 2, 0);
            paneHost.Content = sv;
        }

        UIElement PageContent(int pg, int sub)
        {
            switch (pg * 10 + sub)
            {
                case 0: return CityPart();
                case 1: return LanguagePart();
                case 10: return LockPart();
                case 11: return TimingPart();
                case 12: return BuddyPart();
                case 20: return ColorPart();
                case 21: return OpenPart();
                case 30: return AdhanPart();
                case 31: return AlertsPart();
                case 32: return WirdPart();
                case 40: return GivingPart();
                case 41: return RahimPart();
                case 50: return MethodPart();
                case 51: return OffsetsPart();
                default: return GeneralPart();
            }
        }

        // ---- مدينتي
        UIElement CityPart()
        {
            var p = new StackPanel();
            if (s.LocationConfirmed && !s.TimeZoneMatches)
            {
                var warn = new StackPanel();
                warn.Children.Add(UI.Text(L.tr("توقيت المدينة المختارة مختلف عن توقيت جهازك"), 13, AZ.Gold, true));
                warn.Children.Add(UI.Text(L.tr("شاشة الصلاة مش هتقفل الجهاز لحد ما مدينتك تبقى صح، عشان ما تظهرش في وقت غلط."), 11.5, AZ.Muted));
                var c = UI.Card(warn, 14, new Thickness(14, 12, 14, 12), UI.Tint(AZ.Gold, 0.10), UI.Tint(AZ.Gold, 0.45)); c.Margin = new Thickness(0, 0, 0, 8); p.Children.Add(c);
            }
            p.Children.Add(CityPicker());
            return p;
        }

        UIElement LanguagePart()
        {
            var p = new StackPanel();
            var lang = new Dropdown(new[] { "العربية", "English" }, s.Language == "en" ? 1 : 0, 110);
            lang.Selected += i => { var v = i == 1 ? "en" : "ar"; if (v != s.Language) { s.Language = v; restart(L.tr("اللغة")); } };
            p.Children.Add(W.Row("اللغة · Language", lang));
            if (!Lang.En)
            {
                var dia = new Dropdown(new[] { L.tr("مصري"), L.tr("سعودي") }, s.DialectCode == "sa" ? 1 : 0, 110);
                dia.Selected += i => { var v = i == 1 ? "sa" : "eg"; if (v != s.DialectCode) { s.DialectCode = v; restart(L.tr("اللهجة")); } };
                p.Children.Add(W.Row(L.tr("اللهجة"), dia, L.tr("بتغيّر كلام الأداة بس… القرآن والأحاديث والأذكار زي ما هي.")));
            }
            return p;
        }

        // ---- شاشة الصلاة
        UIElement LockPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("شاشة الصلاة")));
            p.Children.Add(W.Row(L.tr("اقفل الشاشة وقت الأذان"), W.Tog(s.LockEnabled, v => { s.LockEnabled = v; BuildPane(); }), L.tr("الشاشة مش بتفتح لوحدها… بتفتح بس لما تأكد إنك صلّيت (أو تأجّل / طوارئ).")));
            var pw = new WrapPanel();
            foreach (var pr in Prayers.Fard)
            {
                var pp = pr; var b = new PillButton(pr.Arabic(), s.LockPrayers.Contains(pr.Key()), AZ.Lime, 11.5);
                b.Click += () => { s.ToggleLock(pp, !s.LockPrayers.Contains(pp.Key())); BuildPane(); }; pw.Children.Add(b);
            }
            p.Children.Add(new Border { Child = pw, Padding = new Thickness(10, 8, 10, 8), CornerRadius = new CornerRadius(UI.R), Background = AZ.Softer, Margin = new Thickness(0, 0, 0, 5) });
            p.Children.Add(W.Row(L.tr("زرار «صلّيت» يظهر بعد"), W.Stepper(s.DoneAfterMinutes, 0, 15, 1, W.Min(), v => s.DoneAfterMinutes = v)));
            p.Children.Add(W.Row(L.tr("ما تقفلش وأنا في ميتنج (Zoom / Teams / Meet / FaceTime)"), W.Tog(s.DeferInMeetings, v => s.DeferInMeetings = v)));
            var test = new PillButton("▶ " + L.tr("جرّب شاشة الصلاة"), true); test.HorizontalAlignment = HorizontalAlignment.Left; test.Margin = new Thickness(0, 6, 0, 0); test.Click += () => testLock(); p.Children.Add(test);
            return p;
        }

        UIElement TimingPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("التأجيل والطوارئ")));
            if (!s.LockEnabled) { p.Children.Add(UI.Text(L.tr("شغّل قفل الشاشة الأول."), 11.5, AZ.Muted)); return p; }
            p.Children.Add(W.Row(L.tr("عدد مرات التأجيل في الصلاة"), W.Stepper(s.MaxSnoozes, 0, 2, 1, W.Plain(), v => s.MaxSnoozes = v)));
            p.Children.Add(W.Row(L.tr("مدة التأجيل"), W.Stepper(s.SnoozeMinutes, 1, 15, 1, W.Min(), v => s.SnoozeMinutes = v)));
            p.Children.Add(W.Row(L.tr("التأجيل متاح بس في أول"), W.Stepper(s.SnoozeWindowMinutes, 1, 30, 1, W.Min(), v => s.SnoozeWindowMinutes = v)));
            p.Children.Add(W.Row(L.tr("بعد الطوارئ، اقفل تاني بعد"), W.Stepper(s.FollowUpMinutes, 5, 60, 5, W.Min(), v => s.FollowUpMinutes = v)));
            return p;
        }

        UIElement BuddyPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("المشاركة وصاحبك")));
            p.Children.Add(W.Row(L.tr("صلّي مع صاحبك"), W.Tog(s.BuddyEnabled, v => s.BuddyEnabled = v)));
            TextBox nb; var nf = UI.Field(out nb, s.BuddyName, null, 160); nb.TextChanged += (a, b) => s.BuddyName = nb.Text; p.Children.Add(W.Row(L.tr("اسمه"), nf));
            TextBox pb; var pf = UI.Field(out pb, s.BuddyPhone, null, 160, true); pb.TextChanged += (a, b) => s.BuddyPhone = pb.Text; p.Children.Add(W.Row(L.tr("رقم واتساب (اختياري)"), pf));
            return p;
        }

        // ---- المظهر
        UIElement ColorPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("لون النوتش")));
            p.Children.Add(IslandPreview());
            p.Children.Add(IslandColors());
            return p;
        }

        UIElement OpenPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("طريقة فتح النوتش")));
            string[] ids = { "hover", "slow", "click" };
            var seg = Segmented(new[] { L.tr("بعد نص ثانية"), L.tr("بعد ثانية"), L.tr("بالضغط بس") }, Math.Max(0, Array.IndexOf(ids, s.NotchOpen)), i => s.NotchOpen = ids[i]);
            p.Children.Add(W.Row(L.tr("النوتش يفتح"), seg));
            var note = UI.Text(L.tr("وفي كل الأحوال: الصلاة والعداد بيظهروا آخر ١٥ دقيقة قبل الأذان، ولما تقف عليها بالماوس"), 11, AZ.Muted); note.Margin = new Thickness(2, 6, 2, 0); p.Children.Add(note);
            return p;
        }

        static FrameworkElement Segmented(string[] labels, int selected, Action<int> pick)
        {
            var grid = new UniformGrid { Rows = 1 }; var items = new List<Border>();
            Action<int> mark = n =>
            {
                for (int k = 0; k < items.Count; k++)
                {
                    bool on = k == n; items[k].Background = on ? (Brush)AZ.AccentGradient : Brushes.Transparent;
                    var tt = (TextBlock)items[k].Child; tt.Foreground = on ? AZ.Navy : AZ.Muted; tt.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
                }
            };
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var t = UI.Text(labels[i], 11.5, Ink.Muted, false, TextWrapping.NoWrap); t.HorizontalAlignment = HorizontalAlignment.Center;
                var b = new Border { Child = t, Padding = new Thickness(11, 5, 11, 6), CornerRadius = new CornerRadius(UI.R), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                items.Add(b); grid.Children.Add(b);
                b.MouseLeftButtonUp += (a, c) => { pick(idx); mark(idx); };
            }
            mark(selected);
            return new Border { Child = grid, Padding = new Thickness(2), CornerRadius = new CornerRadius(UI.R), Background = Ink.Wash(0.07) };
        }
        /// <summary>A small live copy of the open island, so a colour can be judged without leaving Settings.</summary>
        UIElement IslandPreview()
        {
            var theme = IslandTheme.Current;
            var sky = new LinearGradientBrush(AZ.C(0x8DA2C8), AZ.C(0xC9B8D9), 90);
            var island = new StackPanel { Width = 330, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0) };
            var stops = Ink.IslandStops(true);
            var fill = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
            fill.GradientStops.Add(new GradientStop(stops[0], 0)); fill.GradientStops.Add(new GradientStop(stops[1], 0.5)); fill.GradientStops.Add(new GradientStop(stops[2], 1));
            var cap = new Border { Width = 96, Height = 18, CornerRadius = new CornerRadius(7), Background = AZ.B(0x1A1A1A), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -5, 0, 9) };
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 9) };
            foreach (int i in new[] { 0, 2, 3, 4, 1 })
                tabs.Children.Add(new Border { Width = 40, Height = 12, CornerRadius = new CornerRadius(6), Background = AZ.B(IslandTheme.Section(i), i == 0 ? 1 : 0.28), Margin = new Thickness(1.5, 0, 1.5, 0) });
            var cells = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var pr in Prayers.Fard)
            {
                var n = UI.Text(pr.Arabic(engine.IsFriday && pr == Prayer.Dhuhr), 9, Ink.Muted, false, TextWrapping.NoWrap); n.HorizontalAlignment = HorizontalAlignment.Center;
                var t = UI.Text(engine.Today.ContainsKey(pr) ? AR.Time(engine.Today[pr], engine.Tz) : "—", 11, Ink.Text, true, TextWrapping.NoWrap); t.HorizontalAlignment = HorizontalAlignment.Center;
                cells.Children.Add(new Border { Width = 50, Padding = new Thickness(0, 4, 0, 4), Margin = new Thickness(2.5, 0, 2.5, 0), CornerRadius = new CornerRadius(UI.R), Background = Ink.Card, Child = UI.VStack(n, t) });
            }
            island.Children.Add(cap); island.Children.Add(tabs); island.Children.Add(cells);
            var edge = new LinearGradientBrush { StartPoint = new Point(0.5, 0.5), EndPoint = new Point(0.5, 1) };
            var g = AZ.C(theme.Glow, 0.8); edge.GradientStops.Add(new GradientStop(Color.FromArgb(0, g.R, g.G, g.B), 0)); edge.GradientStops.Add(new GradientStop(g, 1));
            var shape = new Border { Child = island, Background = fill, Width = 330, Height = 108, BorderBrush = edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(0, 0, 20, 20), VerticalAlignment = VerticalAlignment.Top, Padding = new Thickness(0, 0, 0, 6),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = AZ.C(theme.Glow), Opacity = theme.IsLight ? 0.18 : 0.4, BlurRadius = 14, ShadowDepth = 4, Direction = 270 } };
            var box = new Border { Background = sky, CornerRadius = new CornerRadius(UI.R), Height = 132, Child = shape, ClipToBounds = true, Margin = new Thickness(0, 0, 0, 10) };
            return box;
        }

        UIElement IslandColors()
        {
            var p = new StackPanel();
            var wrap = new WrapPanel();
            Action<IslandTheme> add = t =>
            {
                bool on = s.IslandThemeId == t.Id;
                var stops = t.IsLight ? new[] { Colors.White, Colors.White, AZ.C(t.End), AZ.C(t.Glow, 0.5) } : new[] { Colors.Black, AZ.C(t.Mid), AZ.C(t.End), AZ.C(t.Glow, 0.85) };
                var fill = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
                for (int i = 0; i < stops.Length; i++) fill.GradientStops.Add(new GradientStop(stops[i], i / (double)(stops.Length - 1)));
                var dot = new Ellipse { Width = 30, Height = 30, Fill = fill, Stroke = on ? AZ.B(Ink.AccentHex) : Ink.Wash(0.18), StrokeThickness = on ? 2.5 : 1 };
                var label = UI.Text(t.Name, 9, on ? Ink.Accent : Ink.Muted, false, TextWrapping.NoWrap); label.HorizontalAlignment = HorizontalAlignment.Center; label.Margin = new Thickness(0, 4, 0, 0);
                var cell = new StackPanel { Margin = new Thickness(0, 0, 10, 10), MinWidth = 44, Cursor = Cursors.Hand, Background = Brushes.Transparent };
                cell.Children.Add(dot); dot.HorizontalAlignment = HorizontalAlignment.Center; cell.Children.Add(label);
                cell.MouseLeftButtonUp += (a, c) => { s.IslandThemeId = t.Id; Background = AZ.DeepGradient; Foreground = Ink.Text; Refresh(); };
                wrap.Children.Add(cell);
            };
            foreach (var t in IslandTheme.Presets) add(t);
            add(IslandTheme.Custom(s.IslandColorA, s.IslandColorB));
            p.Children.Add(wrap);
            if (s.IslandThemeId == "custom")
            {
                p.Children.Add(HueBar(L.tr("اللون الأول"), () => s.IslandColorA, v => s.IslandColorA = v));
                p.Children.Add(HueBar(L.tr("اللون التاني"), () => s.IslandColorB, v => s.IslandColorB = v));
                var n = UI.Text(L.tr("اسحب على الشريط… وبنغمّق اللون شوية عشان الكلام يفضل واضح."), 11, AZ.Muted); n.Margin = new Thickness(0, 4, 0, 0); p.Children.Add(n);
            }
            return p;
        }

        /// <summary>Drag along the rainbow to pick a shade.</summary>
        UIElement HueBar(string label, Func<int> get, Action<int> set)
        {
            var row = new Grid { Margin = new Thickness(0, 8, 0, 0), FlowDirection = FlowDirection.LeftToRight };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) }); row.ColumnDefinitions.Add(new ColumnDefinition());
            var l = UI.Text(label, 11.5, Ink.Text, false, TextWrapping.NoWrap); l.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(l);
            var rainbow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i <= 12; i++) rainbow.GradientStops.Add(new GradientStop(FromHsv(i / 12.0 * 360, 0.78, 0.85), i / 12.0));
            var canvas = new Canvas { Height = 22, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            var track = new Border { Height = 12, CornerRadius = new CornerRadius(6), Background = rainbow }; track.SetBinding(FrameworkElement.WidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = canvas });
            Canvas.SetTop(track, 5); canvas.Children.Add(track);
            var knob = new Ellipse { Width = 20, Height = 20, Stroke = Brushes.White, StrokeThickness = 2, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 0, Opacity = 0.5 } };
            Canvas.SetTop(knob, 1); canvas.Children.Add(knob);
            Action place = () =>
            {
                int v = get(); var c = System.Drawing.Color.FromArgb(255, (v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
                knob.Fill = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
                Canvas.SetLeft(knob, c.GetHue() / 360.0 * Math.Max(0, canvas.ActualWidth - 20));
            };
            Action<Point> drag = pt =>
            {
                double h = Math.Min(0.999, Math.Max(0, (pt.X - 10) / Math.Max(1, canvas.ActualWidth - 20)));
                var col = FromHsv(h * 360, 0.78, 0.62); set((col.R << 16) | (col.G << 8) | col.B); place();
                Background = AZ.DeepGradient;
            };
            canvas.MouseLeftButtonDown += (a, e) => { canvas.CaptureMouse(); drag(e.GetPosition(canvas)); };
            canvas.MouseMove += (a, e) => { if (canvas.IsMouseCaptured) drag(e.GetPosition(canvas)); };
            canvas.MouseLeftButtonUp += (a, e) => { canvas.ReleaseMouseCapture(); BuildPane(); };
            canvas.SizeChanged += (a, e) => place();
            Grid.SetColumn(canvas, 1); row.Children.Add(canvas);
            return row;
        }

        static Color FromHsv(double h, double sat, double val)
        {
            double c = val * sat, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = val - c, r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; } else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }

        // ---- التذكير
        UIElement AdhanPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("الأذان")));
            p.Children.Add(W.Row(L.tr("صوت مع الأذان"), W.Tog(s.SoundEnabled, v => s.SoundEnabled = v)));
            var names = new List<string> { L.tr("أذان منوّع (كل مرة مختلف)") }; names.AddRange(AdhanPlayer.Voices.Select(v => v.Name)); names.Add(L.tr("نغمة قصيرة"));
            var ids = new List<string> { "adhan-mix" }; ids.AddRange(AdhanPlayer.Voices.Select(v => v.Id)); ids.Add("beep");
            var snd = new Dropdown(names, Math.Max(0, ids.IndexOf(s.SoundName)), 190); snd.Selected += i => s.SoundName = ids[i];
            p.Children.Add(W.Row(L.tr("الصوت"), snd));
            p.Children.Add(W.Row(L.tr("علو الصوت"), W.Stepper((int)Math.Round(s.AdhanVolume * 100), 10, 100, 10, v => AR.Num(v) + "%", v => s.AdhanVolume = v / 100.0)));
            var play = new PillButton("▶", false); play.Click += () => AdhanPlayer.Play(s); var stop = new PillButton("■", false, AZ.Coral); stop.Click += () => AdhanPlayer.Stop();
            var pr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) }; pr.Children.Add(play); pr.Children.Add(stop);
            p.Children.Add(pr);
            return p;
        }

        UIElement AlertsPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("التنبيهات والتذكير")));
            p.Children.Add(W.Row(L.tr("تنبيه قبل الأذان"), W.Stepper(s.PreAlertMinutes, 0, 30, 5, W.Min(), v => s.PreAlertMinutes = v)));
            p.Children.Add(W.Row(L.tr("الذِكر يتغير كل"), W.Stepper(s.ReminderMinutes, 0, 120, 5, W.Min(), v => s.ReminderMinutes = v)));
            p.Children.Add(W.Row(L.tr("مدة ظهور الذِكر"), W.Stepper(s.PeekSeconds, 4, 30, 1, v => L.trf("%@ ثانية", AR.Num(v)), v => s.PeekSeconds = v)));
            p.Children.Add(W.Row(L.tr("تذكير بفلسطين ضمن التذكيرات"), W.Tog(s.PalestineReminders, v => s.PalestineReminders = v)));
            p.Children.Add(W.Row(L.tr("تذكير بأذكار الصباح (بعد الفجر) والمساء (بعد العصر)"), W.Tog(s.AdhkarReminders, v => s.AdhkarReminders = v)));
            p.Children.Add(W.Row(L.tr("تذكير بأيام الصيام (الاثنين والخميس، الأيام البيض، عرفة، عاشوراء، ست شوال…)"), W.Tog(s.FastingReminders, v => s.FastingReminders = v)));
            p.Children.Add(W.Row(L.tr("تذكير بصلاة الضحى (نص الوقت بين الشروق والظهر)"), W.Tog(s.DuhaReminder, v => s.DuhaReminder = v)));
            p.Children.Add(W.Row(L.tr("تذكير بقيام الليل (أول الثلث الأخير من الليل)"), W.Tog(s.QiyamReminder, v => s.QiyamReminder = v)));
            p.Children.Add(W.Section(L.tr("عاوز أنام")));
            p.Children.Add(W.Row(L.tr("فكّرني أنام بدري عشان ألحق الفجر"), W.Tog(s.SleepReminder, v => s.SleepReminder = v)));
            p.Children.Add(W.Row(L.tr("ساعات قبل الفجر"), W.Stepper(s.SleepHours, 6, 9, 1, W.Plain(), v => s.SleepHours = v)));
            return p;
        }

        UIElement WirdPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("ورد القرآن اليومي")));
            p.Children.Add(W.Row(L.tr("تذكير بالورد اليومي في النوتش"), W.Tog(s.WirdEnabled, v => s.WirdEnabled = v)));
            p.Children.Add(W.Row(L.tr("وردي كل يوم"), W.Stepper(s.WirdPages, 1, 40, 1, v => L.trf("%@ صفحة", AR.Num(v)), v => { s.WirdPages = v; BuildPane(); })));
            var after = new Dropdown(Prayers.Fard.Select(x => x.Arabic()).ToList(), Math.Max(0, Array.IndexOf(Prayers.Fard, Prayers.FromKey(s.WirdAfter))), 90);
            after.Selected += i => s.WirdAfter = Prayers.Fard[i].Key();
            p.Children.Add(W.Row(L.tr("فكّرني بعد صلاة"), after));
            p.Children.Add(W.Row(L.tr("أنا واقف عند صفحة"), W.Stepper(QuranWird.Page, 1, QuranWird.TotalPages, 1, v => AR.Num(v), v => QuranWird.Page = v)));
            int days = (int)Math.Ceiling(QuranWird.TotalPages / (double)Math.Max(1, s.WirdPages));
            var n = UI.Text(L.trf("بالمعدل ده هتختم كل %@ يوم تقريبًا بإذن الله", AR.Num(days)), 11, AZ.Lime); n.Margin = new Thickness(2, 6, 2, 0); p.Children.Add(n);
            return p;
        }

        // ---- العطاء
        UIElement GivingPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("الصدقة والزكاة")));
            var dd = new Dropdown(new[] { L.tr("مقفول"), L.tr("كل يوم (بعد الظهر)"), L.tr("كل جمعة") }, s.SadaqaReminder == "off" ? 0 : s.SadaqaReminder == "friday" ? 2 : 1, 170);
            dd.Selected += i => s.SadaqaReminder = i == 0 ? "off" : i == 2 ? "friday" : "daily";
            p.Children.Add(W.Row(L.tr("تذكير بالصدقة"), dd));
            TextBox cb; var cf = UI.Field(out cb, Zakat.Currency, null, 110); cb.TextChanged += (a, b) => Zakat.Currency = cb.Text; p.Children.Add(W.Row(L.tr("العملة"), cf));
            p.Children.Add(UI.Text(L.tr("حاسبة الزكاة نفسها في النوتش ← قسم «العطاء»."), 11.5, AZ.Muted));
            return p;
        }

        UIElement RahimPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("صلة الرحم")));
            p.Children.Add(W.Row(L.tr("صلة الرحم"), W.Tog(s.RahimReminders, v => s.RahimReminders = v)));
            p.Children.Add(W.Row(L.tr("كل جمعة"), W.Tog(s.RahimWeekly, v => s.RahimWeekly = v)));
            p.Children.Add(W.Row(L.tr("رمضان والعيدين"), W.Tog(s.RahimSeasons, v => s.RahimSeasons = v)));
            return p;
        }

        // ---- متقدم
        UIElement MethodPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("طريقة الحساب")));
            var methods = CalcMethod.All; int mi = methods.FindIndex(m => m.Id == s.MethodId);
            var md = new Dropdown(methods.Select(m => m.Arabic).ToList(), Math.Max(0, mi), 260); md.Selected += i => s.MethodId = methods[i].Id;
            p.Children.Add(W.Row(L.tr("طريقة الحساب"), md));
            var asr = new Dropdown(new[] { L.tr("الجمهور (شافعي/مالكي/حنبلي)"), L.tr("حنفي") }, s.Hanafi ? 1 : 0, 220); asr.Selected += i => s.Hanafi = i == 1;
            p.Children.Add(W.Row(L.tr("حساب العصر"), asr));
            var hl = new Dropdown(new[] { L.tr("حسب الزاوية (افتراضي)"), L.tr("منتصف الليل"), L.tr("سُبع الليل") }, (int)s.HighLatRule, 200); hl.Selected += i => s.HighLatRule = (HighLat)i;
            p.Children.Add(W.Row(L.tr("البلاد البعيدة عن خط الاستواء"), hl));
            return p;
        }

        UIElement OffsetsPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("تعديل المواعيد بالدقايق (عشان تطابق مسجدك)")));
            foreach (var pr in Prayers.All) { var pp = pr; p.Children.Add(W.Row(pr.Arabic(), W.Stepper(s.Offset(pr), -30, 30, 1, v => (v > 0 ? "+" : "") + AR.Num(v), v => s.SetOffset(pp, v)))); }
            p.Children.Add(W.Row(L.tr("تعديل التاريخ الهجري (رؤية الهلال)"), W.Stepper(s.HijriAdjust, -2, 2, 1, v => (v > 0 ? "+" : "") + AR.Num(v), v => s.HijriAdjust = v)));
            return p;
        }

        UIElement GeneralPart()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("عام")));
            p.Children.Add(W.Row(L.tr("يفتح مع تشغيل ويندوز"), W.Tog(s.StartWithWindows, v => { s.StartWithWindows = v; Autostart.Apply(v); })));
            var upd = UI.Text(UpdateChecker.I.Status, 11, AZ.Muted);
            UpdateChecker.I.StatusChanged += () => { try { upd.Text = UpdateChecker.I.Status; } catch { } };
            var chk = new PillButton(L.tr("شيّك على التحديثات"), true); chk.Click += () => UpdateChecker.I.Check(true);
            var ur = new StackPanel(); ur.Children.Add(chk); ur.Children.Add(upd);
            p.Children.Add(W.Row(L.trf("النسخة %@", UpdateChecker.Current), ur));
            var rel = UpdateChecker.I.Latest;
            if (rel != null) { var dl = new PillButton(L.tr("حمّل التحديث"), true); dl.Click += () => UpdateChecker.I.DownloadAndInstall(null, null); p.Children.Add(W.Row(L.trf("فيه نسخة جديدة: %@", rel.Version), dl)); }
            var cr = UI.Text(AdhanPlayer.Credits, 10.5, AZ.Muted); cr.Margin = new Thickness(2, 14, 2, 2); p.Children.Add(cr);
            p.Children.Add(UI.Text(L.tr("معاني القرآن بالإنجليزي: ترجمة مارمادوك بيكثال (١٩٣٠)"), 10.5, AZ.Muted));
            p.Children.Add(UI.Text("Amiri Quran — SIL Open Font License", 10.5, AZ.Muted));
            return p;
        }

        // ---- city: automatic first, then easy manual choice (country → city, or search)
        void ApplyCity(City c) { s.CityId = c.Id; s.MethodId = c.Method; s.LocationConfirmed = true; Refresh(); }

        UIElement CityPicker()
        {
            var p = new StackPanel();
            var city = Cities.ById(s.CityId) ?? Cities.All[0];

            // 1) the current city, with one-tap confirmation when it was picked automatically
            var head = new StackPanel();
            head.Children.Add(UI.Text(L.tr("مدينتك"), 11, AZ.Muted));
            var name = UI.Text("📍 " + city.Display + " — " + city.CountryDisplay, 18, Brushes.White, true); name.FontFamily = AZ.Emoji; name.Margin = new Thickness(0, 2, 0, 0);
            head.Children.Add(name);
            head.Children.Add(UI.Text(L.trf("المنطقة الزمنية: %@", city.Tz), 10.5, AZ.Muted));
            if (!s.LocationConfirmed)
            {
                var note = UI.Text(L.tr("اخترناها تلقائيًا من توقيت جهازك. لو صح اضغط تأكيد، ولو غلط اختار مدينتك من تحت."), 11.5, AZ.Gold); note.Margin = new Thickness(0, 8, 0, 0);
                head.Children.Add(note);
                var ok = new PillButton(L.tr("أيوه، دي مدينتي ✓"), true); ok.HorizontalAlignment = HorizontalAlignment.Left; ok.Margin = new Thickness(0, 8, 0, 0);
                ok.Click += () => { s.LocationConfirmed = true; Refresh(); };
                head.Children.Add(ok);
            }
            var tint = s.LocationConfirmed ? null : UI.Tint(AZ.Gold, 0.10);
            var card = UI.Card(head, 14, new Thickness(14, 12, 14, 12), tint, s.LocationConfirmed ? null : UI.Tint(AZ.Gold, 0.45)); card.Margin = new Thickness(0, 0, 0, 8);
            p.Children.Add(card);

            // 2) locate me
            var status = UI.Text("", 11, AZ.Muted); status.VerticalAlignment = VerticalAlignment.Center; status.Margin = new Thickness(8, 0, 0, 0);
            var auto = new PillButton("📍  " + L.tr("حدّد مكاني تلقائيًا"), false, AZ.Lime);
            auto.Click += () =>
            {
                status.Text = L.tr("بنحدّد مكانك…"); status.Foreground = AZ.Muted;
                CityDetect.Locate(c => ApplyCity(c), err =>
                {
                    status.Foreground = AZ.Coral;
                    status.Text = err == "denied" ? L.tr("فعّل «خدمة الموقع» من إعدادات ويندوز ← الخصوصية، أو اختار مدينتك من تحت.") : L.tr("ما قدرناش نحدّد مكانك. اختار مدينتك من تحت.");
                });
            };
            var autoRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) }; autoRow.Children.Add(auto); autoRow.Children.Add(status);
            p.Children.Add(autoRow);
            p.Children.Add(UI.Text(L.tr("الموقع بيتحدد على جهازك بس، ومش بيتبعت لأي حد."), 10.5, AZ.Muted));

            // 3) search: type a few letters of the city or the country
            p.Children.Add(W.Section(L.tr("ابحث عن مدينتك")));
            TextBox search; var sf = UI.Field(out search, "", null);
            var hint = UI.Text(L.tr("اكتب اسم المدينة أو الدولة…"), 12.5, AZ.Muted); hint.IsHitTestVisible = false; hint.Margin = new Thickness(11, 7, 11, 0); hint.VerticalAlignment = VerticalAlignment.Center;
            var sbox = new Grid(); sbox.Children.Add(sf); sbox.Children.Add(hint); sbox.Margin = new Thickness(0, 0, 0, 6); p.Children.Add(sbox);
            var results = new StackPanel(); p.Children.Add(results);
            search.TextChanged += (a, b) =>
            {
                hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                results.Children.Clear();
                if (search.Text.Trim().Length == 0) return;
                var found = Cities.Search(search.Text).Take(8).ToList();
                if (found.Count == 0) results.Children.Add(UI.Text(L.tr("مفيش مدينة بالاسم ده. جرّب اسم تاني أو اختار من القايمة تحت."), 11.5, AZ.Muted));
                foreach (var c in found)
                {
                    var cc = c; var it = new Border { Padding = new Thickness(12, 7, 12, 7), CornerRadius = new CornerRadius(UI.R), Cursor = Cursors.Hand, Background = AZ.Softer, Margin = new Thickness(0, 0, 0, 3), Child = UI.Text(cc.Display + " — " + cc.CountryDisplay, 12.5, Brushes.White) };
                    it.MouseEnter += (x, y) => it.Background = AZ.Soft; it.MouseLeave += (x, y) => it.Background = AZ.Softer;
                    it.MouseLeftButtonUp += (x, y) => ApplyCity(cc);
                    results.Children.Add(it);
                }
            };

            // 4) or choose: country, then its cities
            p.Children.Add(W.Section(L.tr("أو اختار من القايمة")));
            var countries = Cities.All.GroupBy(c => c.CountryEn).Select(g => g.First()).OrderBy(c => c.CountryEn == city.CountryEn ? 0 : 1).ThenBy(c => c.CountryDisplay, StringComparer.CurrentCulture).ToList();
            var chips = new WrapPanel();
            Action<string> fill = countryEn =>
            {
                chips.Children.Clear();
                foreach (var c in Cities.All.Where(x => x.CountryEn == countryEn))
                {
                    var cc = c; bool on = cc.Id == s.CityId;
                    var chip = new Border { Padding = new Thickness(11, 5, 11, 6), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(UI.R), Cursor = Cursors.Hand,
                        Background = on ? (Brush)AZ.AccentGradient : AZ.Soft, Child = UI.Text(cc.Display, 12, on ? AZ.Navy : Brushes.White, on, TextWrapping.NoWrap) };
                    chip.MouseLeftButtonUp += (x, y) => ApplyCity(cc);
                    chips.Children.Add(chip);
                }
            };
            var countryDd = new Dropdown(countries.Select(c => c.CountryDisplay).ToList(), 0, 220);
            countryDd.Selected += i => fill(countries[i].CountryEn);
            p.Children.Add(W.Row(L.tr("الدولة"), countryDd));
            fill(countries[0].CountryEn);
            var sv = UI.Scroll(chips); sv.MaxHeight = 190; sv.Margin = new Thickness(0, 4, 0, 0);
            p.Children.Add(sv);

            // 5) today's times for the chosen city
            var tg = new UniformGrid { Columns = 6, Margin = new Thickness(0, 8, 0, 0) };
            foreach (var pr in Prayers.All)
            {
                var n = UI.Text(pr.Arabic(), 11, AZ.Muted, false, TextWrapping.NoWrap); n.HorizontalAlignment = HorizontalAlignment.Center;
                var t = UI.Text(engine.Today.ContainsKey(pr) ? AR.Time(engine.Today[pr], engine.Tz) : "—", 13, Brushes.White, true, TextWrapping.NoWrap); t.HorizontalAlignment = HorizontalAlignment.Center;
                tg.Children.Add(UI.VStack(n, t));
            }
            p.Children.Add(W.Section(L.tr("مواعيد النهارده")));
            p.Children.Add(UI.Card(tg, 12, new Thickness(6, 8, 6, 8)));
            return p;
        }

    }
}
