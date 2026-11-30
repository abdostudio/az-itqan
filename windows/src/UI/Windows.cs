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
            left.Children.Add(UI.Text(label, 13, Brushes.White));
            if (hint != null) left.Children.Add(UI.Text(hint, 10.5, AZ.Muted));
            g.Children.Add(left);
            var fe = control as FrameworkElement; if (fe != null) { fe.VerticalAlignment = VerticalAlignment.Center; }
            Grid.SetColumn(control, 1); g.Children.Add(control);
            return new Border { Child = g, Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 5), CornerRadius = new CornerRadius(12), Background = AZ.Softer, BorderBrush = AZ.Line, BorderThickness = new Thickness(0.7) };
        }
        public static StackPanel Stepper(int value, int min, int max, int step, Func<int, string> fmt, Action<int> set)
        {
            int v = value; var lbl = UI.Text(fmt(v), 13, Brushes.White, true, TextWrapping.NoWrap); lbl.MinWidth = 66; lbl.TextAlignment = TextAlignment.Center; lbl.VerticalAlignment = VerticalAlignment.Center;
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

    // =========================================================================== Settings
    public sealed class SettingsWindow : Window
    {
        readonly AppSettings s = AppSettings.I; readonly PrayerEngine engine; readonly Action testLock; readonly Action<string> restart;
        readonly ContentControl body = new ContentControl(); readonly List<Border> tabs = new List<Border>(); int tab;
        public SettingsWindow(PrayerEngine e, Action testLock, Action<string> restart)
        {
            engine = e; this.testLock = testLock; this.restart = restart;
            Title = L.tr("الإعدادات") + " — AZ Itqan"; Width = 600; Height = 740; MinHeight = 520; Background = AZ.DeepGradient; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true; SourceInitialized += (a, b) => Native.DarkTitleBar(this);
            var root = new Grid { Margin = new Thickness(20, 16, 14, 16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition());
            var bar = new Border { CornerRadius = new CornerRadius(18), Background = AZ.Soft, Padding = new Thickness(4), Margin = new Thickness(0, 0, 6, 12) };
            var row = new UniformGrid { Rows = 1 };
            string[] names = { "الأساسي", "التذكير", "العطاء", "متقدم" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var b = new Border { CornerRadius = new CornerRadius(15), Padding = new Thickness(0, 7, 0, 7), Cursor = Cursors.Hand, Child = UI.Text(L.tr(names[i]), 13, Brushes.White, true, TextWrapping.NoWrap) };
                ((TextBlock)b.Child).HorizontalAlignment = HorizontalAlignment.Center;
                b.MouseLeftButtonUp += (a, c) => Select(idx); tabs.Add(b); row.Children.Add(b);
            }
            bar.Child = row; root.Children.Add(bar);
            Grid.SetRow(body, 1); root.Children.Add(body); Content = root;
            Select(0);
            Closing += (a, c) => { c.Cancel = true; Hide(); };
        }
        public void ShowTab(int t) { Select(t); ShowIt(); }
        public void ShowIt() { if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); Topmost = true; Topmost = false; }

        void Select(int i)
        {
            tab = i;
            for (int k = 0; k < tabs.Count; k++) { tabs[k].Background = k == i ? (Brush)AZ.AccentGradient : Brushes.Transparent; ((TextBlock)tabs[k].Child).Foreground = k == i ? AZ.Navy : AZ.Muted; }
            UIElement page = i == 0 ? Basic() : i == 1 ? Reminders() : i == 2 ? Giving() : Advanced();
            var sv = UI.Scroll(page); sv.Padding = new Thickness(0, 0, 8, 0); body.Content = sv;
        }

        // ---- الأساسي
        UIElement Basic()
        {
            var p = new StackPanel();
            if (!s.LocationConfirmed || !s.TimeZoneMatches)
            {
                var warn = new StackPanel();
                warn.Children.Add(UI.Text(!s.LocationConfirmed ? L.tr("أكّد مدينتك الأول") : L.tr("توقيت المدينة المختارة مختلف عن توقيت جهازك"), 13, AZ.Gold, true));
                warn.Children.Add(UI.Text(L.tr("شاشة الصلاة مش هتقفل الجهاز لحد ما مدينتك تبقى صح، عشان ما تظهرش في وقت غلط."), 11.5, AZ.Muted));
                var ok = new PillButton(L.tr("أيوه، دي مدينتي ✓"), true); ok.HorizontalAlignment = HorizontalAlignment.Left; ok.Margin = new Thickness(0, 8, 0, 0); ok.Click += () => { s.LocationConfirmed = true; Select(0); };
                warn.Children.Add(ok);
                var c = UI.Card(warn, 14, new Thickness(14, 12, 14, 12), UI.Tint(AZ.Gold, 0.10), UI.Tint(AZ.Gold, 0.45)); c.Margin = new Thickness(0, 0, 0, 8); p.Children.Add(c);
            }
            p.Children.Add(W.Section(L.tr("المدينة")));
            var city = Cities.ById(s.CityId) ?? Cities.All[0];
            p.Children.Add(UI.Text("📍 " + city.Display + " — " + city.CountryDisplay, 14, Brushes.White, true));
            TextBox search; var sf = UI.Field(out search, "", null); sf.Margin = new Thickness(0, 8, 0, 6); p.Children.Add(sf);
            search.ToolTip = L.tr("المدينة");
            var results = new StackPanel(); p.Children.Add(results);
            search.TextChanged += (a, b) =>
            {
                results.Children.Clear();
                if (search.Text.Trim().Length == 0) return;
                foreach (var c in Cities.Search(search.Text).Take(8))
                {
                    var cc = c; var it = new Border { Padding = new Thickness(12, 7, 12, 7), CornerRadius = new CornerRadius(9), Cursor = Cursors.Hand, Background = AZ.Softer, Margin = new Thickness(0, 0, 0, 3), Child = UI.Text(cc.Display + " — " + cc.CountryDisplay, 12.5, Brushes.White) };
                    it.MouseEnter += (x, y) => it.Background = AZ.Soft; it.MouseLeave += (x, y) => it.Background = AZ.Softer;
                    it.MouseLeftButtonUp += (x, y) => { s.CityId = cc.Id; s.MethodId = cc.Method; s.LocationConfirmed = true; Select(0); };
                    results.Children.Add(it);
                }
            };
            // today's times
            var tg = new UniformGrid { Columns = 6, Margin = new Thickness(0, 8, 0, 0) };
            foreach (var pr in Prayers.All)
            {
                var n = UI.Text(pr.Arabic(), 11, AZ.Muted, false, TextWrapping.NoWrap); n.HorizontalAlignment = HorizontalAlignment.Center;
                var t = UI.Text(engine.Today.ContainsKey(pr) ? AR.Time(engine.Today[pr], engine.Tz) : "—", 13, Brushes.White, true, TextWrapping.NoWrap); t.HorizontalAlignment = HorizontalAlignment.Center;
                tg.Children.Add(UI.VStack(n, t));
            }
            p.Children.Add(UI.Card(tg, 12, new Thickness(6, 8, 6, 8)));
            p.Children.Add(UI.Text(L.trf("المنطقة الزمنية: %@", city.Tz), 10.5, AZ.Muted));

            p.Children.Add(W.Section(L.tr("اللغة")));
            var lang = new Dropdown(new[] { "العربية", "English" }, s.Language == "en" ? 1 : 0, 110);
            lang.Selected += i => { var v = i == 1 ? "en" : "ar"; if (v != s.Language) { s.Language = v; restart(L.tr("اللغة")); } };
            p.Children.Add(W.Row(L.tr("اللغة"), lang));
            var dia = new Dropdown(new[] { L.tr("مصري"), L.tr("سعودي") }, s.DialectCode == "sa" ? 1 : 0, 110);
            dia.Selected += i => { var v = i == 1 ? "sa" : "eg"; if (v != s.DialectCode) { s.DialectCode = v; restart(L.tr("اللهجة")); } };
            p.Children.Add(W.Row(L.tr("اللهجة"), dia, L.tr("بتغيّر كلام الأداة بس… القرآن والأحاديث والأذكار زي ما هي.")));

            p.Children.Add(W.Section(L.tr("شاشة الصلاة")));
            p.Children.Add(W.Row(L.tr("اقفل الشاشة وقت الأذان"), W.Tog(s.LockEnabled, v => s.LockEnabled = v), L.tr("الشاشة مش بتفتح لوحدها… بتفتح بس لما تأكد إنك صلّيت (أو تأجّل / طوارئ).")));
            var pw = new WrapPanel();
            foreach (var pr in Prayers.Fard)
            {
                var pp = pr; var b = new PillButton(pr.Arabic(), s.LockPrayers.Contains(pr.Key()), AZ.Lime, 11.5);
                b.Click += () => { s.ToggleLock(pp, !s.LockPrayers.Contains(pp.Key())); Select(0); }; pw.Children.Add(b);
            }
            var pwr = new Border { Child = pw, Padding = new Thickness(10, 8, 10, 8), CornerRadius = new CornerRadius(12), Background = AZ.Softer, Margin = new Thickness(0, 0, 0, 5) }; p.Children.Add(pwr);
            p.Children.Add(W.Row(L.tr("زرار «صلّيت» يظهر بعد"), W.Stepper(s.DoneAfterMinutes, 0, 15, 1, W.Min(), v => s.DoneAfterMinutes = v)));
            p.Children.Add(W.Row(L.tr("عدد مرات التأجيل في الصلاة"), W.Stepper(s.MaxSnoozes, 0, 2, 1, W.Plain(), v => s.MaxSnoozes = v)));
            p.Children.Add(W.Row(L.tr("مدة التأجيل"), W.Stepper(s.SnoozeMinutes, 1, 15, 1, W.Min(), v => s.SnoozeMinutes = v)));
            p.Children.Add(W.Row(L.tr("التأجيل متاح بس في أول"), W.Stepper(s.SnoozeWindowMinutes, 1, 30, 1, W.Min(), v => s.SnoozeWindowMinutes = v)));
            p.Children.Add(W.Row(L.tr("بعد الطوارئ، اقفل تاني بعد"), W.Stepper(s.FollowUpMinutes, 5, 60, 5, W.Min(), v => s.FollowUpMinutes = v)));
            p.Children.Add(W.Row(L.tr("ما تقفلش وأنا في ميتنج (Zoom / Teams / Meet / FaceTime)"), W.Tog(s.DeferInMeetings, v => s.DeferInMeetings = v)));
            var test = new PillButton("▶ " + L.tr("جرّب شاشة الصلاة"), true); test.HorizontalAlignment = HorizontalAlignment.Left; test.Margin = new Thickness(0, 6, 0, 0); test.Click += () => testLock(); p.Children.Add(test);
            return p;
        }

        // ---- التذكير
        UIElement Reminders()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("التنبيهات والتذكير")));
            p.Children.Add(W.Row(L.tr("تنبيه قبل الأذان"), W.Stepper(s.PreAlertMinutes, 0, 30, 5, W.Min(), v => s.PreAlertMinutes = v)));
            p.Children.Add(W.Row(L.tr("الذِكر يتغير كل"), W.Stepper(s.ReminderMinutes, 0, 120, 5, W.Min(), v => s.ReminderMinutes = v)));
            p.Children.Add(W.Row(L.tr("مدة ظهور الذِكر"), W.Stepper(s.PeekSeconds, 4, 30, 1, v => L.trf("%@ ثانية", AR.Num(v)), v => s.PeekSeconds = v)));
            p.Children.Add(W.Row(L.tr("تذكير بفلسطين ضمن التذكيرات"), W.Tog(s.PalestineReminders, v => s.PalestineReminders = v)));
            p.Children.Add(W.Row(L.tr("تذكير بأذكار الصباح (بعد الفجر) والمساء (بعد العصر)"), W.Tog(s.AdhkarReminders, v => s.AdhkarReminders = v)));
            p.Children.Add(W.Row(L.tr("تذكير بأيام الصيام (الاثنين والخميس، الأيام البيض، عرفة، عاشوراء، ست شوال…)"), W.Tog(s.FastingReminders, v => s.FastingReminders = v)));
            p.Children.Add(W.Row(L.tr("تذكير بصلاة الضحى (نص الوقت بين الشروق والظهر)"), W.Tog(s.DuhaReminder, v => s.DuhaReminder = v)));
            p.Children.Add(W.Row(L.tr("تذكير بقيام الليل (أول الثلث الأخير من الليل)"), W.Tog(s.QiyamReminder, v => s.QiyamReminder = v)));
            p.Children.Add(W.Section(L.tr("ورد القرآن اليومي")));
            p.Children.Add(W.Row(L.tr("تذكير بالورد اليومي في النوتش"), W.Tog(s.WirdEnabled, v => s.WirdEnabled = v)));
            p.Children.Add(W.Row(L.tr("وردي كل يوم"), W.Stepper(s.WirdPages, 1, 20, 1, v => L.trf("%@ صفحة", AR.Num(v)), v => s.WirdPages = v)));
            var after = new Dropdown(Prayers.Fard.Select(x => x.Arabic()).ToList(), Math.Max(0, Array.IndexOf(Prayers.Fard, Prayers.FromKey(s.WirdAfter))), 90);
            after.Selected += i => s.WirdAfter = Prayers.Fard[i].Key();
            p.Children.Add(W.Row(L.tr("فكّرني بعد صلاة"), after));
            p.Children.Add(W.Section(L.tr("صلة الرحم")));
            p.Children.Add(W.Row(L.tr("صلة الرحم"), W.Tog(s.RahimReminders, v => s.RahimReminders = v)));
            p.Children.Add(W.Row(L.tr("كل جمعة"), W.Tog(s.RahimWeekly, v => s.RahimWeekly = v)));
            p.Children.Add(W.Row(L.tr("رمضان والعيدين"), W.Tog(s.RahimSeasons, v => s.RahimSeasons = v)));
            p.Children.Add(W.Section(L.tr("عاوز أنام")));
            p.Children.Add(W.Row(L.tr("فكّرني أنام بدري عشان ألحق الفجر"), W.Tog(s.SleepReminder, v => s.SleepReminder = v)));
            p.Children.Add(W.Row(L.tr("ساعات قبل الفجر"), W.Stepper(s.SleepHours, 6, 9, 1, W.Plain(), v => s.SleepHours = v)));
            p.Children.Add(W.Section(L.tr("الصوت")));
            p.Children.Add(W.Row(L.tr("صوت مع الأذان"), W.Tog(s.SoundEnabled, v => s.SoundEnabled = v)));
            var names = new List<string> { L.tr("أذان منوّع (كل مرة مختلف)") }; names.AddRange(AdhanPlayer.Voices.Select(v => v.Name)); names.Add(L.tr("نغمة قصيرة"));
            var ids = new List<string> { "adhan-mix" }; ids.AddRange(AdhanPlayer.Voices.Select(v => v.Id)); ids.Add("beep");
            var snd = new Dropdown(names, Math.Max(0, ids.IndexOf(s.SoundName)), 190); snd.Selected += i => s.SoundName = ids[i];
            p.Children.Add(W.Row(L.tr("الصوت"), snd));
            p.Children.Add(W.Row(L.tr("علو الصوت"), W.Stepper((int)Math.Round(s.AdhanVolume * 100), 10, 100, 10, v => AR.Num(v) + "%", v => s.AdhanVolume = v / 100.0)));
            var play = new PillButton("▶", false); play.Click += () => AdhanPlayer.Play(s); var stop = new PillButton("■", false, AZ.Coral); stop.Click += () => AdhanPlayer.Stop();
            var pr = new StackPanel { Orientation = Orientation.Horizontal }; pr.Children.Add(play); pr.Children.Add(stop); pr.Margin = new Thickness(0, 4, 0, 0);
            p.Children.Add(pr);
            p.Children.Add(W.Section(L.tr("صلّي مع صاحبك")));
            p.Children.Add(W.Row(L.tr("صلّي مع صاحبك"), W.Tog(s.BuddyEnabled, v => s.BuddyEnabled = v)));
            TextBox nb; var nf = UI.Field(out nb, s.BuddyName, null, 160); nb.TextChanged += (a, b) => s.BuddyName = nb.Text; p.Children.Add(W.Row(L.tr("اسمه"), nf));
            TextBox pb; var pf = UI.Field(out pb, s.BuddyPhone, null, 160, true); pb.TextChanged += (a, b) => s.BuddyPhone = pb.Text; p.Children.Add(W.Row(L.tr("رقم واتساب (اختياري)"), pf));
            return p;
        }

        // ---- العطاء
        UIElement Giving()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("الصدقة والزكاة")));
            var dd = new Dropdown(new[] { L.tr("مقفول"), L.tr("كل يوم (بعد الظهر)"), L.tr("كل جمعة") }, s.SadaqaReminder == "off" ? 0 : s.SadaqaReminder == "friday" ? 2 : 1, 170);
            dd.Selected += i => s.SadaqaReminder = i == 0 ? "off" : i == 2 ? "friday" : "daily";
            p.Children.Add(W.Row(L.tr("تذكير بالصدقة"), dd));
            TextBox cb; var cf = UI.Field(out cb, Zakat.Currency, null, 110); cb.TextChanged += (a, b) => Zakat.Currency = cb.Text; p.Children.Add(W.Row(L.tr("العملة"), cf));
            p.Children.Add(UI.Text(L.tr("حاسبة الزكاة نفسها في النوتش ← قسم «العطاء»."), 11.5, AZ.Muted));
            return p;
        }

        // ---- متقدم
        UIElement Advanced()
        {
            var p = new StackPanel();
            p.Children.Add(W.Section(L.tr("طريقة الحساب")));
            var methods = CalcMethod.All; int mi = methods.FindIndex(m => m.Id == s.MethodId);
            var md = new Dropdown(methods.Select(m => m.Arabic).ToList(), Math.Max(0, mi), 260); md.Selected += i => s.MethodId = methods[i].Id;
            p.Children.Add(W.Row(L.tr("طريقة الحساب"), md));
            var asr = new Dropdown(new[] { L.tr("الجمهور (شافعي/مالكي/حنبلي)"), L.tr("حنفي") }, s.Hanafi ? 1 : 0, 220); asr.Selected += i => s.Hanafi = i == 1;
            p.Children.Add(W.Row(L.tr("حساب العصر"), asr));
            var hl = new Dropdown(new[] { L.tr("حسب الزاوية (افتراضي)"), L.tr("منتصف الليل"), L.tr("سُبع الليل") }, (int)s.HighLatRule, 200); hl.Selected += i => s.HighLatRule = (HighLat)i;
            p.Children.Add(W.Row(L.tr("البلاد البعيدة عن خط الاستواء"), hl));
            p.Children.Add(W.Section(L.tr("تعديل المواعيد بالدقايق (عشان تطابق مسجدك)")));
            foreach (var pr in Prayers.All)
            {
                var pp = pr; p.Children.Add(W.Row(pr.Arabic(), W.Stepper(s.Offset(pr), -30, 30, 1, v => (v > 0 ? "+" : "") + AR.Num(v), v => s.SetOffset(pp, v))));
            }
            p.Children.Add(W.Row(L.tr("تعديل التاريخ الهجري (رؤية الهلال)"), W.Stepper(s.HijriAdjust, -2, 2, 1, v => (v > 0 ? "+" : "") + AR.Num(v), v => s.HijriAdjust = v)));
            p.Children.Add(W.Section(L.tr("عام")));
            p.Children.Add(W.Row(L.tr("يفتح مع تشغيل ويندوز"), W.Tog(s.StartWithWindows, v => { s.StartWithWindows = v; Autostart.Apply(v); })));
            var upd = UI.Text(UpdateChecker.I.Status, 11, AZ.Muted);
            UpdateChecker.I.StatusChanged += () => { try { upd.Text = UpdateChecker.I.Status; } catch { } };
            var chk = new PillButton(L.tr("شيّك على التحديثات"), true); chk.Click += () => UpdateChecker.I.Check(true);
            var ur = new StackPanel(); ur.Children.Add(chk); ur.Children.Add(upd);
            p.Children.Add(W.Row(L.trf("النسخة %@", UpdateChecker.Current), ur));
            var rel = UpdateChecker.I.Latest;
            if (rel != null) { var dl = new PillButton(L.tr("حمّل التحديث"), true); dl.Click += () => UpdateChecker.I.DownloadAndInstall(null, null); p.Children.Add(W.Row(L.trf("فيه نسخة جديدة: %@", rel.Version), dl)); }
            var cr = UI.Text(AdhanPlayer.Credits, 10.5, AZ.Muted); cr.Margin = new Thickness(2, 14, 2, 2); p.Children.Add(cr);
            p.Children.Add(UI.Text("Amiri Quran — SIL Open Font License", 10.5, AZ.Muted));
            return p;
        }
    }

    // =========================================================================== Journal
    public sealed class JournalWindow : Window
    {
        public JournalWindow()
        {
            Title = L.tr("يومياتي") + " — AZ Itqan"; Width = 560; Height = 740; Background = AZ.DeepGradient; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; SourceInitialized += (a, b) => Native.DarkTitleBar(this);
            Closing += (a, c) => { c.Cancel = true; Hide(); };
        }
        public void ShowIt() { Build(); if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }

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
                b.Click += () => { if (!picked.Remove(name)) picked.Add(name); b.Opacity = 1; b.Background = picked.Contains(name) ? AZ.B(AZ.GoldHex, 0.45) : UI.Tint(AZ.Gold, 0.12); };
                if (picked.Contains(name)) b.Background = AZ.B(AZ.GoldHex, 0.45);
                chips.Children.Add(b);
            }
            p.Children.Add(chips);
            var rdF = Multi(out rd, e.ReadNext); p.Children.Add(rdF);
            p.Children.Add(Q("🤲 " + L.tr("دعيت بإيه النهارده؟"), duF));
            var saved = UI.Text("", 12, AZ.Lime, true);
            var save = new PillButton(L.tr("احفظ"), true); save.HorizontalAlignment = HorizontalAlignment.Left; save.Padding = new Thickness(24, 8, 24, 8); save.Margin = new Thickness(0, 12, 0, 0);
            save.Click += () => { Journal.Save(new JournalEntry { Ayah = ay.Text, ReadNext = rd.Text, DuaSelf = du.Text, Surahs = picked.ToList() }, DateTime.Now); saved.Text = L.tr("اتحفظت ✓ تقبّل الله"); };
            p.Children.Add(save); saved.Margin = new Thickness(2, 6, 0, 0); p.Children.Add(saved);

            p.Children.Add(W.Section(L.tr("تقرير الأسبوع")));
            p.Children.Add(UI.Text(L.trf("%@/٧ أيام الأسبوع ده", AR.Num(Journal.DaysWrittenThisWeek)), 12, AZ.Gold, true));
            foreach (var d in Journal.Week())
            {
                if (d.Value.IsEmpty) continue;
                var cardBody = new StackPanel();
                cardBody.Children.Add(UI.Text(AR.Weekday(d.Key) + " · " + AR.Num(d.Key.Day), 11.5, AZ.Gold, true));
                if (d.Value.Ayah.Length > 0) cardBody.Children.Add(UI.Text("📖 " + d.Value.Ayah, 12, Brushes.White));
                if (d.Value.Surahs.Count > 0 || d.Value.ReadNext.Length > 0) cardBody.Children.Add(UI.Text("🕌 " + string.Join("، ", d.Value.Surahs.Select(AZItqan.Content.SurahDisplay)) + (d.Value.ReadNext.Length > 0 ? " " + d.Value.ReadNext : ""), 12, Brushes.White));
                if (d.Value.DuaSelf.Length > 0) cardBody.Children.Add(UI.Text("🤲 " + d.Value.DuaSelf, 12, Brushes.White));
                foreach (var t in cardBody.Children.OfType<TextBlock>()) t.FontFamily = AZ.Ui;
                var c = UI.Card(cardBody, 12, new Thickness(12, 8, 12, 8)); c.Margin = new Thickness(0, 6, 0, 0); p.Children.Add(c);
            }
            var sug = Journal.Suggestion(); if (sug != null) { var t = UI.Text("💡 " + sug, 12, AZ.Lime); t.Margin = new Thickness(2, 12, 2, 0); p.Children.Add(t); }
            var news = Journal.NewSurahsThisWeek(); if (news.Count > 0) { var t = UI.Text("✨ " + L.tr("سور جديدة الأسبوع ده: ") + string.Join("، ", news.Select(AZItqan.Content.SurahDisplay)), 12, AZ.Gold); t.Margin = new Thickness(2, 6, 2, 0); p.Children.Add(t); }
            var sv = UI.Scroll(p); var g = new Grid { Margin = new Thickness(22, 18, 16, 18) }; g.Children.Add(sv); Content = g;
        }
        static UIElement Q(string title, UIElement field)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 14, 0, 0) }; var t = UI.Text(title, 13.5, Brushes.White, true); t.FontFamily = AZ.Emoji; sp.Children.Add(t);
            if (field != null) { ((FrameworkElement)field).Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(field); }
            return sp;
        }
        static Border Multi(out TextBox tb, string text)
        {
            var f = UI.Field(out tb, text, null); tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.MinHeight = 44; tb.MaxHeight = 120; tb.VerticalContentAlignment = VerticalAlignment.Top;
            tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; return f;
        }
    }

    // =========================================================================== Adhkar reader
    public sealed class AdhkarWindow : Window
    {
        MorningEvening.Kind kind; readonly StackPanel list = new StackPanel(); readonly TextBlock progressText = UI.Text("", 12, AZ.Muted); LiveBar bar = new LiveBar(AZ.AccentGradient, 6);
        List<int> remaining; List<Border> cards = new List<Border>(); List<DhikrItem> items; ScrollViewer sv; PillButton finish;
        public event Action Finished;
        public AdhkarWindow()
        {
            Width = 640; Height = 780; Background = AZ.DeepGradient; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SourceInitialized += (a, b) => Native.DarkTitleBar(this);
            Closing += (a, c) => { c.Cancel = true; Hide(); };
        }
        public void ShowKind(MorningEvening.Kind k)
        {
            kind = k; Title = MorningEvening.Title(k) + " — AZ Itqan"; Build();
            if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate();
        }
        void Build()
        {
            items = MorningEvening.List(kind); remaining = items.Select(i => i.Count).ToList(); cards.Clear(); list.Children.Clear();
            var root = new Grid { Margin = new Thickness(20, 16, 14, 16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var head = new StackPanel { Margin = new Thickness(0, 0, 6, 10) };
            var seg = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            foreach (var k in new[] { MorningEvening.Kind.Morning, MorningEvening.Kind.Evening })
            { var kk = k; var b = new PillButton(MorningEvening.Title(kk), kk == kind, kk == MorningEvening.Kind.Morning ? AZ.Gold : AZ.B(0x9BA6FF), 12.5); b.Click += () => ShowKind(kk); seg.Children.Add(b); }
            head.Children.Add(seg); head.Children.Add(bar); head.Children.Add(progressText); progressText.Margin = new Thickness(0, 6, 0, 0);
            root.Children.Add(head);
            for (int i = 0; i < items.Count; i++) list.Children.Add(MakeCard(i));
            sv = UI.Scroll(list); sv.Padding = new Thickness(0, 0, 8, 0); Grid.SetRow(sv, 1); root.Children.Add(sv);
            finish = new PillButton(L.tr("تقبّل الله") + " 🤍", true, null, 15); finish.Padding = new Thickness(40, 11, 40, 11); finish.HorizontalAlignment = HorizontalAlignment.Center; finish.Margin = new Thickness(0, 12, 0, 0);
            finish.Click += () => { MorningEvening.MarkDone(kind); var f = Finished; if (f != null) f(); Hide(); };
            Grid.SetRow(finish, 2); root.Children.Add(finish);
            Content = root; UpdateProgress();
        }
        Border MakeCard(int i)
        {
            var it = items[i]; var sp = new StackPanel();
            if (it.Note != null) sp.Children.Add(UI.Text(it.Note, 12, AZ.Gold, true));
            var t = UI.Text(it.Text, 23, Brushes.White, false, TextWrapping.Wrap, AZ.Quran); t.Margin = new Thickness(0, 4, 0, 6); t.LineHeight = 40; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; sp.Children.Add(t);
            var count = UI.Text("", 18, AZ.Lime, true, TextWrapping.NoWrap); count.HorizontalAlignment = HorizontalAlignment.Left; count.Name = "cnt"; sp.Children.Add(count);
            var card = new Border { Child = sp, Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 0, 10), CornerRadius = new CornerRadius(16), Background = AZ.CardGradient, BorderBrush = AZ.Line, BorderThickness = new Thickness(0.8), Cursor = Cursors.Hand };
            card.Tag = count; card.MouseLeftButtonUp += (a, b) => Tap(i);
            cards.Add(card); RefreshCard(i); return card;
        }
        void RefreshCard(int i)
        {
            var c = cards[i]; var count = (TextBlock)c.Tag; int left = remaining[i], total = items[i].Count;
            if (left <= 0) { count.Text = "✓"; c.Opacity = 0.45; c.BorderBrush = UI.Tint(AZ.Lime, 0.6); }
            else { count.Text = total > 1 ? AR.Num(left) + " / " + AR.Num(total) : L.tr("مرة واحدة") + "  👆"; c.Opacity = 1; c.BorderBrush = AZ.Line; }
        }
        void Tap(int i)
        {
            if (remaining[i] <= 0) return;
            remaining[i]--; RefreshCard(i); UpdateProgress();
            if (remaining[i] == 0)
            {
                int n = remaining.FindIndex(i + 1 < remaining.Count ? i + 1 : 0, r => r > 0);
                if (n >= 0) cards[n].BringIntoView();
            }
        }
        void UpdateProgress()
        {
            int total = items.Sum(x => x.Count), done = total - remaining.Sum(); bar.Set(total == 0 ? 0 : done / (double)total);
            progressText.Text = L.trf("%@ من %@", AR.Num(done), AR.Num(total)) + "  ·  " + L.tr("اضغط على الذكر عشان تعدّه");
        }
    }

    // =========================================================================== Guide
    public sealed class GuideWindow : Window
    {
        public GuideWindow()
        {
            Title = L.tr("إزاي أصلّي صح؟") + " — AZ Itqan"; Width = 780; Height = 800; Background = AZ.DeepGradient; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; SourceInitialized += (a, b) => Native.DarkTitleBar(this);
            Closing += (a, c) => { c.Cancel = true; Hide(); Content = null; };   // dropping the content stops the figure animations
        }
        public void ShowIt()
        {
            var p = new StackPanel();
            var t = UI.Text(L.tr("إزاي أصلّي صح؟"), 24, AZ.Gold, true); t.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(t);
            var q = UI.Text(L.tr("«صلّوا كما رأيتموني أصلّي» — رواه البخاري"), 12.5, AZ.Muted); q.HorizontalAlignment = HorizontalAlignment.Center; q.Margin = new Thickness(0, 4, 0, 14); p.Children.Add(q);
            var grid = new UniformGrid { Columns = 2 };
            for (int i = 0; i < Content_.Tips.Count; i++)
            {
                var tip = Content_.Tips[i];
                var fig = new PrayerFigure(PrayerFigure.Motions[i % PrayerFigure.Motions.Length]) { Width = 130, Height = 124, Margin = new Thickness(0, 0, 12, 0) };
                var txt = UI.VStack(UI.Text((i + 1 > 9 ? "" : "") + AR.Num(i + 1) + " · " + tip.Title, 14, AZ.Lime, true), UI.Text(tip.Tip, 13, Brushes.White), UI.Text(tip.Source, 10.5, AZ.Muted));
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
            Title = L.tr("خطة رمضان") + " — AZ Itqan"; Width = 520; Height = 700; Background = AZ.DeepGradient; FlowDirection = Lang.Dir; FontFamily = AZ.Ui; Icon = AppIcon.Wpf;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; SourceInitialized += (a, b) => Native.DarkTitleBar(this);
            Closing += (a, c) => { c.Cancel = true; Hide(); };
        }
        public void ShowIt() { Build(); if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }

        void Build()
        {
            var adj = AppSettings.I.HijriAdjust; var goals = RamadanPlan.Goals(); var p = new StackPanel();
            p.Children.Add(W.Title("🌙 " + L.tr("خطتي لرمضان")));
            int? day = RamadanPlan.DayOfRamadan(DateTime.Now, adj); int days = RamadanPlan.DaysUntil(DateTime.Now, adj);
            p.Children.Add(UI.Text(day.HasValue ? L.trf("رمضان كريم · اليوم %@ من رمضان", AR.Num(day.Value)) : L.trf("رمضان بعد %@ يوم إن شاء الله", AR.Num(days)), 14, Brushes.White, true));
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
                var t = UI.Text(goal.Text, 13.5, goal.Done ? AZ.Muted : Brushes.White); t.TextDecorations = goal.Done ? TextDecorations.Strikethrough : null; t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, 1);
                var del = new Border { Child = UI.Text("✕", 12, AZ.Muted), Padding = new Thickness(8, 4, 8, 4), Cursor = Cursors.Hand }; Grid.SetColumn(del, 2); del.MouseLeftButtonUp += (a, e) => { goals.RemoveAll(x => x.Id == goal.Id); RamadanPlan.Save(goals); Build(); };
                row.Children.Add(box); row.Children.Add(t); row.Children.Add(del);
                var c = UI.Card(row, 12, new Thickness(12, 9, 8, 9)); c.Margin = new Thickness(0, 0, 0, 6); p.Children.Add(c);
            }
            var sv = UI.Scroll(p); var gg = new Grid { Margin = new Thickness(22, 18, 16, 18) }; gg.Children.Add(sv); Content = gg;
        }
    }
}
