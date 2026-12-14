using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace AZItqan
{
    /// <summary>One full-screen prayer window, laid out like LockView in Lock.swift. The primary one has the buttons;
    /// the others show the same arch. Everything scales down to fit whatever screen it is on.</summary>
    public sealed class LockWindow : Window
    {
        const double ArchW = 640, ArchH = 790;
        readonly LockModel model; readonly bool primary; readonly double sc; readonly Action<LockEnd> end; readonly Func<bool> adhanPlaying;
        readonly Grid mainPanel = new Grid(), sheetHost = new Grid { Visibility = Visibility.Collapsed };
        Ring ring; Border doneBtn, mute; TextBlock doneText, snoozeLink, snoozeDot, snoozeNote; Border snoozeGo; TextBlock snoozeGoText;
        StackPanel buddyHolder;

        public LockWindow(LockModel m, bool primary, double scale, Action<LockEnd> end, Func<bool> adhanPlaying)
        {
            model = m; this.primary = primary; sc = scale; this.end = end; this.adhanPlaying = adhanPlaying;
            WindowStyle = WindowStyle.None; AllowsTransparency = false; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = primary;
            WindowStartupLocation = WindowStartupLocation.Manual; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Title = "AZ Itqan";
            Background = Ink.Window; UseLayoutRounding = true; Cursor = Cursors.Arrow; Foreground = Ink.Text;
            var root = new Grid { Opacity = 0 };
            root.Children.Add(Glows());
            root.Children.Add(mainPanel);
            root.Children.Add(sheetHost);
            Content = root;
            Closing += (s, e) => { if (!allowClose) e.Cancel = true; };   // Alt+F4 can't close it
            BuildMain();
        }
        bool allowClose;
        public void FadeTo(double to, int ms, Action done = null) { UI.Fade((UIElement)Content, to, ms, done); }
        public void ForceClose() { allowClose = true; Close(); }

        // ---------------------------------------------------------------- background
        static Rectangle Radial(Color color, double radius, double centerY)
        {
            var r = new Rectangle { IsHitTestVisible = false };
            var brush = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, RadiusX = radius, RadiusY = radius };
            brush.GradientStops.Add(new GradientStop(color, 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
            r.SizeChanged += (s, e) => { brush.Center = brush.GradientOrigin = new Point(e.NewSize.Width / 2, e.NewSize.Height * centerY); };
            r.Fill = brush;
            return r;
        }

        UIElement Glows()
        {
            var g = new Grid { IsHitTestVisible = false };
            var theme = IslandTheme.Current;
            g.Children.Add(Radial(AZ.C(theme.Glow, Ink.Light ? 0.10 : 0.45), 620, 0.5));
            g.Children.Add(Radial(AZ.C(Ink.AccentHex, 0.10), 360, 0.32));
            if (model.Prayer == Prayer.Fajr)
            {
                // a darker night with the dawn rising from the bottom
                g.Children.Add(new Rectangle { Fill = AZ.B(0x000000, Ink.Light ? 0 : 0.35) });
                var dawn = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
                dawn.GradientStops.Add(new GradientStop(AZ.C(theme.Glow, 0), 0.55));
                dawn.GradientStops.Add(new GradientStop(AZ.C(theme.Glow, 0.22), 0.8));
                dawn.GradientStops.Add(new GradientStop(AZ.C(Ink.GoldHex, 0.22), 1));
                g.Children.Add(new Rectangle { Fill = dawn });
            }
            return g;
        }

        // ---------------------------------------------------------------- main
        void BuildMain()
        {
            var column = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var arch = Arch(); arch.LayoutTransform = new ScaleTransform(sc, sc); arch.HorizontalAlignment = HorizontalAlignment.Center;
            column.Children.Add(arch);
            if (primary) column.Children.Add(Actions());

            // DownOnly: never bigger than designed, but always fits (small laptops, high DPI, portrait)
            var fit = new Viewbox { Child = column, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(16, 14, 16, 4) };
            mainPanel.RowDefinitions.Add(new RowDefinition());
            mainPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainPanel.Children.Add(fit);
            var footer = Footer(); Grid.SetRow(footer, 1); mainPanel.Children.Add(footer);

            if (primary && model.IsTest)
                mainPanel.Children.Add(UI.Round(new Border { Background = AZ.Gold, Padding = new Thickness(12, 5, 12, 6), Margin = new Thickness(28),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = UI.Semi(L.tr("تجربة · مش هتتسجل"), 12, AZ.Navy) }));
            if (primary && adhanPlaying != null && adhanPlaying())
            {
                mute = Capsule("🔇  " + L.tr("اسكت الأذان"), 12, Ink.Text, Ink.Wash(0.10), Ink.Wash(0.18), new Thickness(14, 7, 14, 8));
                ((TextBlock)mute.Child).FontFamily = AZ.Emoji;
                mute.HorizontalAlignment = HorizontalAlignment.Right; mute.VerticalAlignment = VerticalAlignment.Top; mute.Margin = new Thickness(28);
                mute.MouseLeftButtonUp += (s, e) => { AdhanPlayer.Stop(); mute.Visibility = Visibility.Collapsed; };
                mainPanel.Children.Add(mute);
            }
        }

        static Geometry MihrabArch(double w, double h)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double shoulder = w * 0.62, control = w * 0.12;
                c.BeginFigure(new Point(0, h), true, false);
                c.LineTo(new Point(0, shoulder), true, true);
                c.QuadraticBezierTo(new Point(0, control), new Point(w / 2, 0), true, true);
                c.QuadraticBezierTo(new Point(w, control), new Point(w, shoulder), true, true);
                c.LineTo(new Point(w, h), true, true);
            }
            g.Freeze(); return g;
        }

        FrameworkElement Arch()
        {
            var grid = new Grid { Width = ArchW, Height = ArchH };
            var fill = new LinearGradientBrush(Ink.WashC(0.06), Ink.WashC(0.015), 90);
            var stroke = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            stroke.GradientStops.Add(new GradientStop(AZ.C(Ink.AccentHex, 0.8), 0));
            stroke.GradientStops.Add(new GradientStop(AZ.C(0x5968F3, 0.6), 0.5));
            stroke.GradientStops.Add(new GradientStop(AZ.C(AZ.RoyalHex, 0.25), 1));
            var mask = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
            mask.GradientStops.Add(new GradientStop(Colors.Black, 0));
            mask.GradientStops.Add(new GradientStop(Colors.Black, 0.72));
            mask.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            grid.Children.Add(new System.Windows.Shapes.Path { Data = MihrabArch(ArchW, ArchH), Fill = fill, Stroke = stroke, StrokeThickness = 1.4, OpacityMask = mask, IsHitTestVisible = false });

            var col = new StackPanel { Margin = new Thickness(44, 84, 44, 0) };
            Action<UIElement, double> add = (el, top) => { var f = (FrameworkElement)el; f.Margin = new Thickness(f.Margin.Left, top, f.Margin.Right, f.Margin.Bottom); col.Children.Add(el); };

            var moon = new Grid { Width = 54, Height = 54, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            moon.Children.Add(new Ellipse { Fill = AZ.B(Ink.AccentHex, 0.12) });
            moon.Children.Add(new System.Windows.Shapes.Path { Fill = AZ.AccentGradient, Width = 22, Height = 22, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Data = Geometry.Parse("M12,2 C6.5,2 2,6.5 2,12 C2,17.5 6.5,22 12,22 C16.5,22 20.3,19 21.6,15 C20.4,15.6 19,16 17.5,16 C12.3,16 8,11.7 8,6.5 C8,4.9 8.4,3.4 9.1,2.1 Z") });
            add(moon, 0);
            add(Center(model.Note ?? L.tr("حان الآن موعد صلاة"), 17, model.Note == null ? AZ.Muted : AZ.Gold, FontWeights.Medium), 10);

            var name = Center(model.Prayer.Arabic(model.Friday), 86, new LinearGradientBrush(Colors.White, AZ.C(Ink.AccentHex), 90), FontWeights.Normal, AZ.Quran);
            name.Effect = new DropShadowEffect { Color = AZ.C(Ink.AccentHex), ShadowDepth = 0, BlurRadius = 30, Opacity = 0.3 };
            name.LineHeight = 124; name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            add(name, 0);
            add(Center(AR.Time(model.AdhanTime, model.TimeZone, true), 14, AZ.Muted, FontWeights.Medium), 4);
            add(Ornament(), 12);
            add(Center(model.Headline, 18, AZ.Lime, FontWeights.SemiBold), 12);
            var message = Center(model.Message.Text, 28, Ink.Text, FontWeights.Normal, AZ.Quran);
            message.MaxWidth = 520;
            add(message, 8);
            if (model.Message.Source != null) add(Center(model.Message.Source, 13, AZ.Muted, FontWeights.Normal), 6);
            if (model.Prayer == Prayer.Fajr) add(FajrSteps(), 12);
            ring = new Ring { HorizontalAlignment = HorizontalAlignment.Center };
            add(ring, 18);
            add(TipCard(), 16);
            grid.Children.Add(col);
            return grid;
        }

        static TextBlock Center(string s, double size, Brush fg, FontWeight weight, FontFamily font = null)
        {
            var t = UI.Text(s, size, fg, false, TextWrapping.Wrap, font); t.FontWeight = weight;
            t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; return t;
        }

        static UIElement Ornament()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            row.Children.Add(new Rectangle { Width = 90, Height = 1, Fill = new LinearGradientBrush(AZ.C(Ink.GoldHex, 0), AZ.C(Ink.GoldHex, 0.7), 0), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,6.4 L20,0 L20,0 L0,12 Z"), Width = 20, Height = 12, Fill = AZ.Gold, Margin = new Thickness(10, 0, 10, 0) });
            row.Children.Add(new Rectangle { Width = 90, Height = 1, Fill = new LinearGradientBrush(AZ.C(Ink.GoldHex, 0.7), AZ.C(Ink.GoldHex, 0), 0), VerticalAlignment = VerticalAlignment.Center });
            return row;
        }

        FrameworkElement TipCard()
        {
            var tips = AZItqan.Content.GuideTips; var tip = tips[model.TipIndex % tips.Count];
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(new PrayerFigure(PrayerFigure.Motions[model.TipIndex % PrayerFigure.Motions.Length]) { Width = 74, Height = 70, VerticalAlignment = VerticalAlignment.Center });
            var title = UI.Text(tip.Title, 11.5, AZ.Gold, true);
            var body = UI.Semi(tip.Tip, 13); body.Margin = new Thickness(0, 2, 0, 0);
            var source = UI.Text(tip.Source, 9.5, AZ.Muted); source.Margin = new Thickness(0, 2, 0, 0);
            var texts = UI.VStack(title, body, source); texts.Margin = new Thickness(10, 0, 0, 0); texts.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(texts, 1); grid.Children.Add(texts);
            return new Border { Child = grid, Width = 340, Padding = new Thickness(12, 8, 12, 8), CornerRadius = new CornerRadius(UI.R), Background = Ink.Wash(0.05),
                BorderBrush = AZ.B(0x3BC79A, 0.4), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center };
        }

        /// <summary>Fajr only: footsteps walking across to a glowing mihrab (same timing as the Mac).</summary>
        static FrameworkElement FajrSteps()
        {
            const int count = 14; const double step = 0.26, rest = 2.4, w = 420, h = 46, edge = 22;
            double cycle = count * step + rest;
            var canvas = new Canvas { Width = w, Height = h, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight, IsHitTestVisible = false };
            double mihrabX = Lang.En ? w - edge : edge, startX = Lang.En ? 6 : w - 6;
            for (int i = 0; i < count; i++)
            {
                var foot = new Border { Width = 16, Height = 9, CornerRadius = new CornerRadius(4.5), Background = AZ.Lime, Opacity = 0 };
                Canvas.SetLeft(foot, startX + (mihrabX - startX) * i / count * 0.85 - 8);
                Canvas.SetTop(foot, h / 2 + (i % 2 == 0 ? -6 : 8) - 4.5);
                var a = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(cycle), BeginTime = TimeSpan.FromSeconds(i * step) };
                a.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                a.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.25))));
                a.KeyFrames.Add(new LinearDoubleKeyFrame(0.38, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.6))));
                a.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.8))));
                Timeline.SetDesiredFrameRate(a, 30);
                foot.Loaded += (s, e) => foot.BeginAnimation(OpacityProperty, a);
                canvas.Children.Add(foot);
            }
            var mihrab = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,34 L0,15.3 Q0,1.7 13,0 Q26,1.7 26,15.3 L26,34"), Stroke = AZ.Gold, StrokeThickness = 1.6,
                Effect = new DropShadowEffect { Color = AZ.C(Ink.GoldHex), ShadowDepth = 0, BlurRadius = 10, Opacity = 0.8 } };
            Canvas.SetLeft(mihrab, mihrabX - 13); Canvas.SetTop(mihrab, h / 2 - 17); canvas.Children.Add(mihrab);
            return canvas;
        }

        static Border Capsule(string label, double size, Brush fg, Brush bg, Brush stroke, Thickness pad)
        {
            return UI.Round(new Border { Padding = pad, Background = bg, BorderBrush = stroke, BorderThickness = new Thickness(stroke == null ? 0 : 0.8),
                Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center, Child = UI.Text(label, size, fg, true, TextWrapping.NoWrap) });
        }

        static TextBlock Link(string s, double size, Brush fg)
        {
            var t = UI.Text(s, size, fg, false, TextWrapping.NoWrap); t.TextDecorations = TextDecorations.Underline; t.Cursor = Cursors.Hand;
            t.VerticalAlignment = VerticalAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; return t;
        }

        FrameworkElement Actions()
        {
            var col = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            doneBtn = Capsule("", 15, AZ.Navy, AZ.AccentGradient, null, new Thickness(24, 10, 24, 12));
            doneText = (TextBlock)doneBtn.Child;
            doneBtn.MouseLeftButtonUp += (s, e) => { if ((DateTime.UtcNow - model.ShownAt).TotalSeconds >= model.DoneAfter) OpenProof(); };
            col.Children.Add(doneBtn);

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
            var faded = AZ.B(AZ.MutedHex, 0.85);
            snoozeLink = Link(L.tr("محتاج تأجّل؟"), 12, faded);
            snoozeLink.MouseLeftButtonUp += (s, e) => { if (model.CanSnooze(DateTime.UtcNow)) OpenSnooze(); };
            snoozeDot = UI.Text("·", 12, faded, false, TextWrapping.NoWrap); snoozeDot.Margin = new Thickness(16, 0, 16, 0); snoozeDot.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(snoozeLink); row.Children.Add(snoozeDot);
            if (model.AllowEmergency)
                row.Children.Add(new HoldButton(model.EmergencyHold > 2 ? L.trf("طوارئ حقيقية (اضغط %@ ثواني)", AR.Num((int)model.EmergencyHold)) : L.tr("طوارئ حقيقية (اضغط مطوّل)"),
                    L.tr("استمر…"), model.EmergencyHold, false, AZ.B(Ink.Deepen(0xFFB4A6)), () => end(LockEnd.Emergency)));
            col.Children.Add(row);

            snoozeNote = Center("", 11, AZ.B(AZ.MutedHex, 0.6), FontWeights.Normal); snoozeNote.Margin = new Thickness(0, 12, 0, 0);
            col.Children.Add(snoozeNote);

            if (Buddy.Enabled)
            {
                var pill = Capsule("👥  " + (Buddy.Name.Length == 0 ? L.tr("صلّي مع صاحبك") : L.trf("صلّي مع %@", Buddy.Name)), 12, Ink.Text,
                    AZ.B(0x5968F3, 0.2), AZ.B(0x7FA8FF, 0.5), new Thickness(14, 5, 14, 6));
                ((TextBlock)pill.Child).FontFamily = AZ.Emoji; pill.Margin = new Thickness(0, 14, 0, 0);
                buddyHolder = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                pill.MouseLeftButtonUp += (s, e) => { pill.Visibility = Visibility.Collapsed; ShowBuddy(); };
                col.Children.Add(pill); col.Children.Add(buddyHolder);
            }
            return col;
        }

        void ShowBuddy()
        {
            snoozeNote.Visibility = Visibility.Collapsed;   // make room for the QR card
            var text = Buddy.Message(model.Prayer, model.Friday);
            buddyHolder.Children.Add(new QrView(Buddy.WebUrl(text), 130) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 6) });
            buddyHolder.Children.Add(Center(Buddy.Phone.Length == 0 ? L.tr("امسح الكود بموبايلك واختار صاحبك") : L.tr("امسح الكود بموبايلك لتبعت الدعوة"), 11, AZ.Muted, FontWeights.Normal));
        }

        FrameworkElement Footer()
        {
            var grid = new Grid { Margin = new Thickness(40, 4, 40, 18) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            if (primary) grid.Children.Add(new Image { Source = AppIcon.Wpf, Width = 32, Height = 32, FlowDirection = FlowDirection.LeftToRight,VerticalAlignment = VerticalAlignment.Center });
            var flag = Pages.PalestineFlag(); flag.LayoutTransform = new ScaleTransform(30.0 / 18, 20.0 / 12); flag.VerticalAlignment = VerticalAlignment.Center;
            var title = UI.Semi(L.tr("لا تنسَ فلسطين في سجودك"), 12);
            var line = UI.Text(model.Palestine.Text, 12, AZ.Muted, false, TextWrapping.NoWrap); line.Margin = new Thickness(0, 2, 0, 0); line.MaxWidth = 520;
            var texts = UI.VStack(title, line); texts.Margin = new Thickness(10, 0, 0, 0);
            var card = new Border { Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { flag, texts } }, Padding = new Thickness(14, 8, 14, 9), CornerRadius = new CornerRadius(UI.R),
                Background = Ink.Wash(0.06), BorderBrush = Ink.Wash(0.10), BorderThickness = new Thickness(0.6), HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetColumn(card, 1); grid.Children.Add(card);
            return grid;
        }

        // ---------------------------------------------------------------- sheets (snooze / proof)
        void ShowSheet(StackPanel content)
        {
            var card = new Border { Child = content, Width = 600, Padding = new Thickness(34), CornerRadius = new CornerRadius(UI.R), Background = Ink.Light ? AZ.B(0xFFFFFF, 0.97) : AZ.B(IslandTheme.Current.Id == "az" ? AZ.NightHex : IslandTheme.Current.Mid, 0.94),
                BorderBrush = Ink.Wash(0.12), BorderThickness = new Thickness(0.8) };
            var fit = new Viewbox { Child = card, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(16) };
            var zoom = new ScaleTransform(1, 1); fit.RenderTransform = zoom; fit.RenderTransformOrigin = new Point(0.5, 0.5);
            sheetHost.Children.Clear();
            sheetHost.Children.Add(new Rectangle { Fill = AZ.B(0x000000, 0.45) });
            sheetHost.Children.Add(fit);
            mainPanel.Effect = new BlurEffect { Radius = 8 }; mainPanel.IsHitTestVisible = false;
            sheetHost.Visibility = Visibility.Visible; sheetHost.Opacity = 0; UI.Fade(sheetHost, 1, 260);
            var spring = new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(300)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, spring); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, spring);
        }

        public void Back()
        {
            model.Stage = LockStage.Main; mainPanel.Effect = null; mainPanel.IsHitTestVisible = true; snoozeGo = null;
            sheetHost.Visibility = Visibility.Collapsed; sheetHost.Children.Clear();
        }

        static TextBlock Spaced(string s, double size, Brush fg, double top, FontWeight? weight = null, FontFamily font = null)
        { var t = Center(s, size, fg, weight ?? FontWeights.Normal, font); t.Margin = new Thickness(0, top, 0, 0); return t; }

        void OpenSnooze()
        {
            model.SnoozeLine = SnoozeMotivation.Rot.Pick(SnoozeMotivation.Lines); model.SnoozeHadith = SnoozeMotivation.HadithRot.Pick(SnoozeMotivation.Hadith);
            model.SnoozeUnlockAt = DateTime.UtcNow.AddSeconds(8);
            model.Stage = LockStage.Snooze;
            var col = new StackPanel();
            col.Children.Add(Spaced("⏳", 26, AZ.Lime, 0, null, AZ.Emoji));
            col.Children.Add(Spaced(L.tr("مفيش حاجة أهم من الصلاة دلوقتي"), 22, Ink.Text, 14, FontWeights.Bold));
            col.Children.Add(Spaced(model.SnoozeLine.Text, 15, AZ.Muted, 16));
            if (model.SnoozeLine.Source != null) col.Children.Add(Spaced(model.SnoozeLine.Source, 15, AZ.Muted, 4));
            col.Children.Add(Spaced(model.SnoozeHadith.Text, 22, Ink.Wash(0.92), 20, null, AZ.Quran));
            if (model.SnoozeHadith.Source != null) col.Children.Add(Spaced(model.SnoozeHadith.Source, 11, AZ.Muted, 2));
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 24, 0, 0) };
            var go = Capsule(L.tr("هقوم أصلّي"), 15, AZ.Navy, AZ.AccentGradient, null, new Thickness(24, 10, 24, 12));
            go.MouseLeftButtonUp += (s, e) => Back(); row.Children.Add(go);
            snoozeGo = Capsule("", 13, AZ.Muted, Ink.Wash(0.06), Ink.Wash(0.14), new Thickness(18, 9, 18, 10));
            snoozeGo.Margin = new Thickness(12, 0, 0, 0); snoozeGoText = (TextBlock)snoozeGo.Child;
            snoozeGo.MouseLeftButtonUp += (s, e) => { if (DateTime.UtcNow >= model.SnoozeUnlockAt) end(LockEnd.Snoozed); };
            row.Children.Add(snoozeGo);
            col.Children.Add(row);
            col.Children.Add(Spaced(model.SnoozesLeft <= 1 ? L.tr("ده التأجيل الوحيد في الصلاة دي") : L.trf("باقي %@ تأجيل في الصلاة دي", AR.Num(model.SnoozesLeft)), 11, AZ.B(AZ.MutedHex, 0.7), 16));
            ShowSheet(col);
            Tick();
        }

        public void OpenProof()
        {
            int n = Kv.Open("state").Int("reflect.next"); Kv.Open("state").Set("reflect.next", n + 1);
            model.Reflect = (Reflect)(n % 3); model.ReflectSurahs = new List<string>(); model.ReflectText = "";
            model.Stage = LockStage.Proof;

            var col = new StackPanel();
            col.Children.Add(Spaced(L.trf("الحمد لله… صلّيت %@", model.Prayer.Arabic(model.Friday)), 36, Ink.Text, 0, null, AZ.Quran));
            col.Children.Add(Spaced(model.ProofDua.Text, 22, AZ.Gold, 12, null, AZ.Quran));
            if (model.ProofDua.Source != null) col.Children.Add(Spaced(model.ProofDua.Source, 11, AZ.Muted, 3));
            col.Children.Add(ReflectCard());
            var hold = new HoldButton(L.trf("اضغط ٣ ثواني: «%@»", model.Pledge), L.tr("تقبّل الله…"), 3, true, AZ.Lime, () => { model.SaveReflection(); end(LockEnd.Prayed); });
            hold.HorizontalAlignment = HorizontalAlignment.Center; hold.Margin = new Thickness(0, 16, 0, 0);
            col.Children.Add(hold);

            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
            foreach (var p in Prayers.Fard)
            {
                var d = new StackPanel { Margin = new Thickness(6, 0, 6, 0) };
                d.Children.Add(new Ellipse { Width = 12, Height = 12, Fill = model.TodayDone.Contains(p) ? AZ.Lime : Ink.Wash(0.12),
                    Stroke = p == model.Prayer ? AZ.Lime : Brushes.Transparent, StrokeThickness = 1.2, HorizontalAlignment = HorizontalAlignment.Center });
                d.Children.Add(Spaced(p.Arabic(), 10.5, AZ.Muted, 4));
                dots.Children.Add(d);
            }
            col.Children.Add(dots);
            col.Children.Add(Spaced(model.Streak > 0 ? L.trf("%@ أيام متتالية ما فاتتكش صلاة — الحمد لله", AR.Num(model.Streak)) : L.tr("ابدأ سلسلتك النهارده… خمس صلوات في وقتها"), 12.5, AZ.Lime, 14, FontWeights.SemiBold));
            col.Children.Add(Spaced(L.tr("السجل ده على جهازك بس، ومحدش بيشوفه غيرك"), 10.5, AZ.B(AZ.MutedHex, 0.7), 12));
            var back = Link(L.tr("لسه هصلّي"), 12, AZ.Muted); back.Margin = new Thickness(0, 12, 0, 0);
            back.MouseLeftButtonUp += (s, e) => Back(); col.Children.Add(back);
            ShowSheet(col);
        }

        FrameworkElement ReflectCard()
        {
            string q = model.Reflect == Reflect.Read ? L.tr("قريت بإيه في الصلاة دي؟") : model.Reflect == Reflect.Ayah ? L.tr("في آية لمستك في الصلاة دي؟") : L.tr("دعيت بإيه في الصلاة دي؟");
            string hint = model.Reflect == Reflect.Read ? L.tr("أو اكتب سورة / آيات تانية…") : model.Reflect == Reflect.Ayah ? L.tr("اكتب الآية أو معناها…") : L.tr("اكتب دعوتك…");
            var box = new StackPanel();
            var head = new Grid();
            head.Children.Add(UI.Semi(q, 13.5, AZ.Lime));
            var optional = UI.Text(L.tr("اختياري · بيتحفظ في يومياتك"), 10.5, AZ.Muted); optional.HorizontalAlignment = HorizontalAlignment.Right; optional.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(optional); box.Children.Add(head);
            if (model.Reflect == Reflect.Read)
            {
                var chips = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
                foreach (var surah in AZItqan.Content.SurahChips)
                {
                    string name = surah;
                    var chip = Capsule(AZItqan.Content.SurahDisplay(name), 11.5, Ink.Text, Ink.Wash(0.07), null, new Thickness(10, 4, 10, 5));
                    chip.Margin = new Thickness(0, 0, 6, 6);
                    chip.MouseLeftButtonUp += (s, e) =>
                    {
                        if (!model.ReflectSurahs.Remove(name)) model.ReflectSurahs.Add(name);
                        bool on = model.ReflectSurahs.Contains(name);
                        chip.Background = on ? AZ.AccentGradient : Ink.Wash(0.07); ((TextBlock)chip.Child).Foreground = on ? AZ.Navy : Ink.Text;
                    };
                    chips.Children.Add(chip);
                }
                box.Children.Add(chips);
            }
            TextBox tb; var field = UI.Field(out tb, "", null, double.NaN); field.Margin = new Thickness(0, 9, 0, 0);
            var placeholder = UI.Text(hint, 13, AZ.Muted); placeholder.IsHitTestVisible = false; placeholder.Margin = new Thickness(12, 0, 12, 0); placeholder.VerticalAlignment = VerticalAlignment.Center;
            tb.TextChanged += (s, e) => { model.ReflectText = tb.Text; placeholder.Visibility = tb.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            var input = new Grid(); input.Children.Add(field); placeholder.Margin = new Thickness(12, 9, 12, 0); input.Children.Add(placeholder);
            box.Children.Add(input);
            return new Border { Child = box, Margin = new Thickness(0, 16, 0, 0), Padding = new Thickness(14), CornerRadius = new CornerRadius(UI.R),
                Background = Ink.Wash(0.05), BorderBrush = AZ.Line, BorderThickness = new Thickness(0.6) };
        }

        // ---------------------------------------------------------------- per-second refresh
        public void Tick()
        {
            if (ring == null) return;
            var now = DateTime.UtcNow; double wait = model.ShownAt.AddSeconds(model.DoneAfter).Subtract(now).TotalSeconds;
            double total = Math.Max(1, model.DoneAfter);
            ring.Progress = Math.Max(0, wait) / total;   // drains, like the Mac
            ring.Center = wait > 0 ? AR.Clock(wait) : "✓";
            ring.Caption = wait > 0 ? L.tr("قوم اتوضّى") : L.tr("صلّيت؟ أكّد تحت");
            ring.InvalidateVisual();
            if (!primary) return;
            doneText.Text = wait > 0 ? L.trf("صلّيت (متاح بعد %@)", AR.Clock(wait)) : L.tr("صلّيت، الحمد لله");
            doneText.Foreground = wait > 0 && Ink.Light ? Ink.Text : AZ.Navy;
            doneBtn.Background = wait > 0 ? Ink.Wash(0.3) : AZ.AccentGradient;
            bool canSnooze = model.CanSnooze(now);
            snoozeLink.Visibility = canSnooze ? Visibility.Visible : Visibility.Collapsed;
            snoozeDot.Visibility = canSnooze && model.AllowEmergency ? Visibility.Visible : Visibility.Collapsed;
            snoozeNote.Text = canSnooze ? L.trf("التأجيل مرة واحدة بس، ولحد %@ دقايق", AR.Num(model.SnoozeMinutes)) : L.tr("مفيش تأجيل… قوم صلّي دلوقتي");
            if (snoozeGo != null && model.Stage == LockStage.Snooze)
            {
                double w = model.SnoozeUnlockAt.Subtract(now).TotalSeconds;
                snoozeGoText.Text = w > 0 ? L.trf("أأجّل %@ دقايق (استنى %@)", AR.Num(model.SnoozeMinutes), AR.Num((int)Math.Ceiling(w))) : L.trf("أأجّل %@ دقايق", AR.Num(model.SnoozeMinutes));
                snoozeGo.Opacity = w > 0 ? 0.5 : 1;
            }
        }
    }
}
