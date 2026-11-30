using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace AZItqan
{
    public class PageCtx
    {
        public PrayerEngine Engine; public IslandActions Actions; public List<Action> Tickers; public Action Rebuild; public Action<Alert> Show;
    }

    /// <summary>A progress bar whose fill is set from code (cheap to update every second).</summary>
    public sealed class LiveBar : Grid
    {
        readonly Border fill; double p;
        public LiveBar(Brush fillBrush, double height = 5)
        {
            Height = height;
            Children.Add(new Border { CornerRadius = new CornerRadius(height / 2), Background = AZ.Soft });
            fill = new Border { CornerRadius = new CornerRadius(height / 2), Background = fillBrush, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            Children.Add(fill);
            SizeChanged += (s, e) => Apply();
        }
        public void Set(double v, Brush b = null) { p = Math.Max(0.015, Math.Min(1, v)); if (b != null) fill.Background = b; Apply(); }
        void Apply() { fill.Width = ActualWidth * p; }
    }

    /// <summary>The five pages of the open island.</summary>
    public static class Pages
    {
        public static UIElement Build(int tab, PageCtx c)
        {
            switch (tab)
            {
                case 0: return Today(c);
                case 1: return Giving(c);
                case 2: return RahimPage(c);
                case 3: return Himma(c);
                default: return Report(c);
            }
        }

        // ---------- helpers ----------
        public static Border InfoCard(string icon, string title, string text, string source, Brush tint, params UIElement[] buttons)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var ic = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = UI.Tint(tint, 0.15), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 11, 0),
                Child = new TextBlock { Text = icon, FontFamily = AZ.Emoji, FontSize = 16, Foreground = tint, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            g.Children.Add(ic);
            var col = new StackPanel(); Grid.SetColumn(col, 1);
            col.Children.Add(UI.Text(title, 12.5, tint, true));
            if (!string.IsNullOrEmpty(text)) { var t = UI.Text(text, 12.5, Brushes.White); t.Margin = new Thickness(0, 2, 0, 0); col.Children.Add(t); }
            if (!string.IsNullOrEmpty(source)) { var s = UI.Text(source, 10.5, AZ.Muted); s.Margin = new Thickness(0, 2, 0, 0); col.Children.Add(s); }
            if (buttons.Length > 0)
            {
                var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                foreach (var b in buttons) row.Children.Add(b);
                col.Children.Add(row);
            }
            g.Children.Add(col);
            var card = UI.Card(g, 14, new Thickness(12, 10, 12, 10)); card.Margin = new Thickness(0, 0, 0, 8);
            return card;
        }
        static PillButton Pill(string label, Action a, bool primary = false, Brush tint = null)
        { var b = new PillButton(label, primary, tint); b.Click += a; return b; }
        static void OpenUrl(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

        static Border MoneyBox(Func<double> get, Action<double> set, Action changed, double width = 90)
        {
            TextBox tb; var box = UI.Field(out tb, get() == 0 ? "" : AR.Digits(Math.Round(get(), 2).ToString(System.Globalization.CultureInfo.InvariantCulture)), null, width, true);
            tb.TextAlignment = Lang.En ? TextAlignment.Left : TextAlignment.Right; tb.FlowDirection = FlowDirection.LeftToRight;
            tb.TextChanged += (s, e) => { set(UI.ParseNum(tb.Text)); if (changed != null) changed(); };
            return box;
        }
        static TextBlock Muted(string s, double size = 11.5) { var t = UI.Text(s, size, AZ.Muted); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(3, 0, 3, 0); return t; }

        // ---------- today ----------
        static UIElement Today(PageCtx c)
        {
            var e = c.Engine; var stack = new StackPanel();
            // hero: countdown + progress
            var next = e.Next; var heroName = UI.Text("", 13, AZ.Muted); var clock = UI.Text("", 34, AZ.Lime, true, TextWrapping.NoWrap);
            clock.FlowDirection = FlowDirection.LeftToRight;
            var bar = new LiveBar(AZ.Lime, 6);
            var sub = UI.Text("", 11, AZ.Muted);
            Action refresh = () =>
            {
                var n = e.Next; double secs = Math.Max(0, (n.Item2 - e.Now).TotalSeconds);
                heroName.Text = L.trf("%@ بعد", n.Item1.Arabic(e.IsFriday && n.Item1 == Prayer.Dhuhr));
                int s = (int)secs; clock.Text = AR.Digits(string.Format("{0}:{1:00}:{2:00}", s / 3600, s % 3600 / 60, s % 60));
                bar.Set(e.Progress, AZ.FuelBrush(1 - e.Progress));
                sub.Text = L.trf("الأذان %@", AR.Time(n.Item2, e.Tz, true));
            };
            refresh(); c.Tickers.Add(refresh);
            var hero = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            hero.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); hero.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var top = new Grid(); top.ColumnDefinitions.Add(new ColumnDefinition()); top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = UI.VStack(heroName, clock);
            top.Children.Add(left); sub.VerticalAlignment = VerticalAlignment.Bottom; sub.Margin = new Thickness(0, 0, 0, 8); Grid.SetColumn(sub, 1); top.Children.Add(sub);
            hero.Children.Add(top); bar.Margin = new Thickness(0, 6, 0, 0); Grid.SetRow(bar, 1); hero.Children.Add(bar);
            stack.Children.Add(hero);

            // six prayer cards (next highlighted)
            var grid = new UniformGrid { Columns = 6, Margin = new Thickness(0, 0, 0, 8) };
            var prayed = PrayerLog.Prayed(e.LocalNow);
            foreach (var p in Prayers.All)
            {
                bool isNext = p == next.Item1 && p != Prayer.Sunrise; bool past = e.Today.ContainsKey(p) && e.Today[p] <= e.Now;
                var name = UI.Text(p.Arabic(e.IsFriday && p == Prayer.Dhuhr), 12, isNext ? AZ.Lime : Brushes.White, true, TextWrapping.NoWrap); name.HorizontalAlignment = HorizontalAlignment.Center;
                var time = UI.Text(e.Today.ContainsKey(p) ? AR.Time(e.Today[p], e.Tz) : "—", 12.5, isNext ? Brushes.White : AZ.Muted, false, TextWrapping.NoWrap); time.HorizontalAlignment = HorizontalAlignment.Center;
                var mark = UI.Text(p != Prayer.Sunrise && prayed.Contains(p) ? "✓" : " ", 11, AZ.Lime, true, TextWrapping.NoWrap); mark.HorizontalAlignment = HorizontalAlignment.Center;
                var card = new Border { Child = UI.VStack(name, time, mark), CornerRadius = new CornerRadius(13), Padding = new Thickness(2, 9, 2, 6), Margin = new Thickness(2.5, 0, 2.5, 0),
                    Background = isNext ? UI.Tint(AZ.Lime, 0.12) : (Brush)AZ.CardGradient, BorderBrush = isNext ? AZ.Lime : AZ.Line, BorderThickness = new Thickness(isNext ? 1.2 : 0.8), Opacity = past && !isNext ? 0.72 : 1 };
                grid.Children.Add(card);
            }
            stack.Children.Add(grid);

            // fasting chip
            var fs = Fasting.Status(e.LocalNow, e.Adjust);
            if (fs != null)
            {
                string dots = fs.Dots > 0 ? "  " + string.Concat(Enumerable.Range(0, fs.Dots).Select(i => i < fs.Filled ? "●" : "○")) : "";
                var chip = new Border { Child = UI.Text("🌙  " + fs.Text + dots, 11.5, AZ.Gold, true), Background = UI.Tint(AZ.Gold, 0.10), BorderBrush = UI.Tint(AZ.Gold, 0.4), BorderThickness = new Thickness(0.8),
                    CornerRadius = new CornerRadius(16), Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Left };
                ((TextBlock)chip.Child).FontFamily = AZ.Emoji;
                stack.Children.Add(chip);
            }

            // Ramadan
            var s0 = AppSettings.I;
            if (e.RamadanDay.HasValue || (e.RamadanDays >= 1 && e.RamadanDays <= 120))
            {
                string t = e.RamadanDay.HasValue ? L.trf("رمضان كريم · اليوم %@ من رمضان", AR.Num(e.RamadanDay.Value)) : L.trf("رمضان بعد %@ يوم إن شاء الله", AR.Num(e.RamadanDays));
                int goals = RamadanPlan.Goals().Count;
                stack.Children.Add(InfoCard("🌙", L.tr("رمضان"), t, goals == 0 ? L.tr("اكتب خطتك من دلوقتي") : L.trf("عندك %@ أهداف مكتوبة", AR.Num(goals)), AZ.Gold,
                    Pill(L.tr("خطتي لرمضان"), () => { if (c.Actions.OpenRamadan != null) c.Actions.OpenRamadan(); }, false, AZ.Gold)));
            }
            // Palestine
            var pal = MessagePicker.PalestineR.Pick(Content.PalestineItems);
            stack.Children.Add(InfoCard("🕊", L.tr("فلسطين في القلب"), pal.Text, pal.Source, AZ.Green));
            // wird
            if (s0.WirdEnabled)
            {
                QuranWird.Refresh();
                int pages = s0.WirdPages, from = QuranWird.Page, to = QuranWird.RangeTo(pages);
                string line = QuranWird.DoneToday ? L.tr("قرأت وردك النهارده ✓ تقبّل الله") : L.trf("%@ صفحات · من صفحة %@ لـ %@", AR.Num(pages), AR.Num(from), AR.Num(to));
                var card = InfoCard("📖", L.tr("وردك اليومي من القرآن"), line,
                    L.trf("سلسلة %@ يوم · ختمات %@", AR.Num(QuranWird.Streak), AR.Num(QuranWird.Khatmas)), AZ.Lime);
                var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                row.Children.Add(Pill(L.tr("افتح المصحف"), () => OpenUrl(QuranWird.MushafUrl)));
                if (!QuranWird.DoneToday) row.Children.Add(Pill(L.tr("قرأت وردي ✓"), () => { QuranWird.MarkRead(pages); c.Rebuild(); }, true));
                ((StackPanel)((Grid)card.Child).Children[1]).Children.Add(row);
                stack.Children.Add(card);
            }
            // adhkar
            var cur = MorningEvening.Current(e);
            var mrow = new WrapPanel();
            foreach (var k in new[] { MorningEvening.Kind.Morning, MorningEvening.Kind.Evening })
            {
                var kk = k; bool done = MorningEvening.IsDone(kk);
                mrow.Children.Add(Pill(MorningEvening.Title(kk) + (done ? " ✓" : ""), () => { if (c.Actions.OpenAdhkar != null) c.Actions.OpenAdhkar(kk); }, cur == kk && !done, kk == MorningEvening.Kind.Morning ? AZ.Gold : AZ.B(0x9BA6FF)));
            }
            stack.Children.Add(InfoCard(cur == MorningEvening.Kind.Evening ? "🌇" : "🌅", L.tr("الأذكار"), cur.HasValue ? MorningEvening.Rot.Pick(MorningEvening.Motivation[cur.Value]).Text : L.tr("أذكار الصباح بعد الفجر… والمساء بعد العصر"), null, AZ.Gold, mrow));
            // journal
            bool wrote = Journal.WroteToday;
            stack.Children.Add(InfoCard("📓", L.tr("يومياتي"), wrote ? L.tr("كتبت يومياتك النهارده ✓") : L.tr("إيه الآية اللي لمستك؟ دعيت بإيه؟"),
                L.trf("%@/٧ أيام الأسبوع ده", AR.Num(Journal.DaysWrittenThisWeek)), AZ.Gold,
                Pill(L.tr("افتح يومياتي"), () => { if (c.Actions.OpenJournal != null) c.Actions.OpenJournal(); }, !wrote, AZ.Gold),
                Pill(L.tr("إزاي أصلّي صح؟"), () => { if (c.Actions.OpenGuide != null) c.Actions.OpenGuide(); }, false, AZ.Blue)));
            return stack;
        }

        // ---------- giving ----------
        static UIElement Giving(PageCtx c)
        {
            var stack = new StackPanel(); var e = c.Engine;
            // sadaqa
            bool gave = SadaqaLog.Gave(); var m = SadaqaLog.Rot.Pick(SadaqaLog.Motivation);
            var sadaqa = InfoCard("🤲", gave ? L.tr("طلّعت صدقة النهارده ✓ تقبّل الله") : L.tr("صدقة النهارده"), m.Text, m.Source, AZ.Gold);
            var srow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            if (!gave) srow.Children.Add(Pill(L.tr("طلّعت ✓"), () => { SadaqaLog.MarkGiven(); c.Rebuild(); }, true, AZ.Gold));
            srow.Children.Add(Pill(L.tr("صدقة من غير فلوس"), () => { var f = SadaqaLog.FreeRot.Pick(SadaqaLog.FreeIdeas); c.Show(new Alert { Kind = "free", Icon = "🤲", Tint = AZ.Gold, Title = L.tr("صدقة من غير فلوس"), Text = f.Text, Source = f.Source, Seconds = 9 }); }, false, AZ.Gold));
            srow.Children.Add(Muted(L.trf("%@/٧ أيام", AR.Num(SadaqaLog.Count(7)))));
            ((StackPanel)((Grid)sadaqa.Child).Children[1]).Children.Add(srow);
            stack.Children.Add(sadaqa);

            // zakat
            var head = UI.Text(L.tr("زكاة المال"), 13, AZ.Gold, true);
            var due = UI.Text("", 11.5, AZ.Muted);
            Action dueRefresh = () =>
            {
                var d = Zakat.DaysUntilDue(e.Adjust);
                due.Text = d == null ? L.tr("حدّد ميعاد زكاتك (هجري) تحت") : d == 0 ? L.tr("ميعاد زكاتك النهارده") : L.trf("زكاتك بعد %@ يوم إن شاء الله", AR.Num(d.Value));
            };
            dueRefresh();
            var result = UI.Text("", 13, AZ.Lime, true); var detail = UI.Text("", 11, AZ.Muted);
            Action recalc = () =>
            {
                if (Zakat.GoldPrice <= 0) { result.Text = L.tr("اكتب سعر جرام الدهب عيار ٢٤ عشان نحسب النصاب"); result.Foreground = AZ.Muted; detail.Text = ""; return; }
                detail.Text = L.trf("الإجمالي %@ %@ · النصاب %@ %@ (٨٥ جرام دهب)", AR.Money(Zakat.Total), Zakat.Currency, AR.Money(Zakat.Nisab), Zakat.Currency);
                if (Zakat.ReachesNisab) { result.Text = L.trf("زكاتك %@ %@ (٢٫٥٪)", AR.Money(Zakat.Amount), Zakat.Currency); result.Foreground = AZ.Lime; }
                else { result.Text = L.tr("لسه ما بلغتش النصاب… مفيش زكاة"); result.Foreground = AZ.Gold; }
            };
            recalc();

            var sections = new Dictionary<string, UIElement>();
            Func<string, Action<double>, Func<double>, UIElement> line = null;
            Func<string, UIElement, UIElement> labeled = (lbl, field) => { var w = new WrapPanel { Margin = new Thickness(0, 3, 0, 3) }; w.Children.Add(Muted(lbl)); w.Children.Add(field); return w; };
            var cash = labeled(L.tr("فلوس كاش وفي البنك"), MoneyBox(() => Zakat.Cash, v => Zakat.Cash = v, recalc));
            var goldBox = new StackPanel();
            int karat = 24;
            var karatDd = new Dropdown(new[] { L.tr("عيار ٢٤"), L.tr("عيار ٢١"), L.tr("عيار ١٨") }, 0, 80);
            var goldFieldHolder = new ContentControl();
            Action goldUpdate = () =>
            {
                goldFieldHolder.Content = karat == 24 ? MoneyBox(() => Zakat.Gold24, v => Zakat.Gold24 = v, recalc, 70) : karat == 21 ? MoneyBox(() => Zakat.Gold21, v => Zakat.Gold21 = v, recalc, 70) : MoneyBox(() => Zakat.Gold18, v => Zakat.Gold18 = v, recalc, 70);
            };
            karatDd.Selected += i => { karat = i == 0 ? 24 : i == 1 ? 21 : 18; goldUpdate(); }; goldUpdate();
            var gw = new WrapPanel { Margin = new Thickness(0, 3, 0, 3) }; gw.Children.Add(Muted(L.tr("دهب (جرام)"))); gw.Children.Add(karatDd); gw.Children.Add(goldFieldHolder);
            gw.Children.Add(Muted(L.trf("= ٢٤: %@ · ٢١: %@ · ١٨: %@", AR.Num(Zakat.Gold24, 1), AR.Num(Zakat.Gold21, 1), AR.Num(Zakat.Gold18, 1)), 10.5));
            goldBox.Children.Add(gw);
            goldBox.Children.Add(labeled(L.tr("سعر جرام الدهب ٢٤"), MoneyBox(() => Zakat.GoldPrice, v => Zakat.GoldPrice = v, recalc)));
            var recv = labeled(L.tr("ليك عند حد"), MoneyBox(() => Zakat.Receivables, v => Zakat.Receivables = v, recalc));
            var debts = labeled(L.tr("عليك ديون"), MoneyBox(() => Zakat.Debts, v => Zakat.Debts = v, recalc));
            sections["cash"] = cash; sections["gold"] = goldBox; sections["recv"] = recv; sections["debts"] = debts;
            var chips = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            var area = new StackPanel();
            var shown = new HashSet<string>();
            if (Zakat.Cash > 0) shown.Add("cash"); if (Zakat.GoldValue > 0 || Zakat.Gold24 + Zakat.Gold21 + Zakat.Gold18 > 0) shown.Add("gold"); if (Zakat.Receivables > 0) shown.Add("recv"); if (Zakat.Debts > 0) shown.Add("debts");
            var chipBtns = new Dictionary<string, PillButton>();
            Action rebuildArea = () =>
            {
                area.Children.Clear();
                foreach (var k in new[] { "cash", "gold", "recv", "debts" }) if (shown.Contains(k)) area.Children.Add(sections[k]);
                foreach (var kv in chipBtns) { /* restyle by recreating below */ }
            };
            var names = new Dictionary<string, string> { { "cash", L.tr("فلوس") }, { "gold", L.tr("دهب") }, { "recv", L.tr("ليك عند حد") }, { "debts", L.tr("ديون") } };
            foreach (var k in new[] { "cash", "gold", "recv", "debts" })
            {
                var key = k; var chipBtn = new PillButton(names[k], shown.Contains(k), k == "debts" ? AZ.Coral : AZ.Gold); chipBtns[k] = chipBtn;
                chipBtn.Click += () => { if (!shown.Remove(key)) shown.Add(key); c.Rebuild(); };
                chips.Children.Add(chipBtn);
            }
            rebuildArea();
            // due date: hijri day + month
            int dm = Zakat.DueMonth == 0 ? 1 : Zakat.DueMonth, dd = Zakat.DueDay == 0 ? 1 : Zakat.DueDay;
            var monthDd = new Dropdown(Hijri.MonthNames.ToList(), Zakat.DueMonth == 0 ? -1 : Zakat.DueMonth - 1, 100);
            var dayDd = new Dropdown(Enumerable.Range(1, 30).Select(i => AR.Num(i)).ToList(), Zakat.DueDay == 0 ? -1 : Zakat.DueDay - 1, 56);
            monthDd.Selected += i => { Zakat.DueMonth = i + 1; if (Zakat.DueDay == 0) Zakat.DueDay = 1; dueRefresh(); };
            dayDd.Selected += i => { Zakat.DueDay = i + 1; if (Zakat.DueMonth == 0) Zakat.DueMonth = 1; dueRefresh(); };
            var dueRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            dueRow.Children.Add(Muted(L.tr("ميعاد زكاتك (هجري)"))); dueRow.Children.Add(dayDd); dueRow.Children.Add(monthDd);
            var cur = new TextBox(); TextBox curBox; var curField = UI.Field(out curBox, Zakat.Currency, null, 70); curBox.TextChanged += (s, ev) => { Zakat.Currency = curBox.Text; recalc(); };
            dueRow.Children.Add(Muted(L.tr("العملة"))); dueRow.Children.Add(curField);

            var zk = UI.VStack(head, due, chips, area, new Border { Height = 1, Background = AZ.Line, Margin = new Thickness(0, 8, 0, 8) }, result, detail, dueRow);
            var card = UI.Card(zk, 14, new Thickness(14, 12, 14, 12), UI.Tint(AZ.Gold, 0.07), UI.Tint(AZ.Gold, 0.25));
            stack.Children.Add(card);
            return stack;
        }

        // ---------- rahim ----------
        static UIElement RahimPage(PageCtx c)
        {
            var stack = new StackPanel();
            var h = Content.RahimHadith[Math.Abs(DateTime.Now.DayOfYear) % Content.RahimHadith.Count];
            stack.Children.Add(InfoCard("🤝", L.tr("صلة الرحم"), h.Text, h.Source, AZ.Blue));
            if (Rahim.People.Count == 0)
            { var t = UI.Text(L.tr("ضيف أهلك وأحبابك… ونفكّرك بيهم بلطف"), 12, AZ.Muted); t.Margin = new Thickness(4, 2, 4, 10); stack.Children.Add(t); }
            foreach (var r in Rahim.People.ToList())
            {
                var rel = r;
                var g = new Grid { Margin = new Thickness(0) };
                g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBox nameBox; var nameField = UI.Field(out nameBox, rel.Name, null, 150); nameBox.TextChanged += (s, e) => { rel.Name = nameBox.Text; Rahim.Save(); };
                var freqs = Rahim.Frequencies.Select(Rahim.FreqTitle).ToList();
                var dd = new Dropdown(freqs, Math.Max(0, Array.IndexOf(Rahim.Frequencies, rel.EveryDays)), 90); dd.Selected += i => { rel.EveryDays = Rahim.Frequencies[i]; Rahim.Save(); };
                int? since = Rahim.DaysSince(rel);
                var info = UI.Text(since == null ? "" : since.Value == 0 ? L.tr("النهارده") : L.trf("من %@ يوم", AR.Num(since.Value)), 11, since.HasValue && since.Value >= rel.EveryDays ? AZ.Coral : AZ.Muted);
                info.VerticalAlignment = VerticalAlignment.Center; info.Margin = new Thickness(6, 0, 6, 0);
                var done = new PillButton(L.tr("وصلته ✓"), true); done.Click += () => { Rahim.MarkContacted(rel.Id); c.Rebuild(); };
                var del = new Border { Child = UI.Text("✕", 12, AZ.Muted), Padding = new Thickness(7, 4, 7, 4), Cursor = Cursors.Hand }; del.MouseLeftButtonUp += (s, e) => { Rahim.Remove(rel.Id); c.Rebuild(); };
                var row1 = new StackPanel { Orientation = Orientation.Horizontal }; row1.Children.Add(nameField); row1.Children.Add(dd); row1.Children.Add(info);
                var row2 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; row2.Children.Add(done); row2.Children.Add(del);
                g.Children.Add(row1); Grid.SetColumn(row2, 1); g.Children.Add(row2);
                var card = UI.Card(g, 12, new Thickness(10, 8, 10, 8)); card.Margin = new Thickness(0, 0, 0, 6); stack.Children.Add(card);
            }
            var add = new PillButton(L.tr("＋ ضيف حد"), true); add.Click += () => { Rahim.Add(); c.Rebuild(); }; add.HorizontalAlignment = HorizontalAlignment.Left; add.Margin = new Thickness(2, 6, 2, 0);
            stack.Children.Add(add);
            var idea = Rahim.IdeaRot.PickStr(Content.RahimIdeas);
            var tip = UI.Text(L.tr("فكرة: ") + idea, 11.5, AZ.Muted); tip.Margin = new Thickness(4, 10, 4, 0); stack.Children.Add(tip);
            return stack;
        }

        // ---------- himma ----------
        static UIElement Himma(PageCtx c)
        {
            var stack = new StackPanel();
            // Hifz
            var hv = new StackPanel();
            hv.Children.Add(UI.Text("📖  " + L.tr("خطة حفظ القرآن"), 13, Brushes.White, true));
            ((TextBlock)hv.Children[0]).FontFamily = AZ.Emoji;
            var sentence = new WrapPanel { Margin = new Thickness(0, 8, 0, 6) };
            sentence.Children.Add(Muted(L.tr("عاوز أحفظ")));
            var goalDd = new Dropdown(Hifz.Goals.Select(g => Hifz.GoalTitle(g.Key)).ToList(), Hifz.Goals.FindIndex(g => g.Key == Hifz.Goal), 100);
            goalDd.Selected += i => { Hifz.Goal = Hifz.Goals[i].Key; c.Rebuild(); };
            var durDd = new Dropdown(Hifz.Months.Select(Hifz.MonthsTitle).ToList(), Array.IndexOf(Hifz.Months, Hifz.DurationMonths), 90);
            durDd.Selected += i => { Hifz.DurationMonths = Hifz.Months[i]; c.Rebuild(); };
            sentence.Children.Add(goalDd); sentence.Children.Add(Muted(L.tr("في"))); sentence.Children.Add(durDd);
            hv.Children.Add(sentence);
            if (Hifz.HasPlan)
            {
                var line = new WrapPanel();
                line.Children.Add(Muted(L.tr("وردك كل يوم:"), 12)); var big = UI.Text(Hifz.LinesText(Hifz.LinesPerDay), 18, AZ.Lime, true); big.Margin = new Thickness(4, 0, 10, 0); line.Children.Add(big);
                var logBtn = new PillButton(Hifz.DoneToday ? L.tr("حفظت النهارده ✓") : L.tr("حفظت وردي النهارده"), !Hifz.DoneToday); logBtn.Enabled = !Hifz.DoneToday; logBtn.Click += () => { Hifz.LogToday(); c.Rebuild(); };
                line.Children.Add(logBtn); hv.Children.Add(line);
                var bar = new LiveBar(AZ.AccentGradient); bar.Margin = new Thickness(0, 8, 0, 4); bar.Set(Hifz.Progress); hv.Children.Add(bar);
                var f = Hifz.FinishDate;
                hv.Children.Add(UI.Text(L.trf("حفظت %@ من %@ صفحة", AR.Num((int)Hifz.Memorized), AR.Num((int)Hifz.Total)) + (f.HasValue ? "  ·  " + L.trf("هتختم إن شاء الله في %@", AR.MonthYear(f.Value)) : ""), 10.5, AZ.Muted));
            }
            else hv.Children.Add(UI.Text(L.tr("اختار عاوز تحفظ إيه وفي قد إيه… والأداة تحسبلك وردك كل يوم"), 11, AZ.Muted));
            var hc = UI.Card(hv, 14, new Thickness(14, 12, 14, 12)); hc.Margin = new Thickness(0, 0, 0, 8); stack.Children.Add(hc);

            // Umrah
            var uv = new StackPanel();
            var uh = UI.Text("🕋  " + L.tr("حصّالة العمرة"), 13, Brushes.White, true); uh.FontFamily = AZ.Emoji; uv.Children.Add(uh);
            var result = UI.Text("", 13, AZ.Gold, true); var small = UI.Text("", 10.5, AZ.Muted); var ubar = new LiveBar(AZ.Gold);
            Action recalc = () =>
            {
                if (Umrah.Cost <= 0) { result.Text = L.tr("اكتب تكلفة العمرة تقريبًا… والأداة تحسبلك إمتى تطلع"); result.Foreground = AZ.Muted; small.Text = ""; ubar.Set(0); return; }
                if (Umrah.Saved >= Umrah.Cost) { result.Text = L.tr("المبلغ اكتمل… جاهز للعمرة، تقبّل الله"); result.Foreground = AZ.Lime; }
                else if (Umrah.Eta.HasValue) { result.Text = L.trf("هتطلع العمرة إن شاء الله في %@", AR.MonthYear(Umrah.Eta.Value)) + "  " + L.trf("(بعد %@ شهر)", AR.Num(Umrah.MonthsLeft.Value)); result.Foreground = AZ.Gold; }
                else { result.Text = L.tr("اكتب هتحوّش كام كل شهر… ونقولك إمتى تطلع إن شاء الله"); result.Foreground = AZ.Muted; }
                ubar.Set(Umrah.Progress);
                small.Text = L.trf("معاك %@٪ من المبلغ · باقي %@ %@", AR.Num((int)(Umrah.Progress * 100)), AR.Money(Math.Max(0, Umrah.Cost - Umrah.Saved)), Zakat.Currency);
            };
            var us = new WrapPanel { Margin = new Thickness(0, 8, 0, 6) };
            us.Children.Add(Muted(L.tr("العمرة هتكلّف"))); us.Children.Add(MoneyBox(() => Umrah.Cost, v => Umrah.Cost = v, recalc, 80));
            us.Children.Add(Muted(L.tr("ومعايا"))); us.Children.Add(MoneyBox(() => Umrah.Saved, v => Umrah.Saved = v, recalc, 80));
            us.Children.Add(Muted(L.tr("وهحوّش كل شهر"))); us.Children.Add(MoneyBox(() => Umrah.Monthly, v => Umrah.Monthly = v, recalc, 80));
            uv.Children.Add(us); uv.Children.Add(result); ubar.Margin = new Thickness(0, 8, 0, 4); uv.Children.Add(ubar); uv.Children.Add(small);
            var addBtn = new PillButton(L.tr("حوّشت مبلغ الشهر"), true, AZ.Gold); addBtn.HorizontalAlignment = HorizontalAlignment.Left; addBtn.Margin = new Thickness(0, 8, 0, 0);
            addBtn.Click += () => { Umrah.Saved += Umrah.Monthly; c.Rebuild(); };
            if (Umrah.Monthly > 0 && Umrah.Saved < Umrah.Cost) uv.Children.Add(addBtn);
            recalc();
            stack.Children.Add(UI.Card(uv, 14, new Thickness(14, 12, 14, 12), UI.Tint(AZ.Gold, 0.08), UI.Tint(AZ.Gold, 0.25)));
            return stack;
        }

        // ---------- report ----------
        static UIElement Report(PageCtx c)
        {
            var stack = new StackPanel(); var e = c.Engine; var today = e.LocalNow.Date;
            int back = ((int)today.DayOfWeek + 1) % 7;            // Sat=0 … Fri=6
            var weekStart = today.AddDays(-back);
            stack.Children.Add(UI.Text(L.tr("أسبوعك"), 13, AZ.Gold, true));
            var grid = new Grid { Margin = new Thickness(0, 8, 0, 8) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            for (int d = 0; d < 7; d++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int r = 0; r < 6; r++) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(r == 0 ? 24 : 26) });
            string[] days = { "السبت", "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة" };
            string[] en = { "Sat", "Sun", "Mon", "Tue", "Wed", "Thu", "Fri" };
            for (int d = 0; d < 7; d++)
            {
                var date = weekStart.AddDays(d); bool isToday = date == today;
                var t = UI.Text(Lang.En ? en[d] : L.tr(days[d]), 10.5, isToday ? AZ.Lime : AZ.Muted, isToday, TextWrapping.NoWrap); t.HorizontalAlignment = HorizontalAlignment.Center;
                Grid.SetColumn(t, d + 1); grid.Children.Add(t);
            }
            for (int pi = 0; pi < 5; pi++)
            {
                var p = Prayers.Fard[pi];
                var name = UI.Text(p.Arabic(), 11.5, Brushes.White, false, TextWrapping.NoWrap); name.VerticalAlignment = VerticalAlignment.Center; Grid.SetRow(name, pi + 1); grid.Children.Add(name);
                for (int d = 0; d < 7; d++)
                {
                    var date = weekStart.AddDays(d); string st = date > today ? "" : PrayerLog.Status(date, p);
                    var dot = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                        Background = st == "prayed" ? AZ.Lime : st == "emergency" ? UI.Tint(AZ.Coral, 0.8) : AZ.Soft };
                    Grid.SetRow(dot, pi + 1); Grid.SetColumn(dot, d + 1); grid.Children.Add(dot);
                }
            }
            stack.Children.Add(UI.Card(grid, 14, new Thickness(12, 8, 12, 6)));
            int streak = PrayerLog.Streak(e.LocalNow);
            var sl = UI.Text(streak > 0 ? L.trf("%@ أيام متتالية ما فاتتكش صلاة — الحمد لله", AR.Num(streak)) : L.tr("ابدأ سلسلتك النهارده… خمس صلوات في وقتها"), 12, AZ.Lime, true); sl.Margin = new Thickness(4, 8, 4, 8);
            stack.Children.Add(sl);

            // month heatmap
            stack.Children.Add(UI.Text(L.tr("الشهر"), 13, AZ.Gold, true));
            var first = new DateTime(today.Year, today.Month, 1); int dim = DateTime.DaysInMonth(today.Year, today.Month);
            int offset = ((int)first.DayOfWeek + 1) % 7;
            var mg = new UniformGrid { Columns = 7, Margin = new Thickness(0, 8, 0, 6) };
            for (int i = 0; i < offset; i++) mg.Children.Add(new Border { Height = 24 });
            for (int d = 1; d <= dim; d++)
            {
                var date = new DateTime(today.Year, today.Month, d); int n = date > today ? -1 : PrayerLog.Prayed(date).Count;
                var cell = new Border { Height = 24, CornerRadius = new CornerRadius(6), Margin = new Thickness(2),
                    Background = n < 0 ? AZ.Softer : n == 0 ? AZ.Soft : UI.Tint(AZ.Lime, 0.18 + 0.82 * n / 5.0),
                    BorderBrush = date == today ? AZ.Lime : Brushes.Transparent, BorderThickness = new Thickness(1),
                    Child = new TextBlock { Text = AR.Num(d), FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = n >= 3 ? AZ.Navy : AZ.Muted, FontFamily = AZ.Ui } };
                mg.Children.Add(cell);
            }
            stack.Children.Add(UI.Card(mg, 14, new Thickness(10, 6, 10, 6)));
            var extra = UI.Text(L.trf("آخر ٣٠ يوم: الضحى %@ · القيام %@ · الصدقة %@", AR.Num(NaflInfo.Count(Nafl.Duha, 30)), AR.Num(NaflInfo.Count(Nafl.Qiyam, 30)), AR.Num(SadaqaLog.Count(30))), 11, AZ.Muted);
            extra.Margin = new Thickness(4, 8, 4, 2); stack.Children.Add(extra);
            return stack;
        }
    }
}
