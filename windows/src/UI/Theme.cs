using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AZItqan
{
    /// <summary>AZ brand palette, fonts and small UI factories (the whole UI is built in code: no XAML compile step needed).</summary>
    public static class AZ
    {
        public static Color C(uint hex, double alpha = 1) { return Color.FromArgb((byte)(alpha * 255), (byte)(hex >> 16), (byte)(hex >> 8), (byte)hex); }
        public static SolidColorBrush B(uint hex, double alpha = 1) { var b = new SolidColorBrush(C(hex, alpha)); b.Freeze(); return b; }

        public const uint NightHex = 0x050B24, NavyHex = 0x061230, InkHex = 0x0D1A45, IndigoHex = 0x24308A, RoyalHex = 0x004ACC, LimeHex = 0xD4FF24, GoldHex = 0xE9C46A, MutedHex = 0xA9B5D6, CoralHex = 0xFF8A7A;
        // fixed brand colours
        public static readonly Brush Night = B(NightHex), InkBrush = B(InkHex), Indigo = B(IndigoHex), Royal = B(RoyalHex), Coral = B(CoralHex), Black = Brushes.Black, Green = B(0x4ADE80);
        // the same colours that never change with the theme (the closed island is always black)
        public static readonly Brush LimeF = B(LimeHex), GoldF = B(GoldHex), MutedF = B(MutedHex), NavyF = B(NavyHex), WhiteF = Brushes.White;
        // themed: these follow the island colour chosen in Settings (dark themes = the AZ values)
        public static Brush Lime { get { return Ink.Accent; } }
        public static Brush Navy { get { return Ink.OnAccent; } }
        public static Brush Gold { get { return Ink.Gold; } }
        public static Brush Muted { get { return Ink.Muted; } }
        public static Brush Blue { get { return Ink.Sky; } }
        public static Brush Line { get { return Ink.Line; } }
        public static Brush Soft { get { return Ink.Wash(0.07); } }
        public static Brush Softer { get { return Ink.Wash(0.04); } }
        public static readonly FontFamily Ui = new FontFamily("Segoe UI, Tahoma, Arial");
        public static readonly FontFamily Emoji = new FontFamily("Segoe UI, Segoe UI Emoji, Segoe UI Symbol");
        static FontFamily quran;
        public static FontFamily Quran
        {
            get
            {
                if (quran != null) return quran;
                try
                {
                    string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts");
                    quran = new FontFamily(new Uri(dir.TrimEnd('\\', '/') + "/", UriKind.Absolute), "./#Amiri Quran, Segoe UI");
                }
                catch { quran = new FontFamily("Segoe UI"); }
                return quran;
            }
        }

        public static LinearGradientBrush Vertical(params uint[] stops)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
            for (int i = 0; i < stops.Length; i++) g.GradientStops.Add(new GradientStop(C(stops[i]), i / (double)Math.Max(1, stops.Length - 1)));
            g.Freeze(); return g;
        }
        public static LinearGradientBrush DeepGradient { get { return Ink.Window; } }
        public static LinearGradientBrush AccentGradient { get { return Ink.AccentGradient; } }
        public static LinearGradientBrush CardGradient { get { return Ink.Card; } }
        /// <summary>Lime → gold → coral as the fuel empties.</summary>
        public static Brush FuelBrush(double fuel) { return fuel > 0.5 ? Lime : fuel > 0.2 ? Gold : Coral; }
    }

    /// <summary>Factories for the few widgets we use. Everything inherits FlowDirection from its window.</summary>
    public static class UI
    {
        public static TextBlock Text(string s, double size = 13, Brush fg = null, bool bold = false, TextWrapping wrap = TextWrapping.Wrap, FontFamily font = null)
        {
            return new TextBlock { Text = s, FontSize = size, Foreground = fg ?? Ink.Text, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                TextWrapping = wrap, FontFamily = font ?? AZ.Ui, TextTrimming = wrap == TextWrapping.NoWrap ? TextTrimming.CharacterEllipsis : TextTrimming.None };
        }
        public static TextBlock Semi(string s, double size = 13, Brush fg = null)
        { var t = Text(s, size, fg); t.FontWeight = FontWeights.SemiBold; return t; }

        public static Border Card(UIElement child, double radius = 14, Thickness? pad = null, Brush bg = null, Brush stroke = null)
        {
            return new Border { Child = child, CornerRadius = new CornerRadius(radius), Padding = pad ?? new Thickness(12), Background = bg ?? AZ.CardGradient,
                BorderBrush = stroke ?? AZ.Line, BorderThickness = new Thickness(0.8) };
        }

        public static Brush Tint(Brush b, double alpha)
        {
            var s = b as SolidColorBrush; if (s == null) return b;
            var c = s.Color; var n = new SolidColorBrush(Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B)); n.Freeze(); return n;
        }

        /// <summary>The one corner radius used by every button, chip, field and card.</summary>
        public const double R = 8;
        public static Border Round(Border b) { b.CornerRadius = new CornerRadius(R); return b; }

        public static StackPanel VStack(params UIElement[] kids)
        { var p = new StackPanel(); foreach (var k in kids) p.Children.Add(k); return p; }
        public static StackPanel HStack(params UIElement[] kids)
        { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var k in kids) p.Children.Add(k); return p; }

        public static ScrollViewer Scroll(UIElement content)
        {
            var sv = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            ThemeStyles.Apply(sv);
            return sv;
        }

        public static Border Bar(double progress, Brush fill, double height = 5)
        {
            var track = new Border { Height = height, CornerRadius = new CornerRadius(height / 2), Background = AZ.Soft };
            var g = new Grid(); g.Children.Add(track);
            var f = new Border { Height = height, CornerRadius = new CornerRadius(height / 2), Background = fill, HorizontalAlignment = HorizontalAlignment.Left };
            // width is proportional: use a star grid
            var grid = new Grid { Height = height };
            double p = Math.Max(0.02, Math.Min(1, progress));
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(p, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - p + 0.0001, GridUnitType.Star) });
            grid.Children.Add(track); Grid.SetColumnSpan(track, 2);
            var fill2 = new Border { CornerRadius = new CornerRadius(height / 2), Background = fill };
            grid.Children.Add(fill2);
            return new Border { Child = grid, Height = height };
        }

        public static void Fade(UIElement e, double to, int ms = 180, Action done = null)
        {
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            if (done != null) a.Completed += (s, ev) => done();
            e.BeginAnimation(UIElement.OpacityProperty, a);
        }
        public static void Slide(FrameworkElement e, double fromX, int ms = 260)
        {
            var tt = e.RenderTransform as TranslateTransform;
            if (tt == null || tt.IsFrozen) { tt = new TranslateTransform(); e.RenderTransform = tt; }
            tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(fromX, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        public static Window DarkWindow(string title, double w, double h, bool resizable = false)
        {
            w = Math.Min(w, SystemParameters.WorkArea.Width - 16); h = Math.Min(h, SystemParameters.WorkArea.Height - 16);
            var win = new Window
            {
                Title = title, Width = w, Height = h, Background = AZ.DeepGradient, FlowDirection = Lang.Dir, FontFamily = AZ.Ui,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = resizable ? ResizeMode.CanResize : ResizeMode.CanMinimize,
                UseLayoutRounding = true, SnapsToDevicePixels = true, Icon = AppIcon.Wpf
            };
            TextOptions.SetTextFormattingMode(win, TextFormattingMode.Display);
            win.SourceInitialized += (s, e) => Native.DarkTitleBar(win);
            return win;
        }

        /// <summary>A dark single-line field (RTL-aware) in a rounded box.</summary>
        public static Border Field(out TextBox box, string text, string hint = null, double width = double.NaN, bool numeric = false)
        {
            var tb = new TextBox
            {
                Text = text ?? "", Background = Brushes.Transparent, Foreground = Ink.Text, CaretBrush = AZ.Lime, BorderThickness = new Thickness(0),
                FontSize = 13, FontFamily = AZ.Ui, FlowDirection = Lang.Dir, VerticalContentAlignment = VerticalAlignment.Center, SelectionBrush = AZ.Lime,
                Padding = new Thickness(0), MinWidth = 40
            };
            if (numeric) tb.FlowDirection = FlowDirection.LeftToRight;
            if (!double.IsNaN(width)) tb.Width = width;
            box = tb;
            var b = new Border { Child = tb, CornerRadius = new CornerRadius(UI.R), Background = B(0.09), Padding = new Thickness(9, 5, 9, 5), BorderBrush = AZ.Line, BorderThickness = new Thickness(0.8) };
            tb.GotKeyboardFocus += (s, e) => b.BorderBrush = AZ.Lime;
            tb.LostKeyboardFocus += (s, e) => b.BorderBrush = AZ.Line;
            if (hint != null) tb.ToolTip = hint;
            return b;
        }
        static Brush B(double a) { return AZ.B(0xFFFFFF, a); }

        public static double ParseNum(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            var sb = new System.Text.StringBuilder();
            foreach (char c in s)
            {
                if (c >= '٠' && c <= '٩') sb.Append((char)('0' + (c - '٠')));
                else if (c >= '۰' && c <= '۹') sb.Append((char)('0' + (c - '۰')));
                else if (c == '٫' || c == ',') sb.Append('.');
                else if (c == '٬') { }
                else sb.Append(c);
            }
            double r; return double.TryParse(sb.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r) ? r : 0;
        }
    }

    public static class AppIcon
    {
        static System.Windows.Media.Imaging.BitmapFrame wpf;
        public static ImageSource Wpf
        {
            get
            {
                if (wpf != null) return wpf;
                try { using (var s = Res.Stream("icon.ico")) { var dec = System.Windows.Media.Imaging.BitmapDecoder.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad); wpf = dec.Frames.OrderByDescending(f => f.PixelWidth).First(); wpf.Freeze(); } } catch { }
                return wpf;
            }
        }
        public static System.Drawing.Icon Tray()
        {
            try { using (var s = Res.Stream("icon.ico")) return new System.Drawing.Icon(s, 32, 32); } catch { return System.Drawing.SystemIcons.Application; }
        }
    }

    /// <summary>Runtime-parsed styles (thin dark scrollbars). Falls back to defaults if parsing fails.</summary>
    public static class ThemeStyles
    {
        static Style bar;
        const string Xaml = @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
  <Setter Property='Width' Value='4'/><Setter Property='MinWidth' Value='4'/><Setter Property='Background' Value='Transparent'/>
  <Setter Property='Template'><Setter.Value>
    <ControlTemplate TargetType='ScrollBar'>
      <Grid Background='Transparent'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Background='#44FFFFFF' Margin='1,0'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track>
      </Grid>
    </ControlTemplate>
  </Setter.Value></Setter>
</Style>";
        public static void Apply(ScrollViewer sv)
        {
            try
            {
                if (bar == null) bar = (Style)XamlReader.Parse(Xaml);
                sv.Resources.Add(typeof(ScrollBar), bar);
            }
            catch { }
        }
    }

    /// <summary>Rounded clickable pill (no Button chrome).</summary>
    public class PillButton : Border
    {
        readonly TextBlock label; readonly bool primary; readonly Brush tint;
        public event Action Click;
        public PillButton(string text, bool primary = false, Brush tint = null, double size = 11.5)
        {
            this.primary = primary; this.tint = tint ?? AZ.Lime;
            label = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.Bold, FontFamily = AZ.Ui, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
            Child = label; Padding = new Thickness(13, 6, 13, 6); UI.Round(this); Cursor = Cursors.Hand; Margin = new Thickness(3, 0, 3, 0);
            BorderThickness = new Thickness(0.8);
            Restyle(false);
            MouseEnter += (s, e) => Restyle(true); MouseLeave += (s, e) => Restyle(false);
            MouseLeftButtonUp += (s, e) => { if (IsEnabled) { var c = Click; if (c != null) c(); } };
        }
        public string Label { get { return label.Text; } set { label.Text = value; } }
        void Restyle(bool hover)
        {
            if (!IsEnabled) { Background = AZ.Soft; label.Foreground = AZ.Muted; BorderBrush = AZ.Line; Opacity = 0.6; return; }
            Opacity = 1;
            if (primary) { Background = hover ? AZ.B(0xE6FF6A) : AZ.AccentGradient; label.Foreground = AZ.Navy; BorderBrush = Brushes.Transparent; }
            else { Background = hover ? UI.Tint(tint, 0.22) : UI.Tint(tint, 0.12); label.Foreground = tint; BorderBrush = UI.Tint(tint, 0.35); }
        }
        public void Refresh() { Restyle(false); }
        public bool Enabled { get { return IsEnabled; } set { IsEnabled = value; Restyle(false); } }
    }

    /// <summary>Dark drop-down (a pill that opens a popup list).</summary>
    public class Dropdown : Border
    {
        readonly TextBlock label = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ink.Text, FontFamily = AZ.Ui, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly System.Windows.Controls.Primitives.Popup popup = new System.Windows.Controls.Primitives.Popup { StaysOpen = false, AllowsTransparency = true, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        public event Action<int> Selected;
        /// <summary>How many drop-downs are open right now (the island stays open while one is).</summary>
        public static int OpenCount; public static event Action AnyClosed;
        public Dropdown(IList<string> items, int selected, double minWidth = 90)
        {
            Cursor = Cursors.Hand; Padding = new Thickness(10, 5, 10, 5); CornerRadius = new CornerRadius(UI.R); MinWidth = minWidth;
            Background = Ink.Wash(0.10); BorderBrush = AZ.Line; BorderThickness = new Thickness(0.8); Margin = new Thickness(2, 0, 2, 0);
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(label);
            var arrow = UI.Text("▾", 10, AZ.Muted); arrow.Margin = new Thickness(8, 1, 0, 0); Grid.SetColumn(arrow, 1); g.Children.Add(arrow);
            Child = g; popup.PlacementTarget = this;
            SetItems(items, selected);
            MouseLeftButtonUp += (s, e) => popup.IsOpen = !popup.IsOpen;
            popup.Opened += (s, e) => OpenCount++;
            popup.Closed += (s, e) => { OpenCount = Math.Max(0, OpenCount - 1); var c = AnyClosed; if (c != null) c(); };
        }
        public void SetItems(IList<string> items, int selected)
        {
            label.Text = selected >= 0 && selected < items.Count ? items[selected] : L.tr("اختار");
            var list = new StackPanel();
            for (int i = 0; i < items.Count; i++)
            {
                int idx = i;
                var t = UI.Text(items[i], 12.5, Ink.Text);
                var it = new Border { Child = t, Padding = new Thickness(12, 7, 12, 7), CornerRadius = new CornerRadius(UI.R), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                it.MouseEnter += (s, e) => it.Background = Ink.Wash(0.12); it.MouseLeave += (s, e) => it.Background = Brushes.Transparent;
                it.MouseLeftButtonUp += (s, e) => { popup.IsOpen = false; label.Text = items[idx]; var c = Selected; if (c != null) c(idx); e.Handled = true; };
                list.Children.Add(it);
            }
            var sv = UI.Scroll(list); sv.MaxHeight = 260;
            popup.Child = new Border { Child = sv, Background = Ink.Popup, BorderBrush = Ink.Wash(0.18), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(UI.R), Padding = new Thickness(4), Margin = new Thickness(6), FlowDirection = Lang.Dir,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, Opacity = 0.5, ShadowDepth = 3 } };
        }
    }

    /// <summary>iOS-style switch.</summary>
    public class Toggle : Border
    {
        readonly Border knob = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2) };
        bool on;
        public event Action<bool> Changed;
        public Toggle(bool value)
        {
            Width = 40; Height = 22; CornerRadius = new CornerRadius(11); Cursor = Cursors.Hand; Child = knob; FlowDirection = FlowDirection.LeftToRight;
            on = value; Apply(false);
            MouseLeftButtonUp += (s, e) => { Value = !on; var c = Changed; if (c != null) c(on); };
        }
        public bool Value { get { return on; } set { on = value; Apply(true); } }
        void Apply(bool anim)
        {
            Background = on ? AZ.Lime : Ink.Wash(0.2); knob.Background = on ? AZ.Navy : Brushes.White;
            var m = new Thickness(on ? 20 : 2, 2, 2, 2);
            if (anim) knob.BeginAnimation(FrameworkElement.MarginProperty, new ThicknessAnimation(m, TimeSpan.FromMilliseconds(140)));
            else knob.Margin = m;
        }
    }

    /// <summary>Animated 0-1 value driver (critically-damped-ish spring) that only hooks CompositionTarget while moving.</summary>
    public sealed class Spring
    {
        public double Value, Target, Velocity; public double Stiffness = 190, Damping = 22;
        public Spring(double v) { Value = v; Target = v; }
        public bool Settled { get { return Math.Abs(Value - Target) < 0.35 && Math.Abs(Velocity) < 2; } }
        /// <summary>Same feel as SwiftUI's .spring(response:dampingFraction:).</summary>
        public void Tune(double response, double dampingFraction)
        {
            double w = 2 * Math.PI / response;
            Stiffness = w * w; Damping = 2 * dampingFraction * w;
        }
        public void Step(double dt)
        {
            dt = Math.Min(dt, 0.033);
            // small sub-steps keep the stiff (fast closing) springs stable
            for (double left = dt; left > 0; left -= 0.004)
            {
                double h = Math.Min(0.004, left);
                double a = Stiffness * (Target - Value) - Damping * Velocity;
                Velocity += a * h; Value += Velocity * h;
            }
            if (Settled) { Value = Target; Velocity = 0; }
        }
    }
}
