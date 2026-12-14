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
    /// <summary>The "Today" page, laid out like ExpandedNotch in Notch.swift: no scrolling.</summary>
    public static partial class Pages
    {
        static UIElement Today(PageCtx c)
        {
            var e = c.Engine; var stack = new StackPanel();
            if (c.HadithOpen != null && c.HadithOpen()) { var open = Hadith.Of(e.LocalNow); if (open != null) return HadithReader(c, open); }
            var next = e.Next;

            // six prayer cells, next one highlighted
            var cells = new UniformGrid { Columns = 6, Margin = new Thickness(-3, 0, -3, 10) };
            foreach (var p in Prayers.All)
            {
                bool isNext = p == next.Item1 && e.Today.ContainsKey(p) && next.Item2 == e.Today[p];
                var name = Centered(p.Arabic(e.IsFriday && p == Prayer.Dhuhr), 10.5, isNext ? AZ.Lime : AZ.Muted, FontWeights.Medium);
                var time = Centered(e.Today.ContainsKey(p) ? AR.Time(e.Today[p], e.Tz) : "—", 15, p == Prayer.Sunrise ? AZ.Muted : Ink.Text, FontWeights.SemiBold);
                time.Margin = new Thickness(0, 3, 0, 0);
                cells.Children.Add(new Border
                {
                    Child = UI.VStack(name, time), CornerRadius = new CornerRadius(UI.R), Padding = new Thickness(2, 6, 2, 7), Margin = new Thickness(3, 0, 3, 0),
                    Background = isNext ? Gradient(AZ.C(AZ.RoyalHex, 0.55), AZ.C(AZ.IndigoHex, 0.35), 90) : (Brush)AZ.CardGradient,
                    BorderBrush = isNext ? AZ.B(Ink.AccentHex, 0.8) : AZ.Line, BorderThickness = new Thickness(isNext ? 1 : 0.5)
                });
            }
            stack.Children.Add(cells);

            // "<prayer> in <countdown>" and the violet → lime bar
            var line = UI.Semi("", 11.5);
            var bar = new LiveBar(Gradient(AZ.C(0x5968F3), AZ.C(Ink.AccentHex), 0), 5) { Margin = new Thickness(0, 4, 0, 0) };
            Action refresh = () =>
            {
                var n = e.Next;
                line.Text = L.trf("%@ بعد %@", n.Item1.Arabic(e.IsFriday && n.Item1 == Prayer.Dhuhr), AR.Countdown((n.Item2 - e.Now).TotalSeconds));
                bar.Set(e.Progress);
            };
            refresh(); c.Tickers.Add(refresh);
            stack.Children.Add(new StackPanel { Margin = new Thickness(4, 0, 4, 10), Children = { line, bar } });

            var hadithToday = Hadith.Of(e.LocalNow);
            if (hadithToday != null) stack.Children.Add(HadithRow(c, hadithToday));
            if (FridayStore.Shows(e.FridayWindow)) stack.Children.Add(FridayCard(c));
            stack.Children.Add(Pair(RamadanCard(c), PalestineCard()));
            stack.Children.Add(Pair(WirdCard(c), AdhkarCard(c)));

            bool wrote = Journal.WroteToday;
            var journalCard = RowCard("📓", Ink.GoldHex, L.tr("يومياتي"),
                wrote ? L.trf("كتبت النهارده ✓ · %@ من ٧ الأسبوع ده", AR.Num(Journal.DaysWrittenThisWeek)) : L.tr("آية لمستك… ودعوة"),
                wrote, () => { if (c.Actions.OpenJournal != null) c.Actions.OpenJournal(); });
            stack.Children.Add(Pair(journalCard, ShareTodayCard(c)));

            // last row: the owed prayer or the fasting note on one side, suggest / share on the other
            var bottom = new Grid { Margin = new Thickness(0, 0, 0, 0) };
            bottom.ColumnDefinitions.Add(new ColumnDefinition()); bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var chip = StatusChip(c);
            if (chip != null) { chip.Margin = new Thickness(4, 0, 4, 0); chip.VerticalAlignment = VerticalAlignment.Center; bottom.Children.Add(chip); }
            var share = ShareBar(); share.Margin = new Thickness(0, 0, 4, 0); share.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(share, 1); bottom.Children.Add(share);
            stack.Children.Add(bottom);
            return stack;
        }

        // ---------- pieces ----------
        static LinearGradientBrush Gradient(Color a, Color b, double angle)
        { var g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; }

        static TextBlock Centered(string s, double size, Brush fg, FontWeight w)
        { var t = UI.Text(s, size, fg, false, TextWrapping.NoWrap); t.FontWeight = w; t.HorizontalAlignment = HorizontalAlignment.Center; return t; }

        static TextBlock OneLine(string s, double size, Brush fg)
        { return UI.Text(s, size, fg, false, TextWrapping.NoWrap); }

        static Grid Pair(UIElement first, UIElement second)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(first); Grid.SetColumn(second, 2); g.Children.Add(second);
            return g;
        }

        static Border Box(UIElement child, Brush bg, double minHeight, Action click)
        {
            var b = new Border { Child = child, CornerRadius = new CornerRadius(UI.R), Padding = new Thickness(10, 8, 10, 8), MinHeight = minHeight,
                Background = bg ?? AZ.CardGradient, BorderBrush = AZ.Line, BorderThickness = new Thickness(0.5) };
            if (click != null) { b.Cursor = Cursors.Hand; b.MouseLeftButtonUp += (s, e) => click(); }
            return b;
        }

        static Grid ThreeColumns(UIElement lead, UIElement middle, UIElement trail)
        {
            var g = new Grid { VerticalAlignment = VerticalAlignment.Center };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(lead); Grid.SetColumn(middle, 1); g.Children.Add(middle);
            if (trail != null) { Grid.SetColumn(trail, 2); g.Children.Add(trail); }
            return g;
        }

        static Border RoundIcon(string icon, uint hex)
        {
            return new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = AZ.B(hex, 0.15), Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = icon, FontFamily = AZ.Emoji, FontSize = 14, Foreground = AZ.B(hex), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        }

        static StackPanel TitleAndSub(string title, string sub, Brush subBrush)
        {
            var t = UI.Semi(title, 12); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
            var s = OneLine(sub, 9.5, subBrush); s.Margin = new Thickness(0, 2, 0, 0);
            var col = UI.VStack(t, s); col.VerticalAlignment = VerticalAlignment.Center;
            return col;
        }

        static TextBlock Chevron()
        {
            var t = UI.Text(Lang.En ? "›" : "‹", 14, AZ.Muted, true, TextWrapping.NoWrap);
            t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(4, 0, 0, 0);
            return t;
        }

        static Border RowCard(string icon, uint hex, string title, string sub, bool done, Action click)
        {
            return Box(ThreeColumns(RoundIcon(icon, hex), TitleAndSub(title, sub, done ? AZ.Lime : AZ.Muted), Chevron()), null, 54, click);
        }

        static Border Capsule(string label, Brush bg, Action click)
        {
            var b = new Border { Padding = new Thickness(9, 3, 9, 4), Background = bg, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                Child = UI.Text(label, 10.5, AZ.Navy, true, TextWrapping.NoWrap) };
            UI.Round(b);
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            return b;
        }

        static Border RamadanCard(PageCtx c)
        {
            var e = c.Engine;
            Action open = () => { if (c.Actions.OpenRamadan != null) c.Actions.OpenRamadan(); };
            bool inRamadan = e.RamadanDay.HasValue;
            var goals = RamadanPlan.Goals(); var pending = RamadanPlan.Pending().FirstOrDefault();
            int d, m, y; Hijri.Components(e.LocalNow, e.Adjust, out d, out m, out y);
            int ramadanYear = m > 9 ? y + 1 : y;

            var number = Centered(AR.Num(e.RamadanDay ?? e.RamadanDays), 19, AZ.Gold, FontWeights.Bold);
            var unit = Centered(inRamadan ? L.tr("من رمضان") : L.tr("يوم"), 9, AZ.Muted, FontWeights.Medium);
            unit.Margin = new Thickness(0, -3, 0, 0);
            var col = UI.VStack(number, unit); col.VerticalAlignment = VerticalAlignment.Center;
            var circle = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(23), Background = AZ.B(Ink.GoldHex, 0.12),
                BorderBrush = AZ.B(Ink.GoldHex, 0.35), BorderThickness = new Thickness(0.8), Child = col, Margin = new Thickness(0, 0, 9, 0) };

            var title = UI.Semi(inRamadan ? L.tr("رمضان كريم") : L.trf("رمضان %@", AR.Num(ramadanYear)), 13);
            var sub = OneLine(pending != null ? L.trf("خطتك: %@", pending.Text) : L.tr("اكتب خطتك من دلوقتي"), 9.5, AZ.Muted);
            var texts = UI.VStack(title, sub); texts.VerticalAlignment = VerticalAlignment.Center;

            var button = Capsule(goals.Count == 0 ? L.tr("سجّل خطتك") : L.tr("خطتي"), Gradient(AZ.C(Ink.GoldHex), AZ.C(Ink.AccentHex), 0), open);
            return Box(ThreeColumns(circle, texts, button), Gradient(AZ.C(Ink.GoldHex, 0.14), Ink.WashC(0.03), 45), 74, open);
        }

        public static FrameworkElement PalestineFlag()
        {
            var g = new Grid { Width = 18, Height = 12, FlowDirection = FlowDirection.LeftToRight };
            g.Children.Add(new Rectangle { Height = 4, VerticalAlignment = VerticalAlignment.Top, Fill = Brushes.Black });
            g.Children.Add(new Rectangle { Height = 4, VerticalAlignment = VerticalAlignment.Center, Fill = Ink.Text });
            g.Children.Add(new Rectangle { Height = 4, VerticalAlignment = VerticalAlignment.Bottom, Fill = AZ.B(0x149954) });
            g.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L7.5,6 L0,12 Z"), Fill = AZ.B(0xE4312B) });
            return g;
        }

        static Border PalestineCard()
        {
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            var flag = PalestineFlag(); flag.Margin = new Thickness(0, 1, 6, 0); head.Children.Add(flag);
            head.Children.Add(UI.Semi(L.tr("فلسطين"), 11));
            var text = UI.Text("", 11); text.MaxHeight = 32; text.LineHeight = 15; text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            text.TextTrimming = TextTrimming.CharacterEllipsis; text.Margin = new Thickness(0, 4, 0, 0);
            var source = OneLine("", 9, AZ.Muted); source.Margin = new Thickness(0, 2, 0, 0);
            Action pick = () =>
            {
                var msg = MessagePicker.PalestineR.Pick(Content.PalestineItems);
                text.Text = msg.Text; source.Text = msg.Source ?? ""; text.ToolTip = msg.Text;
            };
            pick();
            var bg = new LinearGradientBrush { StartPoint = new Point(1, 0), EndPoint = new Point(0, 1) };
            bg.GradientStops.Add(new GradientStop(AZ.C(0x149954, 0.22), 0));
            bg.GradientStops.Add(new GradientStop(Ink.WashC(0.03), 0.5));
            bg.GradientStops.Add(new GradientStop(AZ.C(0xE4312B, 0.16), 1));
            return Box(UI.VStack(head, text, source), bg, 74, pick);
        }

        static Border WirdCard(PageCtx c)
        {
            int pages = AppSettings.I.WirdPages;
            QuranWird.Refresh();
            bool done = QuranWird.DoneToday;
            string title = done ? L.tr("قرأت وردك ✓") : L.trf("وردك: %@ صفحات", AR.Num(pages));
            string sub = done
                ? (QuranWird.Streak > 1 ? L.trf("%@ أيام ورا بعض · ما شاء الله", AR.Num(QuranWird.Streak)) : L.tr("ما شاء الله… تقبّل الله"))
                : L.trf("من صفحة %@ لـ %@", AR.Num(QuranWird.Page), AR.Num(QuranWird.RangeTo(pages)));
            StackPanel buttons = null;
            if (!done)
            {
                var mushaf = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = AZ.B(Ink.AccentHex, 0.12), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 5, 0),
                    Child = Centered("↖", 11, AZ.Lime, FontWeights.Bold) };
                ((TextBlock)mushaf.Child).VerticalAlignment = VerticalAlignment.Center;
                mushaf.MouseLeftButtonUp += (s, e) => OpenUrl(QuranWird.MushafUrl);
                var read = Capsule(L.tr("قرأت"), AZ.AccentGradient, () => { QuranWird.MarkRead(pages); c.Rebuild(); });
                buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { mushaf, read } };
            }
            return Box(ThreeColumns(RoundIcon("📖", AZ.LimeHex), TitleAndSub(title, sub, done ? AZ.Lime : AZ.Muted), buttons),
                Gradient(AZ.C(Ink.AccentHex, 0.10), Ink.WashC(0.03), 45), 54, null);
        }

        static Border AdhkarCard(PageCtx c)
        {
            var e = c.Engine;
            var kind = MorningEvening.Current(e) ?? (e.LocalNow.Hour < 12 ? MorningEvening.Kind.Morning : MorningEvening.Kind.Evening);
            bool done = MorningEvening.IsDone(kind);
            bool morning = kind == MorningEvening.Kind.Morning;
            return RowCard(morning ? "🌅" : "🌇", morning ? AZ.GoldHex : 0x5968F3u, MorningEvening.Title(kind),
                done ? L.tr("خلّصتها ✓ ما شاء الله") : L.tr("اقرأها"), done,
                () => c.OpenReader(kind));
        }

        /// <summary>The prayer still owed (with "I prayed"), otherwise today's or tomorrow's fasting note.</summary>
        static FrameworkElement StatusChip(PageCtx c)
        {
            var e = c.Engine;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            if (!string.IsNullOrEmpty(c.OwedText))
            {
                row.Children.Add(OneLine(c.OwedText, 10.5, Ink.Text));
                var done = Capsule(L.tr("صلّيت"), AZ.AccentGradient, () => { if (c.Actions.ConfirmOwed != null) c.Actions.ConfirmOwed(); });
                done.Margin = new Thickness(7, 0, 0, 0); row.Children.Add(done);
            }
            else
            {
                var status = Fasting.Status(e.LocalNow, e.Adjust);
                string text = status != null ? status.Text : null;
                if (text == null)
                {
                    var tomorrow = Fasting.TomorrowPhrase(e.LocalNow, e.Adjust);
                    if (tomorrow == null) return null;
                    text = tomorrow + L.tr(" إن شاء الله");
                }
                var moon = OneLine("🌙", 10.5, AZ.Gold); moon.FontFamily = AZ.Emoji; moon.Margin = new Thickness(0, 0, 6, 0);
                row.Children.Add(moon);
                row.Children.Add(OneLine(text, 10.5, Ink.Text));
                if (status != null)
                    for (int i = 0; i < status.Dots; i++)
                        row.Children.Add(new Ellipse { Width = 6, Height = 6, Stroke = AZ.B(Ink.GoldHex, 0.8), StrokeThickness = 1, Fill = i < status.Filled ? AZ.Gold : Brushes.Transparent,
                            Margin = new Thickness(i == 0 ? 7 : 3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            }
            return UI.Round(new Border { Child = row, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(9, 3, 9, 4),
                Margin = new Thickness(4, 8, 4, 0), Background = AZ.B(Ink.GoldHex, 0.13), BorderBrush = AZ.B(Ink.GoldHex, 0.4), BorderThickness = new Thickness(0.5) });
        }
    }
}
