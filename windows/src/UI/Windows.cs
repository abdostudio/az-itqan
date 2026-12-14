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
    /// <summary>Shared building blocks for the dark app windows.</summary>
    static class W
    {
        public static TextBlock Title(string s) { var t = UI.Text(s, 20, AZ.Gold, true); t.Margin = new Thickness(0, 0, 0, 4); return t; }
        public static TextBlock Section(string s) { var t = UI.Text(s, 13, AZ.Lime, true); t.Margin = new Thickness(2, 16, 2, 6); return t; }
        public static Border Row(string label, UIElement control, string hint = null)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            left.Children.Add(UI.Text(label, 13, Ink.Text));
            if (hint != null) left.Children.Add(UI.Text(hint, 10.5, AZ.Muted));
            g.Children.Add(left);
            var fe = control as FrameworkElement; if (fe != null) { fe.VerticalAlignment = VerticalAlignment.Center; }
            Grid.SetColumn(control, 1); g.Children.Add(control);
            return new Border { Child = g, Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 5), CornerRadius = new CornerRadius(UI.R), Background = AZ.Softer, BorderBrush = AZ.Line, BorderThickness = new Thickness(0.7) };
        }
        public static StackPanel Stepper(int value, int min, int max, int step, Func<int, string> fmt, Action<int> set)
        {
            int v = value; var lbl = UI.Text(fmt(v), 13, Ink.Text, true, TextWrapping.NoWrap); lbl.MinWidth = 66; lbl.TextAlignment = TextAlignment.Center; lbl.VerticalAlignment = VerticalAlignment.Center;
            Func<string, Border> btn = s => new Border { Child = UI.Text(s, 15, AZ.Lime, true), Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = AZ.Soft, Cursor = Cursors.Hand };
            var minus = btn("−"); var plus = btn("+");
            ((TextBlock)minus.Child).HorizontalAlignment = HorizontalAlignment.Center; ((TextBlock)minus.Child).VerticalAlignment = VerticalAlignment.Center;
            ((TextBlock)plus.Child).HorizontalAlignment = HorizontalAlignment.Center; ((TextBlock)plus.Child).VerticalAlignment = VerticalAlignment.Center;
            minus.MouseLeftButtonUp += (s, e) => { v = Math.Max(min, v - step); lbl.Text = fmt(v); set(v); };
            plus.MouseLeftButtonUp += (s, e) => { v = Math.Min(max, v + step); lbl.Text = fmt(v); set(v); };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight };
            sp.Children.Add(minus); sp.Children.Add(lbl); sp.Children.Add(plus); return sp;
        }
        public static Func<int, string> Min() { return v => v == 0 ? L.tr("مقفول") : L.trf("%@ دقيقة", AR.Num(v)); }
        public static Func<int, string> Plain() { return v => AR.Num(v); }
        public static Toggle Tog(bool v, Action<bool> set) { var t = new Toggle(v); t.Changed += set; return t; }
        public static Window Make(string title, double w, double h, UIElement content, bool resizable = false)
        {
            var win = UI.DarkWindow(title, w, h, resizable);
            var sv = UI.Scroll(content); sv.Padding = new Thickness(0, 0, 6, 0);
            var g = new Grid { Margin = new Thickness(22, 18, 16, 18) }; g.Children.Add(sv); win.Content = g;
            return win;
        }
        public static void Open(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }
    }

    // =========================================================================== Journal
    public sealed class JournalWindow : Window
    {
        public JournalWindow()
        {
            Title = L.tr("يومياتي") + " — AZ Itqan"; Width = 560; Height = 740; MaxHeight = SystemParameters.WorkArea.Height - 8; MaxWidth = SystemParameters.WorkArea.Width - 8; Background = AZ.DeepGradient; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; SourceInitialized += (a, b) => Native.DarkTitleBar(this);
            Closing += (a, c) => { c.Cancel = true; Hide(); };
        }
        public void ShowIt() { Background = AZ.DeepGradient; Build(); if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }

        void Build()
        {
            var e = Journal.Entry(DateTime.Now); var p = new StackPanel();
            p.Children.Add(W.Title(L.tr("يومياتي")));
            p.Children.Add(UI.Text(L.tr("السجل ده على جهازك بس، ومحدش بيشوفه غيرك"), 11, AZ.Muted));
            TextBox ay, rd, du; var ayF = Multi(out ay, e.Ayah); var duF = Multi(out du, e.DuaSelf);
            p.Children.Add(Q("📖 " + L.tr("إيه الآية اللي لمستك النهارده؟"), ayF));
            p.Children.Add(Q("🕌 " + L.tr("قريت بإيه في صلاتك النهارده؟"), null));
            var chips = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) }; var picked = new HashSet<string>(e.Surahs);
            foreach (var sName in AZItqan.Content.SurahChips)
            {
                string name = sName; var b = new PillButton(AZItqan.Content.SurahDisplay(name), picked.Contains(name), AZ.Gold, 11.5);
                b.Click += () => { if (!picked.Remove(name)) picked.Add(name); b.Opacity = 1; b.Background = picked.Contains(name) ? AZ.B(Ink.GoldHex, 0.45) : UI.Tint(AZ.Gold, 0.12); };
                if (picked.Contains(name)) b.Background = AZ.B(Ink.GoldHex, 0.45);
                chips.Children.Add(b);
            }
            p.Children.Add(chips);
            var rdF = Multi(out rd, e.ReadNext); p.Children.Add(rdF);
            p.Children.Add(Q("🤲 " + L.tr("دعيت بإيه النهارده؟"), duF));
            var saved = UI.Text("", 12, AZ.Lime, true);
            var save = new PillButton(L.tr("احفظ"), true); save.HorizontalAlignment = HorizontalAlignment.Left; save.Padding = new Thickness(24, 8, 24, 8); save.Margin = new Thickness(0, 12, 0, 0);
            save.Click += () => { Journal.Save(new JournalEntry { Ayah = ay.Text, ReadNext = rd.Text, DuaSelf = du.Text, Surahs = picked.ToList() }, DateTime.Now); saved.Text = L.tr("اتحفظت ✓ تقبّل الله"); };
            p.Children.Add(save); saved.Margin = new Thickness(2, 6, 0, 0); p.Children.Add(saved);

            // the week, with earlier weeks and a tap on a day to read it (re-rendered on its own so unsaved text is kept)
            var weekHost = new ContentControl(); Action renderWeek = null;
            renderWeek = () => weekHost.Content = JournalWeek.Build(renderWeek);
            JournalWeek.Reset(); renderWeek(); p.Children.Add(weekHost);
            var sug = Journal.Suggestion(); if (sug != null) { var t = UI.Text("💡 " + sug, 12, AZ.Lime); t.Margin = new Thickness(2, 12, 2, 0); p.Children.Add(t); }            var sv = UI.Scroll(p); var g = new Grid { Margin = new Thickness(22, 18, 16, 18) }; g.Children.Add(sv); Content = g;
        }
        static UIElement Q(string title, UIElement field)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 14, 0, 0) }; var t = UI.Text(title, 13.5, Ink.Text, true); t.FontFamily = AZ.Emoji; sp.Children.Add(t);
            if (field != null) { ((FrameworkElement)field).Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(field); }
            return sp;
        }
        static Border Multi(out TextBox tb, string text)
        {
            var f = UI.Field(out tb, text, null); tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.MinHeight = 44; tb.MaxHeight = 120; tb.VerticalContentAlignment = VerticalAlignment.Top;
            tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; return f;
        }
    }

    // =========================================================================== Guide
    public sealed class GuideWindow : Window
    {
        public GuideWindow()
        {
            Title = L.tr("إزاي أصلّي صح؟") + " — AZ Itqan"; Width = 780; Height = 800; MaxHeight = SystemParameters.WorkArea.Height - 8; MaxWidth = SystemParameters.WorkArea.Width - 8; Background = AZ.DeepGradient; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; SourceInitialized += (a, b) => Native.DarkTitleBar(this);
            Closing += (a, c) => { c.Cancel = true; Hide(); Content = null; };   // dropping the content stops the figure animations
        }
        public void ShowIt()
        {
            Background = AZ.DeepGradient;
            var p = new StackPanel();
            var t = UI.Text(L.tr("إزاي أصلّي صح؟"), 24, AZ.Gold, true); t.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(t);
            var q = UI.Text(L.tr("«صلّوا كما رأيتموني أصلّي» — رواه البخاري"), 12.5, AZ.Muted); q.HorizontalAlignment = HorizontalAlignment.Center; q.Margin = new Thickness(0, 4, 0, 14); p.Children.Add(q);
            var grid = new UniformGrid { Columns = 2 };
            for (int i = 0; i < Content_.Tips.Count; i++)
            {
                var tip = Content_.Tips[i];
                var fig = new PrayerFigure(PrayerFigure.Motions[i % PrayerFigure.Motions.Length]) { Width = 130, Height = 124, Margin = new Thickness(0, 0, 12, 0) };
                var txt = UI.VStack(UI.Text((i + 1 > 9 ? "" : "") + AR.Num(i + 1) + " · " + tip.Title, 14, AZ.Lime, true), UI.Text(tip.Tip, 13, Ink.Text), UI.Text(tip.Source, 10.5, AZ.Muted));
                ((TextBlock)txt.Children[1]).Margin = new Thickness(0, 4, 0, 4); txt.VerticalAlignment = VerticalAlignment.Center;
                var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(fig); Grid.SetColumn(txt, 1); row.Children.Add(txt);
                var card = UI.Card(row, 16, new Thickness(10, 8, 12, 8)); card.Margin = new Thickness(4); grid.Children.Add(card);
            }
            p.Children.Add(grid);
            var n = UI.Text(L.tr("في تفاصيل بتختلف فيها المذاهب (زي مكان اليدين في القيام)… اسأل أهل العلم في بلدك."), 11, AZ.Muted); n.TextAlignment = TextAlignment.Center; n.Margin = new Thickness(0, 12, 0, 0); p.Children.Add(n);
            var sv = UI.Scroll(p); var g = new Grid { Margin = new Thickness(20, 18, 14, 14) }; g.Children.Add(sv); Content = g;
            if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate();
        }
        static class Content_ { public static List<GuideTip> Tips { get { return AZItqan.Content.GuideTips; } } }
    }

    // =========================================================================== Ramadan plan
    public sealed class RamadanWindow : Window
    {
        public RamadanWindow()
        {
            Title = L.tr("خطة رمضان") + " — AZ Itqan"; Width = 520; Height = 700; MaxHeight = SystemParameters.WorkArea.Height - 8; MaxWidth = SystemParameters.WorkArea.Width - 8; Background = AZ.DeepGradient; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; SourceInitialized += (a, b) => Native.DarkTitleBar(this);
            Closing += (a, c) => { c.Cancel = true; Hide(); };
        }
        public void ShowIt() { Background = AZ.DeepGradient; Build(); if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }

        void Build()
        {
            var adj = AppSettings.I.HijriAdjust; var goals = RamadanPlan.Goals(); var p = new StackPanel();
            p.Children.Add(W.Title("🌙 " + L.tr("خطتي لرمضان")));
            int? day = RamadanPlan.DayOfRamadan(DateTime.Now, adj); int days = RamadanPlan.DaysUntil(DateTime.Now, adj);
            p.Children.Add(UI.Text(day.HasValue ? L.trf("رمضان كريم · اليوم %@ من رمضان", AR.Num(day.Value)) : L.trf("رمضان بعد %@ يوم إن شاء الله", AR.Num(days)), 14, Ink.Text, true));
            p.Children.Add(UI.Text(L.tr("اكتب أهدافك من دلوقتي… وهنفكّرك بيها في رمضان بإذن الله"), 11.5, AZ.Muted));
            var addRow = new Grid { Margin = new Thickness(0, 14, 0, 6) }; addRow.ColumnDefinitions.Add(new ColumnDefinition()); addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBox tb; var f = UI.Field(out tb, "", null); addRow.Children.Add(f);
            var add = new PillButton(L.tr("＋ ضيف"), true); Grid.SetColumn(add, 1); addRow.Children.Add(add);
            Action doAdd = () => { var t = tb.Text.Trim(); if (t.Length == 0 || goals.Any(g => g.Text == t)) return; goals.Add(new RamadanGoal { Text = t }); RamadanPlan.Save(goals); Build(); };
            add.Click += doAdd; tb.KeyDown += (a, e) => { if (e.Key == Key.Enter) doAdd(); };
            p.Children.Add(addRow);
            var chips = new WrapPanel();
            foreach (var sg in RamadanPlan.Suggestions)
            {
                string text = sg; if (goals.Any(g => g.Text == text)) continue;
                var c = new PillButton("＋ " + text, false, AZ.Gold, 11); c.Click += () => { goals.Add(new RamadanGoal { Text = text }); RamadanPlan.Save(goals); Build(); }; c.Margin = new Thickness(2, 3, 2, 3); chips.Children.Add(c);
            }
            p.Children.Add(chips);
            p.Children.Add(W.Section(L.trf("أهدافي (%@)", AR.Num(goals.Count))));
            if (goals.Count == 0) p.Children.Add(UI.Text(L.tr("لسه ما كتبتش أهداف"), 12, AZ.Muted));
            foreach (var g in goals.ToList())
            {
                var goal = g; var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var box = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1.5), BorderBrush = goal.Done ? AZ.Lime : AZ.Muted, Background = goal.Done ? AZ.Lime : Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 10, 0),
                    Child = new TextBlock { Text = goal.Done ? "✓" : "", Foreground = AZ.Navy, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, FontSize = 13 } };
                box.MouseLeftButtonUp += (a, e) => { goal.Done = !goal.Done; RamadanPlan.Save(goals); Build(); };
                var t = UI.Text(goal.Text, 13.5, goal.Done ? AZ.Muted : Ink.Text); t.TextDecorations = goal.Done ? TextDecorations.Strikethrough : null; t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, 1);
                var del = new Border { Child = UI.Text("✕", 12, AZ.Muted), Padding = new Thickness(8, 4, 8, 4), Cursor = Cursors.Hand }; Grid.SetColumn(del, 2); del.MouseLeftButtonUp += (a, e) => { goals.RemoveAll(x => x.Id == goal.Id); RamadanPlan.Save(goals); Build(); };
                row.Children.Add(box); row.Children.Add(t); row.Children.Add(del);
                var c = UI.Card(row, 12, new Thickness(12, 9, 8, 9)); c.Margin = new Thickness(0, 0, 0, 6); p.Children.Add(c);
            }
            var sv = UI.Scroll(p); var gg = new Grid { Margin = new Thickness(22, 18, 16, 18) }; gg.Children.Add(sv); Content = gg;
        }
    }
}
