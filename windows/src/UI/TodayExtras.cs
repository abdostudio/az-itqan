using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AZItqan
{
    /// <summary>What 1.7 added to the Today page: hadith of the day, the Friday card, share / suggest, and the update banner.</summary>
    public static partial class Pages
    {
        static Border SoftCapsule(string label, uint hex, double size, Action click, bool bold = true)
        {
            var b = UI.Round(new Border { Padding = new Thickness(10, 3, 10, 4), Background = AZ.B(hex, 0.13), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                Child = UI.Text(label, size, AZ.B(hex), bold, TextWrapping.NoWrap) });
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            return b;
        }

        // ---------- hadith of the day ----------
        static FrameworkElement HadithRow(PageCtx c, Hadith h)
        {
            var icon = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = AZ.B(Ink.GoldHex, 0.14), Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "📖", FontFamily = AZ.Emoji, FontSize = 13, Foreground = Ink.Gold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var kicker = UI.Semi(L.tr("حديث اليوم"), 9.5, Ink.Gold); kicker.TextWrapping = TextWrapping.NoWrap;
            var title = UI.Semi(h.Current.Title, 11.5, Ink.Text); title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis;
            var texts = UI.VStack(kicker, title); texts.VerticalAlignment = VerticalAlignment.Center;
            var row = Box(ThreeColumns(icon, texts, SoftCapsule(L.tr("اقرأ الشرح"), Ink.AccentHex, 10.5, () => c.SetHadithOpen(true))), Ink.Card, 46, () => c.SetHadithOpen(true));
            row.Margin = new Thickness(0, 0, 0, 8);
            return row;
        }

        static bool hintsOpen;

        static FrameworkElement HadithReader(PageCtx c, Hadith h)
        {
            var b = h.Current;
            var back = SoftCapsule("‹ " + L.tr("رجوع"), Ink.AccentHex, 11, () => c.SetHadithOpen(false));
            back.HorizontalAlignment = HorizontalAlignment.Left;
            var copy = new Border(); var copyText = UI.Text(L.tr("انسخ"), 11, Ink.Muted, true, TextWrapping.NoWrap);
            UI.Round(copy); copy.Padding = new Thickness(10, 3, 10, 4); copy.Background = Ink.Wash(0.07); copy.Cursor = Cursors.Hand; copy.Child = copyText; copy.HorizontalAlignment = HorizontalAlignment.Right;
            copy.MouseLeftButtonUp += (s, e) =>
            {
                try { Clipboard.SetText(b.Text + "\n" + b.Source + "\n\n" + b.Explanation + "\n\nHadeethEnc.com"); } catch { }
                copyText.Text = L.tr("اتنسخ ✓");
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += (a, d) => { t.Stop(); copyText.Text = L.tr("انسخ"); }; t.Start();
            };
            var title = UI.Text(L.tr("حديث اليوم"), 12.5, Ink.Gold, true, TextWrapping.NoWrap); title.HorizontalAlignment = HorizontalAlignment.Center; title.VerticalAlignment = VerticalAlignment.Center;
            var head = new Grid { Margin = new Thickness(0, 0, 0, 8) }; head.Children.Add(back); head.Children.Add(title); head.Children.Add(copy);

            var page = new StackPanel();
            var quote = new StackPanel();
            var text = UI.Text(b.Text, 13.5, Ink.Text); text.FontWeight = FontWeights.Medium; text.LineHeight = 21; text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            var source = UI.Text(b.Source, 10, Ink.Gold, true); source.Margin = new Thickness(0, 6, 0, 0);
            quote.Children.Add(text); quote.Children.Add(source);
            page.Children.Add(new Border { Child = quote, Padding = new Thickness(11), CornerRadius = new CornerRadius(UI.R), Background = AZ.B(Ink.GoldHex, 0.10) });
            var sh = UI.Text(L.tr("شرح الحديث"), 12, Ink.Accent, true); sh.Margin = new Thickness(0, 10, 0, 4); page.Children.Add(sh);
            var ex = UI.Text(b.Explanation, 12); ex.LineHeight = 19; ex.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; page.Children.Add(ex);
            if (b.Hints.Count > 0)
            {
                var lessons = new StackPanel();
                Action fill = () =>
                {
                    lessons.Children.Clear();
                    if (!hintsOpen) return;
                    foreach (var hint in b.Hints)
                    {
                        var li = new Grid { Margin = new Thickness(0, 4, 0, 0) };
                        li.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); li.ColumnDefinitions.Add(new ColumnDefinition());
                        var dot = new System.Windows.Shapes.Ellipse { Width = 4, Height = 4, Fill = Ink.Accent, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Top };
                        dot.Margin = new Thickness(0, 7, 6, 0);
                        var tx = UI.Text(hint, 11.5); tx.LineHeight = 17; tx.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; Grid.SetColumn(tx, 1);
                        li.Children.Add(dot); li.Children.Add(tx); lessons.Children.Add(li);
                    }
                };
                var toggleText = UI.Text("", 11, Ink.Accent, true, TextWrapping.NoWrap);
                var toggle = UI.Round(new Border { Child = toggleText, Padding = new Thickness(10, 3, 10, 4), Background = AZ.B(Ink.AccentHex, 0.12), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) });
                Action label = () => toggleText.Text = L.tr("من فوائد الحديث") + (hintsOpen ? "  ▴" : "  ▾");
                label(); fill();
                toggle.MouseLeftButtonUp += (s, e) => { hintsOpen = !hintsOpen; label(); fill(); };
                page.Children.Add(toggle); page.Children.Add(lessons);
            }
            var scroll = UI.Scroll(page); scroll.Height = 260; scroll.Padding = new Thickness(0, 0, 4, 0);
            var credit = UI.Text(L.tr("النص والشرح من موسوعة الأحاديث النبوية HadeethEnc.com"), 9, Ink.Muted); credit.HorizontalAlignment = HorizontalAlignment.Center; credit.TextAlignment = TextAlignment.Center; credit.Margin = new Thickness(0, 8, 0, 0);
            var root = UI.VStack(head, scroll, credit);
            return root;
        }

        // ---------- Friday ----------
        static Border Chip(string title, bool on, uint tint, Action click)
        {
            var t = UI.Text((on ? "✓  " : "") + title, 10.5, on ? Ink.OnAccent : Ink.Muted, on, TextWrapping.NoWrap); t.HorizontalAlignment = HorizontalAlignment.Center;
            var b = UI.Round(new Border { Child = t, Padding = new Thickness(6, 5, 6, 6), Background = on ? (Brush)AZ.B(tint) : Ink.Wash(0.07), Cursor = Cursors.Hand });
            b.MouseLeftButtonUp += (s, e) => click();
            return b;
        }

        static FrameworkElement FridayCard(PageCtx c)
        {
            var e = c.Engine; FridayStore.Load();
            var card = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) };
            var spark = UI.Text("✨", 11, Ink.Gold, true, TextWrapping.NoWrap, AZ.Emoji); spark.Margin = new Thickness(0, 0, 6, 0);
            var title = UI.Text(e.FridayWindow && !e.IsFriday ? L.tr("ليلة الجمعة") : L.tr("يوم الجمعة"), 12.5, Ink.Gold, true, TextWrapping.NoWrap); title.Margin = new Thickness(0, 0, 8, 0);
            var hadith = UI.Text(L.tr("خير يومٍ طلعت عليه الشمس يوم الجمعة") + " · " + L.tr("رواه مسلم"), 9.5, Ink.Muted, false, TextWrapping.NoWrap);
            head.Children.Add(spark); head.Children.Add(title); head.Children.Add(hadith);
            card.Children.Add(head);

            // al-Kahf | salawat
            var tiles = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            tiles.ColumnDefinitions.Add(new ColumnDefinition()); tiles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7) }); tiles.ColumnDefinitions.Add(new ColumnDefinition());
            var kahf = new StackPanel();
            kahf.Children.Add(UI.Semi(L.tr("سورة الكهف"), 12)); var ks = UI.Text(L.tr("نور ما بين الجمعتين"), 9.5, Ink.Muted); ks.Margin = new Thickness(0, 1, 0, 6); kahf.Children.Add(ks);
            var krow = new StackPanel { Orientation = Orientation.Horizontal };
            var open = UI.Round(new Border { Padding = new Thickness(10, 3, 10, 4), Background = Ink.Wash(0.09), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 6, 0), Child = UI.Text(L.tr("افتحها"), 10.5, Ink.Text, true, TextWrapping.NoWrap) });
            open.MouseLeftButtonUp += (s, ev) => OpenUrl("https://quran.com/18");
            bool read = FridayStore.Kahf;
            var done = UI.Round(new Border { Padding = new Thickness(10, 3, 10, 4), Background = read ? (Brush)AZ.B(Ink.AccentHex, 0.14) : Ink.AccentGradient, Cursor = Cursors.Hand,
                Child = UI.Text(read ? L.tr("قرأتها ✓") : L.tr("قرأتها"), 10.5, read ? Ink.Accent : Ink.OnAccent, true, TextWrapping.NoWrap) });
            done.MouseLeftButtonUp += (s, ev) => { FridayStore.ToggleKahf(); c.Rebuild(); };
            krow.Children.Add(open); krow.Children.Add(done); kahf.Children.Add(krow);
            var kt = new Border { Child = kahf, Padding = new Thickness(9), CornerRadius = new CornerRadius(UI.R), Background = Ink.Card };

            var sal = new Grid { VerticalAlignment = VerticalAlignment.Center };
            sal.ColumnDefinitions.Add(new ColumnDefinition()); sal.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var s1 = UI.Semi(L.tr("الصلاة على النبي ﷺ"), 12); s1.TextWrapping = TextWrapping.NoWrap; s1.TextTrimming = TextTrimming.CharacterEllipsis; st.Children.Add(s1);
            var s2 = UI.Text(L.tr("«أكثِروا من الصلاة عليّ»"), 9.5, Ink.Muted, false, TextWrapping.NoWrap); s2.Margin = new Thickness(0, 1, 0, 0); st.Children.Add(s2);
            if (FridayStore.Salawat > 0)
            {
                var reset = UI.Text(L.tr("صفّر"), 9.5, Ink.Muted, false, TextWrapping.NoWrap); reset.TextDecorations = TextDecorations.Underline; reset.Cursor = Cursors.Hand; reset.Margin = new Thickness(0, 2, 0, 0);
                reset.MouseLeftButtonUp += (s, ev) => { FridayStore.ClearSalawat(); c.Rebuild(); }; st.Children.Add(reset);
            }
            sal.Children.Add(st);
            int n = FridayStore.Salawat;
            var num = UI.Text(n == 0 ? L.tr("ابدأ") : AR.Num(n), n == 0 ? 11.5 : 17, Ink.OnAccent, true, TextWrapping.NoWrap); num.HorizontalAlignment = HorizontalAlignment.Center; num.VerticalAlignment = VerticalAlignment.Center;
            var circle = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(24), Background = Ink.AccentGradient, Cursor = Cursors.Hand, Child = num, ToolTip = L.tr("دوس مع كل صلاة على النبي") };
            circle.MouseLeftButtonUp += (s, ev) => { FridayStore.AddSalawat(); c.Rebuild(); };
            Grid.SetColumn(circle, 1); sal.Children.Add(circle);
            var stile = new Border { Child = sal, Padding = new Thickness(9), CornerRadius = new CornerRadius(UI.R), Background = Ink.Card, MinHeight = 52 };
            tiles.Children.Add(kt); Grid.SetColumn(stile, 2); tiles.Children.Add(stile);
            card.Children.Add(tiles);

            // the five sunan
            var sunan = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 7) };
            foreach (var sn in FridayStore.Sunan)
            {
                string id = sn.Key; var chip = Chip(sn.Value, FridayStore.Done(id), Ink.AccentHex, () => { FridayStore.Toggle(id); c.Rebuild(); });
                chip.Margin = new Thickness(2.5, 0, 2.5, 0); sunan.Children.Add(chip);
            }
            sunan.Margin = new Thickness(-2.5, 0, -2.5, 7);
            card.Children.Add(sunan);

            // the last hour before Maghrib
            var last = new Grid();
            last.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); last.ColumnDefinitions.Add(new ColumnDefinition()); last.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var hs = UI.Text("🤲", 11, Ink.Gold, false, TextWrapping.NoWrap, AZ.Emoji); hs.Margin = new Thickness(4, 0, 7, 0); hs.VerticalAlignment = VerticalAlignment.Center; last.Children.Add(hs);
            string from = e.IsFriday && e.Today.ContainsKey(Prayer.Maghrib) ? AR.Time(e.Today[Prayer.Maghrib].AddHours(-1), e.Tz) : null;
            var l1 = UI.Semi(from != null ? L.trf("ساعة الإجابة: من %@ للمغرب", from) : L.tr("ساعة الإجابة: آخر ساعة يوم الجمعة قبل المغرب"), 11); l1.TextWrapping = TextWrapping.NoWrap; l1.TextTrimming = TextTrimming.CharacterEllipsis;
            var l2 = UI.Text(L.tr("«فالتمسوها آخر ساعة بعد العصر» · أبو داود والنسائي"), 9, Ink.Muted, false, TextWrapping.NoWrap); l2.Margin = new Thickness(0, 1, 0, 0);
            var lt = UI.VStack(l1, l2); lt.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(lt, 1); last.Children.Add(lt);
            bool remind = FridayStore.RemindLastHour;
            var bell = UI.Round(new Border { Padding = new Thickness(9, 3, 9, 4), Background = Ink.Wash(0.08), Cursor = Cursors.Hand, Margin = new Thickness(6, 0, 0, 0),
                Child = UI.Text((remind ? "🔔 " : "🔕 ") + (remind ? L.tr("هفكّرك") : L.tr("فكّرني")), 10.5, remind ? Ink.Accent : Ink.Muted, true, TextWrapping.NoWrap, AZ.Emoji) });
            bell.MouseLeftButtonUp += (s, ev) => { FridayStore.RemindLastHour = !FridayStore.RemindLastHour; c.Rebuild(); };
            Grid.SetColumn(bell, 2); last.Children.Add(bell);
            card.Children.Add(last);

            var bg = new LinearGradientBrush(AZ.C(Ink.GoldHex, 0.14), Ink.WashC(0.03), 45); bg.Freeze();
            return new Border { Child = card, Padding = new Thickness(10), CornerRadius = new CornerRadius(UI.R), Background = bg, BorderBrush = AZ.B(Ink.GoldHex, 0.35), BorderThickness = new Thickness(0.7), Margin = new Thickness(0, 0, 0, 8) };
        }

        // ---------- share the app / suggest ----------
        public const string ShareLink = "https://github.com/abdostudio/az-itqan/releases/latest";
        public const string MakerEmail = "abdstudio.me@gmail.com";
        static string ShareMessage { get { return L.tr("جرّب أداة «إتقان» للويندوز: بتقعد أعلى الشاشة، تفكّرك بالصلاة، وبتقفل الشاشة وقت الأذان لحد ما تصلّي."); } }

        static void Suggest()
        {
            OpenUrl("mailto:" + MakerEmail + "?subject=" + Uri.EscapeDataString(L.tr("اقتراح لأداة إتقان") + " (v" + UpdateChecker.Current + ")"));
        }
        static void ShareWhatsApp()
        {
            string text = Uri.EscapeDataString(ShareMessage + "\n" + ShareLink);
            bool desktop = false;
            try { using (var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("whatsapp")) desktop = k != null; } catch { }
            OpenUrl(desktop ? "whatsapp://send?text=" + text : "https://wa.me/?text=" + text);
        }
        static void ShareTelegram() { OpenUrl("https://t.me/share/url?url=" + Uri.EscapeDataString(ShareLink) + "&text=" + Uri.EscapeDataString(ShareMessage)); }

        static FrameworkElement ShareBar()
        {
            var host = new Grid { HorizontalAlignment = HorizontalAlignment.Right };
            bool open = false;
            Action render = null;
            render = () =>
            {
                host.Children.Clear();
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                if (open)
                {
                    Func<string, Action, Border> chip = (label, act) =>
                    {
                        var b = UI.Round(new Border { Padding = new Thickness(9, 4, 9, 5), Background = Ink.AccentGradient, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 5, 0), Child = UI.Text(label, 10.5, Ink.OnAccent, true, TextWrapping.NoWrap) });
                        b.MouseLeftButtonUp += (s, e) => act(); return b;
                    };
                    var copy = chip(L.tr("انسخ الرابط"), () => { });
                    var copyText = (TextBlock)copy.Child;
                    copy.MouseLeftButtonUp += (s, e) =>
                    {
                        try { Clipboard.SetText(ShareMessage + "\n" + ShareLink); } catch { }
                        copyText.Text = L.tr("اتنسخ ✓");
                        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += (a, d) => { t.Stop(); copyText.Text = L.tr("انسخ الرابط"); }; t.Start();
                    };
                    row.Children.Add(chip(L.tr("واتساب"), ShareWhatsApp)); row.Children.Add(chip(L.tr("تليجرام"), ShareTelegram)); row.Children.Add(copy);
                    var x = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = Ink.Wash(0.07), Cursor = Cursors.Hand, Child = new TextBlock { Text = "✕", FontSize = 9, Foreground = Ink.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                    x.MouseLeftButtonUp += (s, e) => { open = false; render(); }; row.Children.Add(x);
                }
                else
                {
                    var sug = UI.Round(new Border { Padding = new Thickness(10, 4, 10, 5), Background = Ink.Wash(0.07), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 5, 0),
                        Child = UI.Text("✉  " + L.tr("اقتراح"), 10.5, Ink.Muted, true, TextWrapping.NoWrap, AZ.Emoji), ToolTip = L.tr("ابعت اقتراحك على الإيميل") });
                    sug.MouseLeftButtonUp += (s, e) => Suggest();
                    var sh = UI.Round(new Border { Padding = new Thickness(10, 4, 10, 5), Background = AZ.B(Ink.AccentHex, 0.13), BorderBrush = AZ.B(Ink.AccentHex, 0.4), BorderThickness = new Thickness(0.6), Cursor = Cursors.Hand,
                        Child = UI.Text(L.tr("شارك الأداة"), 10.5, Ink.Accent, true, TextWrapping.NoWrap) });
                    sh.MouseLeftButtonUp += (s, e) => { open = true; render(); };
                    row.Children.Add(sug); row.Children.Add(sh);
                }
                host.Children.Add(row);
            };
            render();
            return host;
        }

        // ---------- "share today's card" ----------
        static FrameworkElement ShareTodayCard(PageCtx c)
        {
            var item = StoryPool.Today(); var tint = AZ.C(item.Tint);
            // a small stand-in for the real card (the real one is drawn only when it is exported)
            var mini = new Grid { Width = 30, Height = 53, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true };
            mini.Children.Add(new Border { CornerRadius = new CornerRadius(5), Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(AZ.C(0x01030B), 0), new GradientStop(AZ.C(0x041038), 0.5), new GradientStop(AZ.C(0x02050F), 1) }, 90), BorderBrush = Ink.Wash(0.25), BorderThickness = new Thickness(0.5) });
            mini.Children.Add(new Border { Width = 12, Height = 4, CornerRadius = new CornerRadius(2), Background = Brushes.Black, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) });
            mini.Children.Add(new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(Color.FromArgb(230, 0x0E, 0x15, 0x34)), BorderBrush = new SolidColorBrush(Color.FromArgb(120, tint.R, tint.G, tint.B)), BorderThickness = new Thickness(0.6), VerticalAlignment = VerticalAlignment.Center });
            var t1 = UI.Semi(L.tr("شارك ستوري"), 12); t1.TextWrapping = TextWrapping.NoWrap;
            var t2 = UI.Text(item.Text.Replace("\n", " "), item.IsQuran ? 11 : 10, Ink.Muted, false, TextWrapping.NoWrap, item.IsQuran ? AZ.Quran : null); t2.TextTrimming = TextTrimming.CharacterEllipsis; t2.Margin = new Thickness(0, 2, 0, 0);
            var texts = UI.VStack(t1, t2); texts.VerticalAlignment = VerticalAlignment.Center;
            var go = UI.Round(new Border { Padding = new Thickness(12, 5, 12, 6), Background = Ink.AccentGradient, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), Child = UI.Text("⇪", 12, Ink.OnAccent, true, TextWrapping.NoWrap, AZ.Emoji) });
            var bg = new LinearGradientBrush(AZ.C(item.Tint, 0.10), Ink.WashC(0.03), 0); bg.Freeze();
            var box = Box(ThreeColumns(mini, texts, go), bg, 54, () => { if (c.Actions.OpenStory != null) c.Actions.OpenStory(item); });
            box.BorderBrush = AZ.B(item.Tint, 0.3); box.Padding = new Thickness(10, 6, 10, 6);
            return box;
        }
        // ---------- update banner (under the tabs) ----------
        public static FrameworkElement UpdateBanner()
        {
            var r = UpdateChecker.I.Latest; if (r == null) return null;
            var icon = UI.Text("⬇", 20, Ink.Accent, true, TextWrapping.NoWrap, AZ.Emoji); icon.VerticalAlignment = VerticalAlignment.Center; icon.Margin = new Thickness(0, 0, 10, 0);
            var t1 = UI.Text(L.trf("فيه إصدار جديد %@", r.Version), 12.5, Ink.Text, true, TextWrapping.NoWrap);
            var col = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; col.Children.Add(t1);
            if (!string.IsNullOrEmpty(r.Notes)) { var n = UI.Text(r.Notes, 9.5, Ink.Muted, false, TextWrapping.NoWrap); n.TextTrimming = TextTrimming.CharacterEllipsis; col.Children.Add(n); }
            var go = UI.Round(new Border { Padding = new Thickness(16, 6, 16, 7), Background = Ink.AccentGradient, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0),
                Child = UI.Text(L.tr("حدّث دلوقتي"), 11.5, Ink.OnAccent, true, TextWrapping.NoWrap) });
            go.MouseLeftButtonUp += (s, e) => UpdateChecker.I.DownloadAndInstall(null, null);
            return new Border { Child = ThreeColumns(icon, col, go), Padding = new Thickness(11, 8, 11, 8), CornerRadius = new CornerRadius(UI.R), Background = AZ.B(Ink.AccentHex, 0.12),
                BorderBrush = AZ.B(Ink.AccentHex, 0.6), BorderThickness = new Thickness(1), Margin = new Thickness(18, 4, 18, 0) };
        }
    }
}
