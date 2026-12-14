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
    /// <summary>The weekly / monthly report (ReportTab in Giving.swift): this week or the last 30 days, with a pager to earlier periods,
    /// and a tap on a prayer square to correct it (on time → late → not recorded).</summary>
    public static partial class Pages
    {
        static bool reportWeekly = true; static int reportBack;

        internal static string ShortDay(DateTime d)
        {
            string[] ar = { "أحد", "اتنين", "تلات", "أربع", "خميس", "جمعة", "سبت" };
            string[] en = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
            return Lang.En ? en[(int)d.DayOfWeek] : L.tr(ar[(int)d.DayOfWeek]);
        }

        /// <summary>This week as people count it here: Saturday → Friday.</summary>
        internal static List<DateTime> ArabWeek(DateTime now)
        {
            int back = ((int)now.DayOfWeek + 1) % 7;   // Sat=0, Sun=1 … Fri=6
            var sat = now.Date.AddDays(-back);
            return Enumerable.Range(0, 7).Select(i => sat.AddDays(i)).ToList();
        }

        internal static string DayMonth(DateTime d)
        {
            string[] en = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
            return Lang.En ? d.Day + " " + en[d.Month - 1] : AR.Num(d.Day) + " " + Hijri.GregMonthNames[d.Month - 1];
        }

        static Geometry RingArc(double progress, double size, double stroke)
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

        static FrameworkElement Pager(string glyph, bool enabled, Action act)
        {
            var b = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Ink.Wash(0.08), Cursor = enabled ? Cursors.Hand : Cursors.Arrow, Opacity = enabled ? 1 : 0.3,
                Child = new TextBlock { Text = glyph, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Ink.Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -2, 0, 0) } };
            if (enabled) b.MouseLeftButtonUp += (s, e) => act();
            return b;
        }

        static UIElement Report(PageCtx c)
        {
            var e = c.Engine; var now = e.LocalNow; bool weekly = reportWeekly; int back = reportBack;
            var end = now.AddDays(-back * (weekly ? 7 : 30));
            var week = ArabWeek(end);
            var dates = weekly ? week.Where(d => d <= now).ToList() : Enumerable.Range(0, 30).Reverse().Select(i => end.Date.AddDays(-i)).ToList();
            int days = dates.Count;
            int dueToday = Prayers.Fard.Count(p => e.Today.ContainsKey(p) && e.Today[p] <= e.Now);
            int expected = back == 0 ? 5 * (days - 1) + dueToday : 5 * days;
            int prayed = Math.Min(expected, dates.Sum(d => PrayerLog.Prayed(d).Count));
            int onTime = Math.Min(expected, dates.Sum(d => PrayerLog.OnTime(d).Count));
            double rate = expected > 0 ? (double)onTime / expected : 0;
            int sadaqa = dates.Count(d => SadaqaLog.Gave(d));
            int duha = dates.Count(d => NaflInfo.Did(Nafl.Duha, d)), qiyam = dates.Count(d => NaflInfo.Did(Nafl.Qiyam, d));
            int streak = PrayerLog.Streak(now);

            var stack = new StackPanel();
            // week | month
            var seg = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var m in new[] { true, false })
            {
                bool mw = m, on = weekly == mw;
                var t = UI.Text(mw ? L.tr("الأسبوع") : L.tr("الشهر"), 11, on ? Ink.OnAccent : Ink.Muted, true, TextWrapping.NoWrap);
                var b = UI.Round(new Border { Child = t, Padding = new Thickness(14, 4, 14, 5), Background = on ? (Brush)Ink.AccentGradient : Brushes.Transparent, Cursor = Cursors.Hand });
                b.MouseLeftButtonUp += (s, ev) => { reportWeekly = mw; reportBack = 0; c.Rebuild(); };
                seg.Children.Add(b);
            }
            stack.Children.Add(new Border { Child = seg, Padding = new Thickness(2), CornerRadius = new CornerRadius(UI.R), Background = Ink.Wash(0.06), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 9) });

            // pager
            var pager = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 9) };
            string title;
            if (back == 0) title = weekly ? L.tr("الأسبوع ده") : L.tr("آخر ٣٠ يوم");
            else if (weekly && back == 1) title = L.tr("الأسبوع اللي فات");
            else { var first = dates.Count > 0 ? dates[0] : now; var last = weekly ? ArabWeek(first)[6] : (dates.Count > 0 ? dates[dates.Count - 1] : now); title = DayMonth(first) + " – " + DayMonth(last); }
            string bk = Lang.En ? "‹" : "›", fw = Lang.En ? "›" : "‹";
            pager.Children.Add(Pager(bk, back < (weekly ? 104 : 24), () => { reportBack++; c.Rebuild(); }));
            var pt = UI.Semi(title, 11.5, Ink.Text); pt.TextAlignment = TextAlignment.Center; pt.MinWidth = 130; pt.VerticalAlignment = VerticalAlignment.Center; pt.TextWrapping = TextWrapping.NoWrap; pager.Children.Add(pt);
            pager.Children.Add(Pager(fw, back > 0, () => { reportBack--; c.Rebuild(); }));
            stack.Children.Add(pager);

            // ring + figures
            var summary = new Grid { Margin = new Thickness(6, 0, 6, 9) };
            summary.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); summary.ColumnDefinitions.Add(new ColumnDefinition());
            var ring = new Grid { Width = 66, Height = 66, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            ring.Children.Add(new Ellipse { Stroke = Ink.Wash(0.1), StrokeThickness = 6, Margin = new Thickness(0) });
            ring.Children.Add(new System.Windows.Shapes.Path { Data = RingArc(rate, 66, 6), Stroke = Ink.AccentGradient, StrokeThickness = 6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            var pct = UI.Text(L.trf("%@٪", AR.Num((int)Math.Round(rate * 100))), 15, Ink.Text, true, TextWrapping.NoWrap); pct.HorizontalAlignment = HorizontalAlignment.Center; pct.VerticalAlignment = VerticalAlignment.Center; ring.Children.Add(pct);
            summary.Children.Add(ring);
            var info = new StackPanel(); Grid.SetColumn(info, 1); info.VerticalAlignment = VerticalAlignment.Center;
            info.Children.Add(UI.Semi(L.trf("%@ من %@ صلاة في وقتها", AR.Num(onTime), AR.Num(expected)), 13));
            var l2 = UI.Text(L.trf("متأخر %@ · مش متسجلة %@", AR.Num(Math.Max(0, prayed - onTime)), AR.Num(Math.Max(0, expected - prayed))), 10.5, Ink.Muted); l2.Margin = new Thickness(0, 4, 0, 0); info.Children.Add(l2);
            string verdict = back > 0 && prayed == 0 ? L.tr("مفيش صلوات متسجلة في الفترة دي") : rate >= 0.9 ? L.tr("ما شاء الله… الحمد لله على التوفيق") : rate >= 0.6 ? L.tr("قريب جدًا… كمّل وربنا يعينك") : L.tr("ابدأ من الصلاة الجاية… ربنا يعينك");
            var l3 = UI.Text(verdict, 10.5, rate >= 0.9 ? Ink.Accent : Ink.Muted); l3.Margin = new Thickness(0, 3, 0, 0); info.Children.Add(l3);
            var l4 = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            Action<string> chip = s => { var t = UI.Text(s, 10, Ink.Gold, false, TextWrapping.NoWrap); t.Margin = new Thickness(0, 0, 14, 0); l4.Children.Add(t); };
            if (back == 0) chip("🔥 " + L.trf("%@ أيام متتالية", AR.Num(streak)));
            chip("🤲 " + L.trf("صدقة %@ من %@ يوم", AR.Num(sadaqa), AR.Num(days)));
            chip("☀ " + L.trf("الضحى %@ · القيام %@", AR.Num(duha), AR.Num(qiyam)));
            if (back == 0 && Rahim.People.Count > 0) chip("👥 " + L.trf("وصلت %@ من أهلك", AR.Num(Rahim.Contacted(days))));
            info.Children.Add(l4);
            summary.Children.Add(info);
            stack.Children.Add(summary);

            if (weekly)
            {
                // 7 days × 5 prayers, each square can be corrected
                var row = new UniformGrid { Rows = 1, Margin = new Thickness(4, 0, 4, 9) };
                foreach (var d in week)
                {
                    bool future = d.Date > now.Date; bool isToday = d.Date == now.Date; var day = d;
                    var col = new StackPanel { Margin = new Thickness(3, 0, 3, 0), Opacity = future ? 0.45 : 1 };
                    var name = UI.Text(ShortDay(d), 9.5, isToday ? Ink.Accent : Ink.Muted, isToday, TextWrapping.NoWrap); name.HorizontalAlignment = HorizontalAlignment.Center; name.Margin = new Thickness(0, 0, 0, 4);
                    col.Children.Add(name);
                    foreach (var p in Prayers.Fard)
                    {
                        var pp = p; string st = PrayerLog.Status(d, p);
                        bool due = !future && (!isToday || (e.Today.ContainsKey(p) && e.Today[p] <= e.Now));
                        Brush fill = st == "prayed" ? (Brush)Ink.AccentGradient : st == "late" ? AZ.B(Ink.GoldHex, 0.75) : Ink.Wash(0.08);
                        var sq = new Border { Height = 9, CornerRadius = new CornerRadius(3), Background = fill, Margin = new Thickness(0, 0, 0, 4), Cursor = due ? Cursors.Hand : Cursors.Arrow };
                        if (due) sq.MouseLeftButtonUp += (s, ev) =>
                        {
                            string cur = PrayerLog.Status(day, pp);
                            PrayerLog.Set(day, pp, cur == "prayed" ? "late" : cur == "late" ? "" : "prayed");
                            c.Rebuild();
                        };
                        col.Children.Add(sq);
                    }
                    col.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = SadaqaLog.Gave(d) ? Ink.Gold : Ink.Wash(0.06), HorizontalAlignment = HorizontalAlignment.Center });
                    row.Children.Add(col);
                }
                stack.Children.Add(row);
            }
            else
            {
                // 30-day heatmap: brightness = prayers confirmed that day (two plain rows of 15)
                var heat = new StackPanel { Margin = new Thickness(4, 0, 4, 9) };
                for (int half = 0; half < 2; half++)
                {
                    var line = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 4) };
                    foreach (var d in dates.Skip(half * 15).Take(15))
                    {
                        int n = PrayerLog.Prayed(d).Count;
                        var cell = new Grid { Height = 22, Margin = new Thickness(2, 0, 2, 0) };
                        cell.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = n == 0 ? Ink.Wash(0.07) : (Brush)AZ.B(Ink.AccentHex, 0.2 + 0.16 * n) });
                        if (SadaqaLog.Gave(d)) cell.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = Ink.Gold, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 3, 3) });
                        line.Children.Add(cell);
                    }
                    heat.Children.Add(line);
                }
                stack.Children.Add(heat);
            }

            var legend = new Grid { Margin = new Thickness(6, 0, 6, 0) };
            legend.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); legend.ColumnDefinitions.Add(new ColumnDefinition());
            var keys = new StackPanel { Orientation = Orientation.Horizontal };
            Action<string, Brush> key = (txt, col) => { var t = UI.Text("■ " + txt, 9, col, false, TextWrapping.NoWrap); t.Margin = new Thickness(0, 0, 12, 0); keys.Children.Add(t); };
            key(L.tr("في وقتها"), Ink.Accent); key(L.tr("متأخر"), AZ.B(Ink.GoldHex, 0.75)); key("● " + L.tr("يوم فيه صدقة"), Ink.Gold);
            legend.Children.Add(keys);
            var priv = UI.Text(L.tr("السجل على جهازك بس"), 9, Ink.Muted, false, TextWrapping.NoWrap); priv.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(priv, 1); legend.Children.Add(priv);
            stack.Children.Add(legend);
            return stack;
        }
    }
}
