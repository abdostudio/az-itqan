using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace AZItqan
{
    /// <summary>Fine line lattice of interlaced octagons and squares (mashrabiya feel), drawn once: no fill, low contrast.</summary>
    sealed class IslamicLattice : FrameworkElement
    {
        readonly Color color; const double Cell = 76;
        public IslamicLattice(Color c) { color = c; IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext dc)
        {
            double a = Cell, s = a / (1 + Math.Sqrt(2)), e = (a - s) / 2;
            var lines = new StreamGeometry(); var rosette = new StreamGeometry();
            using (var l = lines.Open()) using (var r = rosette.Open())
            {
                for (double y = -a; y < ActualHeight + a; y += a)
                    for (double x = -a; x < ActualWidth + a; x += a)
                    {
                        var o = new[] { new Point(x + e, y), new Point(x + e + s, y), new Point(x + a, y + e), new Point(x + a, y + e + s), new Point(x + e + s, y + a), new Point(x + e, y + a), new Point(x, y + e + s), new Point(x, y + e) };
                        l.BeginFigure(o[0], false, true); for (int i = 1; i < o.Length; i++) l.LineTo(o[i], true, false);
                        var c = new Point(x + a / 2, y + a / 2); double rad = a * 0.36;
                        for (int k = 0; k < 2; k++)
                        {
                            var p0 = new Point(c.X + rad * Math.Cos(k * Math.PI / 4), c.Y + rad * Math.Sin(k * Math.PI / 4));
                            r.BeginFigure(p0, false, true);
                            for (int i = 1; i < 4; i++) r.LineTo(new Point(c.X + rad * Math.Cos(k * Math.PI / 4 + i * Math.PI / 2), c.Y + rad * Math.Sin(k * Math.PI / 4 + i * Math.PI / 2)), true, false);
                        }
                    }
            }
            lines.Freeze(); rosette.Freeze();
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(33, 255, 255, 255)), 0.9), lines);
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(66, color.R, color.G, color.B)), 0.9), rosette);
        }
    }

    /// <summary>The share card (StoryCard in StoryCards.swift): 540×960 points, exported at 2× as a 1080×1920 PNG;
    /// the feed-post variant is 540×675. It always uses the dark AZ look, whatever theme the app has.</summary>
    public static class StoryCardView
    {
        public const double W = 540;
        public static double HeightOf(bool post) { return post ? 675 : 960; }

        static RadialGradientBrush Glow(Color c, double alpha, Point center, double radius)
        {
            var b = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = center, GradientOrigin = center, RadiusX = radius, RadiusY = radius };
            b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(alpha * 255), c.R, c.G, c.B), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
            return b;
        }

        public static FrameworkElement Build(StoryItem item, bool post = false)
        {
            double H = HeightOf(post); var tint = AZ.C(item.Tint);
            var root = new Grid { Width = W, Height = H, ClipToBounds = true, FlowDirection = Lang.Dir, SnapsToDevicePixels = true };
            root.Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(AZ.C(0x01030B), 0), new GradientStop(AZ.C(0x041038), 0.5), new GradientStop(AZ.C(0x02050F), 1) }, 90);

            // cinematic stage: big soft lights and glossy ribbons in the card colour (never a pattern)
            var stage = new Canvas { Width = W, Height = H, IsHitTestVisible = false };
            stage.Children.Add(new Rectangle { Width = W, Height = H, Fill = Glow(AZ.C(AZ.RoyalHex), 0.55, new Point(W * 0.25, H * 0.18), 520) });
            stage.Children.Add(new Rectangle { Width = W, Height = H, Fill = Glow(tint, 0.30, new Point(W * 0.8, H * 0.78), 480) });
            for (int i = 0; i < 3; i++)
            {
                double k = i;
                var stroke = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
                stroke.GradientStops.Add(new GradientStop(Colors.Transparent, 0)); stroke.GradientStops.Add(new GradientStop(AZ.C(AZ.RoyalHex), 0.25));
                stroke.GradientStops.Add(new GradientStop(Color.FromArgb(230, tint.R, tint.G, tint.B), 0.5)); stroke.GradientStops.Add(new GradientStop(Color.FromArgb(178, 0x7F, 0xA8, 0xFF), 0.75)); stroke.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
                var ribbon = new Ellipse { Width = 1200, Height = 520, Stroke = stroke, StrokeThickness = 30 - 8 * k, Opacity = 0.55 - 0.13 * k, Effect = new BlurEffect { Radius = 10 + 8 * k },
                    RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(-28 + 9 * k) };
                Canvas.SetLeft(ribbon, W / 2 + (-120 + 40 * k) - 600); Canvas.SetTop(ribbon, H / 2 + (-300 + 70 * k) - 260);
                stage.Children.Add(ribbon);
            }
            root.Children.Add(stage);
            var lattice = new IslamicLattice(tint) { Width = W, Height = H };
            var mask = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(W / 2, H / 2), GradientOrigin = new Point(W / 2, H / 2), RadiusX = 560, RadiusY = 560 };
            mask.GradientStops.Add(new GradientStop(Colors.Transparent, 0)); mask.GradientStops.Add(new GradientStop(Colors.Transparent, 0.45)); mask.GradientStops.Add(new GradientStop(Colors.Black, 1));
            lattice.OpacityMask = mask; root.Children.Add(lattice);
            var vignette = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(W / 2, H / 2), GradientOrigin = new Point(W / 2, H / 2), RadiusX = 720, RadiusY = 720 };
            vignette.GradientStops.Add(new GradientStop(Colors.Transparent, 0)); vignette.GradientStops.Add(new GradientStop(Colors.Transparent, 280.0 / 720)); vignette.GradientStops.Add(new GradientStop(Color.FromArgb(140, 0, 0, 0), 1));
            root.Children.Add(new Rectangle { Fill = vignette, IsHitTestVisible = false });

            var col = new Grid(); col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); col.RowDefinitions.Add(new RowDefinition()); col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); col.RowDefinitions.Add(new RowDefinition()); col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // the island at the top, as it sits on the screen
            var dot = new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(tint), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            var label = new TextBlock { Text = item.Notch, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromArgb(224, 255, 255, 255)), FontFamily = AZ.Ui, VerticalAlignment = VerticalAlignment.Center };
            var notchRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; notchRow.Children.Add(dot); notchRow.Children.Add(label);
            var notch = new Border { Child = notchRow, Background = Brushes.Black, Height = 34, MinWidth = 150, CornerRadius = new CornerRadius(17), Padding = new Thickness(20, 0, 20, 0), HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, post ? 34 : 70, 0, 10), Effect = new DropShadowEffect { Color = tint, BlurRadius = 18, ShadowDepth = 0, Opacity = 0.5 } };
            var notchHost = new Grid { HorizontalAlignment = HorizontalAlignment.Center }; notchHost.Children.Add(notch);
            notchHost.Children.Add(new Border { Width = 64, Height = 3, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(tint), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) });
            col.Children.Add(notchHost);

            // the expanded island holding the card
            int n = item.Text.Length + (item.Note != null ? item.Note.Length / 3 : 0);
            double fit = n > 170 ? 0.58 : n > 120 ? 0.66 : n > 80 ? 0.78 : n > 50 ? 0.9 : 1;
            int nn = item.Note != null ? item.Note.Length : 0; double noteFit = nn > 260 ? 0.78 : nn > 180 ? 0.88 : 1;
            var inner = new StackPanel();
            var chipText = new StackPanel { Orientation = Orientation.Horizontal };
            chipText.Children.Add(new TextBlock { Text = item.Symbol, FontSize = 14, FontFamily = AZ.Emoji, Foreground = new SolidColorBrush(tint), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            chipText.Children.Add(new TextBlock { Text = item.Title, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(tint), FontFamily = AZ.Ui, VerticalAlignment = VerticalAlignment.Center });
            inner.Children.Add(new Border { Child = chipText, Padding = new Thickness(16, 6, 16, 7), CornerRadius = new CornerRadius(17), Background = new SolidColorBrush(Color.FromArgb(31, tint.R, tint.G, tint.B)), HorizontalAlignment = HorizontalAlignment.Center });
            double size = item.IsQuran ? (item.K == StoryItem.Kind.Tafsir ? 34 : 38) * fit : 31 * fit;
            var text = new TextBlock { Text = item.IsQuran ? "﴿ " + item.Text + " ﴾" : item.Text, FontSize = size, FontFamily = item.IsQuran ? AZ.Quran : AZ.Ui, FontWeight = item.IsQuran ? FontWeights.Normal : FontWeights.SemiBold,
                Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, LineHeight = size * (item.IsQuran ? 1.75 : 1.5), LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Margin = new Thickness(0, 22, 0, 0) };
            inner.Children.Add(text);
            if (!string.IsNullOrEmpty(item.Source))
                inner.Children.Add(new TextBlock { Text = item.Source, FontSize = 15, FontWeight = FontWeights.Medium, FontFamily = AZ.Ui, Foreground = new SolidColorBrush(Color.FromArgb(230, tint.R, tint.G, tint.B)), HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 22, 0, 0) });
            if (item.Note != null)
            {
                inner.Children.Add(new Rectangle { Width = 60, Height = 1, Fill = new SolidColorBrush(Color.FromArgb(31, 255, 255, 255)), Margin = new Thickness(0, 22, 0, 0) });
                inner.Children.Add(new TextBlock { Text = item.Note, FontSize = (item.K == StoryItem.Kind.Tafsir ? 19 : 18) * noteFit, FontFamily = AZ.Ui, Foreground = AZ.MutedF, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
                    LineHeight = (item.K == StoryItem.Kind.Tafsir ? 19 : 18) * noteFit * 1.55, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Margin = new Thickness(0, 22, 0, 0) });
                if (!string.IsNullOrEmpty(item.NoteSource)) inner.Children.Add(new TextBlock { Text = item.NoteSource, FontSize = 13, FontWeight = FontWeights.Medium, FontFamily = AZ.Ui, Foreground = new SolidColorBrush(Color.FromArgb(178, 0xA9, 0xB5, 0xD6)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) });
            }
            var fill = new LinearGradientBrush(new GradientStopCollection { new GradientStop(AZ.C(0x0E1534), 0), new GradientStop(Color.FromArgb(245, 0, 0, 0), 0.5), new GradientStop(AZ.C(0x05081A), 1) }, 45);
            var lit = new Rectangle { Width = 220, Height = 2, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center,
                Fill = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Transparent, 0), new GradientStop(tint, 0.5), new GradientStop(Colors.Transparent, 1) }, 0) };
            var island = new Grid { Width = 452, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            island.Children.Add(new Border { Child = inner, Padding = new Thickness(34, 40, 34, 40), CornerRadius = new CornerRadius(44), Background = fill, BorderBrush = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)), BorderThickness = new Thickness(0.8),
                Effect = new DropShadowEffect { Color = tint, BlurRadius = 60, ShadowDepth = 20, Direction = 270, Opacity = 0.35 } });
            island.Children.Add(lit);
            Grid.SetRow(island, 2); col.Children.Add(island);

            // signature
            var sig = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, post ? 28 : 64) };
            var sigRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            sigRow.Children.Add(new Image { Source = AppIcon.Wpf, Height = 24, Width = 24, Margin = new Thickness(0, 0, 10, 0) });
            sigRow.Children.Add(new TextBlock { Text = "AZ Itqan", FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromArgb(217, 255, 255, 255)), FontFamily = AZ.Ui, VerticalAlignment = VerticalAlignment.Center });
            sig.Children.Add(sigRow);
            sig.Children.Add(new TextBlock { Text = L.tr("إتقان في الشغل… وإتقان في الصلاة"), FontSize = 13, FontFamily = AZ.Ui, Foreground = AZ.MutedF, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) });
            Grid.SetRow(sig, 4); col.Children.Add(sig);
            root.Children.Add(col);
            return root;
        }

        /// <summary>The card as a 1080×1920 (or 1080×1350) image.</summary>
        public static BitmapSource Render(StoryItem item, bool post = false)
        {
            var el = Build(item, post); double h = HeightOf(post);
            el.Measure(new Size(W, h)); el.Arrange(new Rect(0, 0, W, h)); el.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)(W * 2), (int)(h * 2), 192, 192, PixelFormats.Pbgra32);
            bmp.Render(el); bmp.Freeze(); return bmp;
        }

        public static byte[] Png(BitmapSource img)
        {
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(img));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        /// <summary>Saves into Downloads and shows the file in Explorer.</summary>
        public static string Save(BitmapSource img, bool post, bool reveal = true)
        {
            try
            {
                string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                if (!Directory.Exists(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                string path = System.IO.Path.Combine(dir, "AZ-Itqan-" + (post ? "post" : "story") + "-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".png");
                File.WriteAllBytes(path, Png(img));
                if (reveal) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
                return path;
            }
            catch (Exception ex) { AppLog.Write("story save: " + ex.Message); return null; }
        }

        public static bool Copy(BitmapSource img) { try { Clipboard.SetImage(img); return true; } catch (Exception ex) { AppLog.Write("story copy: " + ex.Message); return false; } }
    }
}
