using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AZItqan
{
    /// <summary>«همّتي» (Himma.swift + WirdNotch.swift): the daily Quran portion with its setup right there, the memorisation plan and the Umrah box,
    /// each with a way to take back a mistaken tap and to start over.</summary>
    public static partial class Pages
    {
        static bool wirdManage;
        /// <summary>True while a setup is open: the island stays open so typing a name isn't lost to a drifting pointer.</summary>
        public static bool KeepIslandOpen { get { return wirdManage; } }

        static FrameworkElement UndoLink(Action act)
        {
            var b = UI.Round(new Border { Padding = new Thickness(9, 3, 9, 4), Background = Ink.Wash(0.07), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0),
                Child = UI.Text("↶  " + L.tr("تراجع"), 10.5, Ink.Muted, true, TextWrapping.NoWrap) });
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; act(); };
            return b;
        }

        /// <summary>«ابدأ من الأول»: asks for a second tap, so nothing is wiped by accident.</summary>
        static FrameworkElement ResetLink(Action act)
        {
            bool armed = false;
            var t = UI.Text("🗑  " + L.tr("ابدأ من الأول"), 10, Ink.Muted, false, TextWrapping.NoWrap, AZ.Emoji); t.Cursor = Cursors.Hand; t.HorizontalAlignment = HorizontalAlignment.Right;
            DispatcherTimer back = null;
            t.MouseLeftButtonUp += (s, e) =>
            {
                if (armed) { act(); return; }
                armed = true; t.Text = "🗑  " + L.tr("اضغط تاني للتأكيد"); t.Foreground = AZ.B(0xE5484D);
                if (back == null) { back = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; back.Tick += (a, b) => { back.Stop(); armed = false; t.Text = "🗑  " + L.tr("ابدأ من الأول"); t.Foreground = Ink.Muted; }; }
                back.Stop(); back.Start();
            };
            return t;
        }

        static Border LabeledRow(string label, UIElement control)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = UI.Text(label, 11.5, Ink.Text); l.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(l);
            var fe = control as FrameworkElement; if (fe != null) fe.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1); g.Children.Add(control);
            return new Border { Child = g, Margin = new Thickness(0, 0, 0, 10) };
        }

        static UIElement Himma(PageCtx c)
        {
            var stack = new StackPanel();
            stack.Children.Add(WirdPanel(c));
            if (!wirdManage) { stack.Children.Add(HifzCard(c)); stack.Children.Add(UmrahCard(c)); }
            return stack;
        }

        // ---------- the daily Quran portion ----------
        static FrameworkElement WirdPanel(PageCtx c)
        {
            var s = AppSettings.I;
            if (wirdManage) return WirdSetup(c, s);
            QuranWird.Refresh();
            bool done = QuranWird.DoneToday; int pages = s.WirdPages;
            var icon = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = AZ.B(Ink.AccentHex, 0.13), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "📖", FontFamily = AZ.Emoji, FontSize = 14, Foreground = Ink.Accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var t1 = UI.Semi(done ? L.tr("قرأت وردك ✓") : L.trf("وردك: %@ صفحات", AR.Num(pages)), 12.5); t1.TextWrapping = TextWrapping.NoWrap;
            var t2 = UI.Text(L.trf("من صفحة %@ لـ %@", AR.Num(QuranWird.Page), AR.Num(QuranWird.RangeTo(pages))), 9.5, Ink.Muted, false, TextWrapping.NoWrap);
            var texts = UI.VStack(t1, t2); texts.VerticalAlignment = VerticalAlignment.Center;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!done)
            {
                var read = UI.Round(new Border { Padding = new Thickness(10, 3, 10, 4), Background = Ink.AccentGradient, Cursor = Cursors.Hand, Child = UI.Text(L.tr("قرأت"), 10.5, Ink.OnAccent, true, TextWrapping.NoWrap) });
                read.MouseLeftButtonUp += (e, a) => { QuranWird.MarkRead(pages); c.Rebuild(); };
                buttons.Children.Add(read);
            }
            else buttons.Children.Add(UndoLink(() => { QuranWird.UndoToday(pages); c.Rebuild(); }));
            var manage = ManageButton(4, () => { wirdManage = true; c.Rebuild(); }); manage.Margin = new Thickness(6, 0, 0, 0); buttons.Children.Add(manage);
            var card = Box(ThreeColumns(icon, texts, buttons), null, 0, null); card.Margin = new Thickness(0, 0, 0, 8);
            return card;
        }

        /// <summary>The labelled way into a tab's setup.</summary>
        static FrameworkElement ManageButton(int macTab, Action act)
        {
            uint col = IslandTheme.Section(macTab);
            var b = UI.Round(new Border { Padding = new Thickness(10, 4, 10, 5), Background = AZ.B(col, 0.14), BorderBrush = AZ.B(col, 0.4), BorderThickness = new Thickness(0.6), Cursor = Cursors.Hand,
                Child = UI.Text("⚙  " + L.tr("إعداد"), 10.5, AZ.B(col), true, TextWrapping.NoWrap, AZ.Emoji) });
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; act(); };
            return b;
        }

        static FrameworkElement WirdSetup(PageCtx c, AppSettings s)
        {
            var card = new StackPanel();
            // header: title · done
            var head = new Grid { Margin = new Thickness(4, 0, 4, 8) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var gear = UI.Text("⚙", 12, AZ.B(IslandTheme.Section(4)), true, TextWrapping.NoWrap, AZ.Emoji); gear.Margin = new Thickness(0, 0, 8, 0); gear.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(gear);
            var title = UI.Semi(L.tr("إعداد الورد اليومي"), 13); title.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(title, 1); head.Children.Add(title);
            var ok = UI.Round(new Border { Padding = new Thickness(14, 4, 14, 5), Background = Ink.AccentGradient, Cursor = Cursors.Hand, Child = UI.Text(L.tr("تم ✓"), 11, Ink.OnAccent, true, TextWrapping.NoWrap) });
            ok.MouseLeftButtonUp += (e, a) => { wirdManage = false; c.Rebuild(); };
            Grid.SetColumn(ok, 2); head.Children.Add(ok);
            card.Children.Add(head);

            var body = new StackPanel();
            body.Children.Add(LabeledRow(L.tr("وردي كل يوم"), W.Stepper(s.WirdPages, 1, 40, 1, v => AR.Num(v) + " " + L.tr("صفحة"), v => { s.WirdPages = v; c.Rebuild(); })));
            body.Children.Add(LabeledRow(L.tr("أنا واقف عند صفحة"), W.Stepper(QuranWird.Page, 1, QuranWird.TotalPages, 1, v => AR.Num(v), v => { QuranWird.Page = v; c.Rebuild(); })));
            var afterLabel = UI.Text(L.tr("فكّرني بعد صلاة"), 11.5, Ink.Text); afterLabel.Margin = new Thickness(0, 0, 0, 6); body.Children.Add(afterLabel);
            var chips = new UniformGrid { Rows = 1, Margin = new Thickness(-2.5, 0, -2.5, 10) };
            foreach (var p in Prayers.Fard)
            {
                var pp = p; var chip = Chip(p.Arabic(), s.WirdAfter == p.Key(), Ink.AccentHex, () => { s.WirdAfter = pp.Key(); c.Rebuild(); }); chip.Margin = new Thickness(2.5, 0, 2.5, 0); chips.Children.Add(chip);
            }
            body.Children.Add(chips);
            body.Children.Add(LabeledRow(L.tr("تذكير بالورد اليومي في النوتش"), W.Tog(s.WirdEnabled, v => s.WirdEnabled = v)));
            int days = (int)Math.Ceiling(QuranWird.TotalPages / (double)Math.Max(1, s.WirdPages));
            var n = UI.Text(L.trf("بالمعدل ده هتختم كل %@ يوم تقريبًا بإذن الله", AR.Num(days)), 10.5, Ink.Accent); n.Margin = new Thickness(0, 0, 0, 8); body.Children.Add(n);
            body.Children.Add(ResetLink(() => { QuranWird.Reset(); c.Rebuild(); }));
            card.Children.Add(new Border { Child = body, Padding = new Thickness(12), CornerRadius = new CornerRadius(UI.R), Background = Ink.Card });
            return card;
        }

        // ---------- memorisation ----------
        static FrameworkElement ProgressBar(double progress, Brush fill, double top)
        {
            var bar = new LiveBar(fill, 5) { Margin = new Thickness(0, top, 0, 4) }; bar.Set(progress); return bar;
        }

        static FrameworkElement HifzCard(PageCtx c)
        {
            var hv = new StackPanel();
            var head = UI.Semi("📖  " + L.tr("خطة حفظ القرآن"), 12.5); head.FontFamily = AZ.Emoji; hv.Children.Add(head);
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
                var line = new Grid();
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var l1 = Muted(L.tr("وردك كل يوم:"), 12); l1.VerticalAlignment = VerticalAlignment.Center; line.Children.Add(l1);
                var big = UI.Text(Hifz.LinesText(Hifz.LinesPerDay), 16, Ink.Accent, true, TextWrapping.NoWrap); big.Margin = new Thickness(4, 0, 6, 0); big.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(big, 1); line.Children.Add(big);
                bool done = Hifz.DoneToday;
                var log = UI.Round(new Border { Padding = new Thickness(10, 3, 10, 4), Cursor = done ? Cursors.Arrow : Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                    Background = done ? Ink.Wash(0.08) : (Brush)Ink.AccentGradient, Child = UI.Text(done ? L.tr("حفظت النهارده ✓") : L.tr("حفظت وردي النهارده"), 10.5, done ? Ink.Accent : Ink.OnAccent, true, TextWrapping.NoWrap) });
                if (!done) log.MouseLeftButtonUp += (e, a) => { Hifz.LogToday(); c.Rebuild(); };
                var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; right.Children.Add(log);
                if (done) right.Children.Add(UndoLink(() => { Hifz.UndoToday(); c.Rebuild(); }));
                Grid.SetColumn(right, 3); line.Children.Add(right);
                hv.Children.Add(line);
                hv.Children.Add(ProgressBar(Hifz.Progress, Ink.AccentGradient, 8));
                var f = Hifz.FinishDate;
                var stats = new Grid(); stats.ColumnDefinitions.Add(new ColumnDefinition()); stats.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                stats.Children.Add(UI.Text(L.trf("حفظت %@ من %@ صفحة", AR.Num((int)Hifz.Memorized), AR.Num((int)Hifz.Total)), 10.5, Ink.Muted, false, TextWrapping.NoWrap));
                if (f.HasValue) { var fin = UI.Text(L.trf("هتختم إن شاء الله في %@", AR.MonthYear(f.Value)), 10.5, Ink.Gold, false, TextWrapping.NoWrap); Grid.SetColumn(fin, 1); stats.Children.Add(fin); }
                hv.Children.Add(stats);
                var reset = ResetLink(() => { Hifz.Reset(); c.Rebuild(); }); reset.HorizontalAlignment = HorizontalAlignment.Right; reset.Margin = new Thickness(0, 6, 0, 0); hv.Children.Add(reset);
            }
            else hv.Children.Add(UI.Text(L.tr("اختار عاوز تحفظ إيه وفي قد إيه… والأداة تحسبلك وردك كل يوم"), 10.5, Ink.Muted));
            var bg = new LinearGradientBrush(AZ.C(Ink.AccentHex, 0.08), Ink.WashC(0.03), 45); bg.Freeze();
            var hc = Box(hv, bg, 0, null); hc.Padding = new Thickness(10); hc.Margin = new Thickness(0, 0, 0, 8);
            return hc;
        }

        // ---------- Umrah ----------
        static FrameworkElement UmrahCard(PageCtx c)
        {
            var uv = new StackPanel();
            var uh = UI.Semi("🕋  " + L.tr("حصّالة العمرة"), 12.5); uh.FontFamily = AZ.Emoji; uv.Children.Add(uh);
            var result = UI.Text("", 13, Ink.Gold, true); var small = UI.Text("", 10.5, Ink.Muted); var ubar = new LiveBar(Ink.GoldGradient, 5);
            Action recalc = () =>
            {
                if (Umrah.Cost <= 0) { result.Text = L.tr("اكتب تكلفة العمرة تقريبًا… والأداة تحسبلك إمتى تطلع"); result.Foreground = Ink.Muted; result.FontSize = 10.5; small.Text = ""; ubar.Set(0); return; }
                result.FontSize = 13;
                if (Umrah.Saved >= Umrah.Cost) { result.Text = L.tr("المبلغ اكتمل… جاهز للعمرة، تقبّل الله"); result.Foreground = Ink.Accent; }
                else if (Umrah.Eta.HasValue) { result.Text = L.trf("هتطلع العمرة إن شاء الله في %@", AR.MonthYear(Umrah.Eta.Value)) + "  " + L.trf("(بعد %@ شهر)", AR.Num(Umrah.MonthsLeft.Value)); result.Foreground = Ink.Gold; }
                else { result.Text = L.tr("اكتب هتحوّش كام كل شهر… ونقولك إمتى تطلع إن شاء الله"); result.Foreground = Ink.Muted; result.FontSize = 11; }
                ubar.Set(Umrah.Progress);
                small.Text = L.trf("معاك %@٪ من المبلغ · باقي %@ %@", AR.Num((int)(Umrah.Progress * 100)), AR.Money(Math.Max(0, Umrah.Cost - Umrah.Saved)), Zakat.Currency);
            };
            var us = new WrapPanel { Margin = new Thickness(0, 8, 0, 6) };
            us.Children.Add(Muted(L.tr("العمرة هتكلّف"))); us.Children.Add(MoneyBox(() => Umrah.Cost, v => Umrah.Cost = v, recalc, 46));
            us.Children.Add(Muted(L.tr("ومعايا"))); us.Children.Add(MoneyBox(() => Umrah.Saved, v => Umrah.Saved = v, recalc, 46));
            us.Children.Add(Muted(L.tr("وهحوّش كل شهر"))); us.Children.Add(MoneyBox(() => Umrah.Monthly, v => Umrah.Monthly = v, recalc, 46));
            uv.Children.Add(us); uv.Children.Add(result); ubar.Margin = new Thickness(0, 8, 0, 4); uv.Children.Add(ubar); uv.Children.Add(small);
            var addBtn = new PillButton(L.tr("حوّشت مبلغ الشهر"), true, AZ.Gold); addBtn.HorizontalAlignment = HorizontalAlignment.Left; addBtn.Margin = new Thickness(0, 8, 0, 0);
            addBtn.Click += () => { Umrah.Saved += Umrah.Monthly; c.Rebuild(); };
            if (Umrah.Monthly > 0 && Umrah.Saved < Umrah.Cost) uv.Children.Add(addBtn);
            if (Umrah.Cost > 0) { var reset = ResetLink(() => { Umrah.Reset(); c.Rebuild(); }); reset.Margin = new Thickness(0, 6, 0, 0); uv.Children.Add(reset); }
            recalc();
            var bg = new LinearGradientBrush(AZ.C(Ink.GoldHex, 0.10), Ink.WashC(0.03), 45); bg.Freeze();
            var uc = Box(uv, bg, 0, null); uc.Padding = new Thickness(10); uc.Margin = new Thickness(0, 0, 0, 8);
            return uc;
        }
    }
}
