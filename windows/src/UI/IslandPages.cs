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
        public Action<MorningEvening.Kind> OpenReader; public Func<bool> HadithOpen; public Action<bool> SetHadithOpen; public string OwedText; public PrayerEngine Engine; public IslandActions Actions; public List<Action> Tickers; public Action Rebuild; public Action<Alert> Show;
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
    public static partial class Pages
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
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ic = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = UI.Tint(tint, 0.15), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 11, 0),
                Child = new TextBlock { Text = icon, FontFamily = AZ.Emoji, FontSize = 16, Foreground = tint, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            g.Children.Add(ic);
            var col = new StackPanel(); Grid.SetColumn(col, 1);
            col.Children.Add(UI.Text(title, 12.5, tint, true));
            if (!string.IsNullOrEmpty(text)) { var t = UI.Text(text, 12.5, Ink.Text); t.Margin = new Thickness(0, 2, 0, 0); col.Children.Add(t); }
            if (!string.IsNullOrEmpty(source)) { var s = UI.Text(source, 10.5, AZ.Muted); s.Margin = new Thickness(0, 2, 0, 0); col.Children.Add(s); }
            if (buttons.Length > 0)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                foreach (var b in buttons) row.Children.Add(b);
                Grid.SetColumn(row, 2); g.Children.Add(row);
            }
            g.Children.Add(col);
            var card = UI.Card(g, 14, new Thickness(12, 10, 12, 10)); card.Margin = new Thickness(0, 0, 0, 8);
            return card;
        }
        static PillButton Pill(string label, Action a, bool primary = false, Brush tint = null)
        { var b = new PillButton(label, primary, tint); b.Click += a; return b; }
        static void OpenUrl(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }

        internal static Border MoneyBox(Func<double> get, Action<double> set, Action changed, double width = 90)
        {
            TextBox tb; var box = UI.Field(out tb, get() == 0 ? "" : AR.Digits(Math.Round(get(), 2).ToString(System.Globalization.CultureInfo.InvariantCulture)), null, width, true);
            tb.TextAlignment = Lang.En ? TextAlignment.Left : TextAlignment.Right; tb.FlowDirection = FlowDirection.LeftToRight;
            tb.TextChanged += (s, e) => { set(UI.ParseNum(tb.Text)); if (changed != null) changed(); };
            return box;
        }
        internal static TextBlock Muted(string s, double size = 11.5) { var t = UI.Text(s, size, AZ.Muted); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(3, 0, 3, 0); return t; }

        // ---------- giving ----------
        static UIElement Giving(PageCtx c)
        {
            var stack = new StackPanel(); var e = c.Engine;
            // sadaqa
            bool gave = SadaqaLog.Gave(); var m = SadaqaLog.Rot.Pick(SadaqaLog.Motivation);
            var sadaqa = InfoCard("🤲", gave ? L.tr("طلّعت صدقة النهارده ✓ تقبّل الله") : L.tr("صدقة النهارده"), m.Text, m.Source, AZ.Gold);
            var srow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            if (!gave) srow.Children.Add(Pill(L.tr("طلّعت ✓"), () => { SadaqaLog.MarkGiven(); c.Rebuild(); }, true, AZ.Gold));
            srow.Children.Add(Pill(L.tr("صدقة من غير فلوس"), () => { var f = SadaqaLog.FreeRot.Pick(SadaqaLog.FreeIdeas); c.Show(new Alert { Kind = "free", Icon = "🤲", Tint = AZ.Gold, Title = L.tr("صدقة من غير فلوس"), Text = f.Text, Source = f.Source, Seconds = 9 }); }, false, AZ.Gold));
            srow.Children.Add(Muted(L.trf("%@/٧ أيام", AR.Num(SadaqaLog.Count(7)))));
            Grid.SetColumn(srow, 2); ((Grid)sadaqa.Child).Children.Add(srow);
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
        // ---------- report ----------
    }
}
