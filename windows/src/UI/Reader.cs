using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AZItqan
{
    /// <summary>Morning / evening adhkar inside the island: one dhikr at a time, tap to count
    /// (AdhkarNotchReader in Notch.swift + AdhkarSession in MorningEvening.swift).</summary>
    public sealed partial class IslandWindow
    {
        const double ReaderH = 300;
        MorningEvening.Kind? reader;
        MorningEvening.Kind sessionKind;
        readonly Dictionary<int, int> counts = new Dictionary<int, int>();
        int dhikrIndex;
        DateTime sessionDay;

        public void OpenReader(MorningEvening.Kind kind)
        {
            if (suppressed) return;
            if (kind != sessionKind || sessionDay != DateTime.Today) { counts.Clear(); dhikrIndex = 0; }
            sessionKind = kind; sessionDay = DateTime.Today; reader = kind;
            if (mode == Mode.Alert) DismissAlert();
            if (mode == Mode.Idle) GoOpen();
            else RebuildOpen();
        }

        void CloseReader() { reader = null; RebuildOpen(); }

        void RebuildOpen()
        {
            tickers.Clear(); tabCells.Clear();
            BuildOpen();
            openLayer.BeginAnimation(UIElement.OpacityProperty, null);
            openLayer.Visibility = Visibility.Visible; openLayer.Opacity = 1;
            ResizeOpen();
        }

        void BuildReader(MorningEvening.Kind kind)
        {
            var items = MorningEvening.List(kind);
            dhikrIndex = Math.Max(0, Math.Min(items.Count - 1, dhikrIndex));
            openK = OpenScale(); openBaseH = ReaderH;

            var root = new Grid { Width = OpenW, Height = ReaderH, LayoutTransform = new ScaleTransform(openK, openK) };
            openGrid = root;
            foreach (var h in new[] { new GridLength(36), GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
                root.RowDefinitions.Add(new RowDefinition { Height = h });

            // header: title · close
            var header = new Grid { Margin = new Thickness(26, 4, 26, 0) };
            var icon = UI.Text(kind == MorningEvening.Kind.Morning ? "🌅" : "🌇", 12, kind == MorningEvening.Kind.Morning ? AZ.Gold : AZ.B(0x5968F3), false, TextWrapping.NoWrap, AZ.Emoji);
            icon.Margin = new Thickness(0, 0, 6, 0); icon.VerticalAlignment = VerticalAlignment.Center;
            var title = UI.Semi(MorningEvening.Title(kind), 12); title.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Children = { icon, title } });
            var close = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = AZ.B(0xFFFFFF, 0.08), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = "✕", FontSize = 10, Foreground = AZ.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            close.MouseLeftButtonUp += (s, e) => CloseReader();
            header.Children.Add(close);
            root.Children.Add(header);

            // progress
            var progressText = UI.Text("", 10.5, AZ.Muted);
            var blessing = UI.Text(L.tr("تقبّل الله… ما شاء الله"), 10.5, AZ.Lime); blessing.HorizontalAlignment = HorizontalAlignment.Right;
            var bar = new LiveBar(AZ.AccentGradient, 4) { Margin = new Thickness(0, 4, 0, 0) };
            var progress = new StackPanel { Margin = new Thickness(24, 2, 24, 8) };
            progress.Children.Add(new Grid { Children = { progressText, blessing } }); progress.Children.Add(bar);
            Grid.SetRow(progress, 1); root.Children.Add(progress);

            // the card: tap anywhere on it to count
            var note = UI.Text("", 10.5, AZ.Gold, true); note.HorizontalAlignment = HorizontalAlignment.Center;
            var text = UI.Text("", 18); text.FontWeight = FontWeights.Medium; text.Width = 440; text.TextAlignment = TextAlignment.Center;
            var fit = new Viewbox { Child = text, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(0, 4, 0, 6) };
            var countText = UI.Text("", 12, AZ.Lime, true, TextWrapping.NoWrap);
            var count = UI.Round(new Border { Child = countText, Padding = new Thickness(12, 3, 12, 4), HorizontalAlignment = HorizontalAlignment.Center });
            var inner = new Grid();
            foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) inner.RowDefinitions.Add(new RowDefinition { Height = h });
            inner.Children.Add(note); Grid.SetRow(fit, 1); inner.Children.Add(fit); Grid.SetRow(count, 2); inner.Children.Add(count);
            var card = UI.Round(new Border { Child = inner, Padding = new Thickness(12), Margin = new Thickness(18, 0, 18, 8), Background = AZ.CardGradient,
                BorderBrush = AZ.Line, BorderThickness = new Thickness(0.5), Cursor = Cursors.Hand });
            Grid.SetRow(card, 2); root.Children.Add(card);

            // footer: previous / hint / next, or the finish button
            var steps = new Grid { Margin = new Thickness(26, 0, 26, 12) };
            var previous = FooterButton("› " + L.tr("السابق")); previous.HorizontalAlignment = HorizontalAlignment.Left;
            var next = FooterButton(L.tr("التالي") + " ‹"); next.HorizontalAlignment = HorizontalAlignment.Right;
            var hint = UI.Text(L.tr("اضغط على الذِكر كل ما تقوله"), 10.5, AZ.Muted, false, TextWrapping.NoWrap); hint.HorizontalAlignment = HorizontalAlignment.Center; hint.VerticalAlignment = VerticalAlignment.Center;
            steps.Children.Add(previous); steps.Children.Add(hint); steps.Children.Add(next);
            var finish = UI.Round(new Border { Background = AZ.AccentGradient, Cursor = Cursors.Hand, Padding = new Thickness(0, 7, 0, 8), Margin = new Thickness(26, 0, 26, 12),
                Child = new TextBlock { Text = kind == MorningEvening.Kind.Morning ? L.tr("تقبّل الله… يومك في حفظ الله") : L.tr("تقبّل الله… ليلتك في حفظ الله"),
                    FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = AZ.Navy, HorizontalAlignment = HorizontalAlignment.Center } });
            finish.MouseLeftButtonUp += (s, e) => CloseReader();
            Grid.SetRow(steps, 3); root.Children.Add(steps); Grid.SetRow(finish, 3); root.Children.Add(finish);

            Func<DhikrItem, int> done = d => counts.ContainsKey(d.Id) ? counts[d.Id] : 0;
            Func<int> completed = () => items.Count(d => done(d) >= d.Count);

            Action render = () =>
            {
                var d = items[dhikrIndex]; int c = done(d); bool finished = c >= d.Count; bool all = completed() == items.Count;
                progressText.Text = L.trf("%@ من %@", AR.Num(completed()), AR.Num(items.Count));
                blessing.Visibility = all ? Visibility.Visible : Visibility.Collapsed;
                bar.Set((double)completed() / Math.Max(1, items.Count));
                note.Text = d.Note ?? ""; note.Visibility = d.Note == null ? Visibility.Collapsed : Visibility.Visible;
                text.Text = d.Text; text.Foreground = finished ? AZ.Muted : Brushes.White;
                countText.Text = d.Count == 1 ? (finished ? "✓ " + L.tr("تم") : L.tr("مرة واحدة")) : (finished ? "✓ " : "") + AR.Num(c) + " / " + AR.Num(d.Count);
                countText.Foreground = finished ? AZ.Navy : AZ.Lime;
                count.Background = finished ? (Brush)AZ.AccentGradient : AZ.B(AZ.LimeHex, 0.12);
                steps.Visibility = all ? Visibility.Collapsed : Visibility.Visible;
                finish.Visibility = all ? Visibility.Visible : Visibility.Collapsed;
            };
            Action<int> go = i => { dhikrIndex = Math.Max(0, Math.Min(items.Count - 1, i)); render(); UI.Fade(card, 0.35, 1); UI.Fade(card, 1, 200); };
            previous.MouseLeftButtonUp += (s, e) => go(dhikrIndex - 1);
            next.MouseLeftButtonUp += (s, e) => go(dhikrIndex + 1);

            card.MouseLeftButtonUp += (s, e) =>
            {
                var d = items[dhikrIndex]; int c = done(d);
                if (c >= d.Count) return;
                counts[d.Id] = c + 1;
                if (completed() == items.Count) MorningEvening.MarkDone(kind);
                render();
                if (c + 1 < d.Count) return;
                // this one is complete: move to the next unfinished dhikr after a short beat
                int from = dhikrIndex;
                var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                wait.Tick += (a, b) =>
                {
                    wait.Stop();
                    if (dhikrIndex != from) return;
                    var open = Enumerable.Range(0, items.Count).Where(i => done(items[i]) < items[i].Count).ToList();
                    if (open.Count > 0) go(open.Any(i => i > from) ? open.First(i => i > from) : open[0]);
                };
                wait.Start();
            };
            render();

            openLayer.Children.Add(root); openLayer.Width = OpenW * openK; openLayer.Height = ReaderH * openK; layerWopen = OpenW * openK;
            openLayer.Visibility = Visibility.Collapsed;
        }

        static Border FooterButton(string label)
        {
            var t = UI.Text(label, 10.5, Brushes.White, false, TextWrapping.NoWrap); t.FontWeight = FontWeights.Medium;
            return new Border { Child = t, Background = Brushes.Transparent, Cursor = Cursors.Hand, Padding = new Thickness(6, 3, 6, 3) };
        }
    }
}
