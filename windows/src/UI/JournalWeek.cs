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
    /// <summary>Week by week in the journal (weekReport in Journal.swift): tap a day to read what you wrote then.</summary>
    public static class JournalWeek
    {
        static int back; static DateTime day = DateTime.Now.Date;

        public static void Reset() { back = 0; day = DateTime.Now.Date; }

        static List<DateTime> Week(int weeksBack) { return Pages.ArabWeek(DateTime.Now.AddDays(-7 * weeksBack)); }

        static string WeekTitle(int b)
        {
            if (b == 0) return L.tr("الأسبوع ده");
            if (b == 1) return L.tr("الأسبوع اللي فات");
            var w = Week(b); return Pages.DayMonth(w[0]) + " – " + Pages.DayMonth(w[6]);
        }

        static FrameworkElement Arrow(string glyph, string tip, bool enabled, Action act)
        {
            var b = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = Ink.Wash(0.09), Cursor = enabled ? Cursors.Hand : Cursors.Arrow, Opacity = enabled ? 1 : 0.3, ToolTip = tip,
                Child = new TextBlock { Text = glyph, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Ink.Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -2, 0, 0) } };
            if (enabled) b.MouseLeftButtonUp += (s, e) => act();
            return b;
        }

        static void Go(int weeks, Action refresh)
        {
            back = Math.Max(0, back + weeks);
            day = back == 0 ? DateTime.Now.Date : Week(back)[0];
            refresh();
        }

        static UIElement Line(string label, string text)
        {
            var p = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            p.Children.Add(UI.Text(label, 10, Ink.Muted)); p.Children.Add(UI.Text(text, 13, Ink.Text));
            return p;
        }

        /// <summary>Builds the report; <paramref name="refresh"/> re-renders it after a tap.</summary>
        public static FrameworkElement Build(Action refresh)
        {
            var dates = Week(back); var now = DateTime.Now; var entries = dates.Select(d => new KeyValuePair<DateTime, JournalEntry>(d, Journal.Entry(d))).ToList();
            int written = entries.Count(x => !x.Value.IsEmpty);
            var counts = new Dictionary<string, int>();
            foreach (var x in entries) foreach (var n in x.Value.Surahs) counts[n] = (counts.ContainsKey(n) ? counts[n] : 0) + 1;
            var top = counts.OrderByDescending(x => x.Value).ToList();

            var root = new StackPanel();
            string bk = Lang.En ? "‹" : "›", fw = Lang.En ? "›" : "‹";
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); head.ColumnDefinitions.Add(new ColumnDefinition());
            head.Children.Add(Arrow(bk, L.tr("الأسبوع اللي قبله"), back < 104, () => Go(1, refresh)));
            var title = UI.Text("📅  " + WeekTitle(back), 13, Ink.Gold, true, TextWrapping.NoWrap, AZ.Emoji); title.Margin = new Thickness(8, 0, 8, 0); title.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(title, 1); head.Children.Add(title);
            var next = Arrow(fw, L.tr("الأسبوع اللي بعده"), back > 0, () => Go(-1, refresh)); Grid.SetColumn(next, 2); head.Children.Add(next);
            var count = UI.Text(L.trf("كتبت %@ من ٧ أيام", AR.Num(written)), 11.5, written >= 5 ? Ink.Accent : Ink.Muted, true, TextWrapping.NoWrap); count.HorizontalAlignment = HorizontalAlignment.Right; count.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(count, 3); head.Children.Add(count);
            root.Children.Add(head);

            // the seven days: a ring each, tap to read
            var row = new UniformGrid { Rows = 1, Margin = new Thickness(0, 10, 0, 10) };
            foreach (var x in entries)
            {
                var d = x.Key; bool future = d.Date > now.Date, sel = d.Date == day.Date, isToday = d.Date == now.Date;
                var col = new StackPanel { Opacity = future ? 0.4 : 1, Cursor = future ? Cursors.Arrow : Cursors.Hand, Background = Brushes.Transparent };
                var dot = new Grid { Width = 22, Height = 22, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
                dot.Children.Add(new Ellipse { Fill = x.Value.IsEmpty ? Ink.Wash(0.08) : (Brush)Ink.AccentGradient });
                if (!x.Value.IsEmpty) dot.Children.Add(new TextBlock { Text = "✓", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Ink.OnAccent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                dot.Children.Add(new Ellipse { Stroke = sel ? Ink.Gold : Brushes.Transparent, StrokeThickness = 2 });
                var name = UI.Text(Pages.ShortDay(d), 9.5, sel ? Ink.Gold : isToday ? Ink.Accent : Ink.Muted, sel, TextWrapping.NoWrap); name.HorizontalAlignment = HorizontalAlignment.Center;
                col.Children.Add(dot); col.Children.Add(name);
                if (!future) { var dd = d; col.MouseLeftButtonUp += (s, e) => { day = dd.Date; refresh(); }; }
                row.Children.Add(col);
            }
            root.Children.Add(row);

            // what was written on the chosen day
            var chosen = Journal.Entry(day); var card = new StackPanel();
            card.Children.Add(UI.Text(day.Date == now.Date ? L.tr("النهارده") : AR.Weekday(day) + " " + Pages.DayMonth(day), 12, Ink.Gold, true));
            if (chosen.IsEmpty) { var none = UI.Text(L.tr("ما كتبتش حاجة في اليوم ده."), 11.5, Ink.Muted); none.Margin = new Thickness(0, 6, 0, 0); card.Children.Add(none); }
            else
            {
                if (chosen.Ayah.Length > 0) card.Children.Add(Line(L.tr("الآية اللي لمستك"), chosen.Ayah));
                var read = chosen.Surahs.Select(Content.SurahDisplay).ToList(); if (chosen.ReadNext.Length > 0) read.Add(chosen.ReadNext);
                if (read.Count > 0) card.Children.Add(Line(L.tr("قريت"), string.Join(Lang.En ? ", " : "، ", read)));
                if (chosen.DuaSelf.Length > 0) card.Children.Add(Line(L.tr("دعوتك"), chosen.DuaSelf));
            }
            root.Children.Add(new Border { Child = card, Padding = new Thickness(10), CornerRadius = new CornerRadius(UI.R), Background = Ink.Wash(0.05), Margin = new Thickness(0, 0, 0, 10) });

            if (top.Count > 0)
            {
                root.Children.Add(UI.Text(L.trf("قريت %@ سور مختلفة في الأسبوع ده، ما شاء الله", AR.Num(top.Count)), 11.5, Ink.Text, true));
                var chips = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                foreach (var c in top.Take(5))
                    chips.Children.Add(UI.Round(new Border { Padding = new Thickness(8, 3, 8, 4), Background = Ink.Wash(0.06), Margin = new Thickness(0, 0, 6, 4), Child = UI.Text(Content.SurahDisplay(c.Key) + " ×" + AR.Num(c.Value), 10.5, Ink.Muted, false, TextWrapping.NoWrap) }));
                root.Children.Add(chips);
            }
            var fresh = Journal.NewSurahsThisWeek();
            if (back == 0 && fresh.Count > 0) { var f = UI.Text(L.trf("جديد الأسبوع ده: %@", string.Join(Lang.En ? ", " : "، ", fresh.Select(Content.SurahDisplay))), 11, Ink.Accent); f.Margin = new Thickness(0, 4, 0, 0); root.Children.Add(f); }
            return new Border { Child = root, Padding = new Thickness(14), CornerRadius = new CornerRadius(UI.R), Background = Ink.Wash(0.05), BorderBrush = Ink.Line, BorderThickness = new Thickness(0.6), Margin = new Thickness(0, 14, 0, 0) };
        }
    }
}
