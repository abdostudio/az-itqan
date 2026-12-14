using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AZItqan
{
    /// <summary>`--snapshot &lt;folder&gt;` renders the island and prayer screen to PNG files for design review (like the Mac app).</summary>
    public static class Snapshots
    {
        public static void Run(string folder)
        {
            Directory.CreateDirectory(folder);
            var engine = new PrayerEngine(AppSettings.I);
            IslandWindow.IgnoreHover = true;
            var island = new IslandWindow(engine, new IslandActions());
            island.Show();
            engine.Start();

            // quick self-check of the city helpers, written next to the pictures
            var self = new System.Text.StringBuilder();
            var guess = CityDetect.FromTimeZone();
            self.AppendLine("time zone " + TimeZoneInfo.Local.Id + " -> " + (guess == null ? "none" : guess.NameEn + " (" + guess.CountryEn + ")"));
            foreach (var q in new[] { "القاهره", "اسكندريه", "الاسكندرية", "mansoura", "jed", "الرياض", "london", "مصر" })
                self.AppendLine("search '" + q + "': " + string.Join(", ", Cities.Search(q).Take(4).Select(c => c.NameEn)));
            double km; var near = CityDetect.Nearest(31.2, 29.9, out km); self.AppendLine("nearest to 31.2,29.9: " + near.NameEn + " " + Math.Round(km) + " km");
            // the journal: save, read back, browse and clear an entry on a far-away date (nothing of yours is touched)
            var jd = new DateTime(2000, 1, 1);
            var je = new JournalEntry { Ayah = "test ayah", ReadNext = "test read", DuaSelf = "test dua", Surahs = new List<string> { "الإخلاص" } };
            Journal.Save(je, jd);
            var back = Journal.Entry(jd);
            self.AppendLine("journal save/read: " + (back.Ayah == "test ayah" && back.ReadNext == "test read" && back.DuaSelf == "test dua" && back.Surahs.Count == 1 && !back.IsEmpty ? "OK" : "FAILED"));
            Journal.Save(new JournalEntry(), jd);
            self.AppendLine("journal clear: " + (Journal.Entry(jd).IsEmpty ? "OK" : "FAILED"));
            self.AppendLine("journal week view builds: " + (JournalWeek.Build(() => { }) != null ? "OK" : "FAILED"));
            // story export: render, save to Downloads (then remove it again) and read the PNG back
            try
            {
                var st = StoryPool.Pick(StoryItem.Kind.Dhikr, engine); var simg = StoryCardView.Render(st);
                var spath = StoryCardView.Save(simg, false, false);
                self.AppendLine("story save: " + (spath != null && File.Exists(spath) && new FileInfo(spath).Length > 50000 ? "OK (" + new FileInfo(spath).Length / 1024 + " KB, " + simg.PixelWidth + "x" + simg.PixelHeight + ")" : "FAILED"));
                if (spath != null && File.Exists(spath)) File.Delete(spath);
                self.AppendLine("story pool: dhikr " + StoryPool.Items(StoryItem.Kind.Dhikr).Count + ", dua " + StoryPool.Items(StoryItem.Kind.Dua).Count + ", ayah " + StoryPool.Items(StoryItem.Kind.Ayah).Count + ", tafsir " + StoryPool.Items(StoryItem.Kind.Tafsir).Count + ", hadith " + StoryPool.Items(StoryItem.Kind.Hadith).Count);
            }
            catch (Exception ex) { self.AppendLine("story export FAILED: " + ex.Message); }
            File.WriteAllText(Path.Combine(folder, "selftest.txt"), self.ToString());

            var steps = new Queue<KeyValuePair<string, Action>>();
            Action<string, Action> add = (name, act) => steps.Enqueue(new KeyValuePair<string, Action>(name, act));
            add("0-idle", () => { });
            for (int i = 0; i < 5; i++) { int tab = i; add("1-tab" + tab, () => island.OpenAtTab(tab)); }
            add("1-reader", () => island.OpenReader(MorningEvening.Kind.Morning));
            add("1-reader-evening", () => island.OpenReader(MorningEvening.Kind.Evening));
            add("2-peek", () => { island.OpenAtTab(0); island.GoIdle(); island.ShowAlert(new Alert { Kind = "peek", Peek = true, Text = "سبحان الله وبحمده، سبحان الله العظيم", Source = "متفق عليه", Seconds = 30 }); });
            add("3-alert", () => { island.DismissAlert(); island.ShowAlert(new Alert { Kind = "info", Icon = "🔔", Title = "قرّب ميعاد العصر", Text = "الأذان بعد ١٠ د — احفظ شغلك", Seconds = 30 }.Add("ابعت لصاحبك", () => { }, true)); });
            add("3-alert2", () => { island.DismissAlert(); island.ShowAlert(new Alert { Kind = "info", Icon = "🌙", Title = "تذكير بالصيام", Text = "بكرة الاثنين إن شاء الله — نوِيت؟", Seconds = 30 }.Add("نويت", () => { }, true).Add("مش المرة دي", () => { })); });

            // 1.7 pieces: Friday card (shown on any day for the picture), hadith reader
            add("0-friday", () => { FridayStore.Preview = true; island.OpenAtTab(0); });
            add("0-hadith", () => { FridayStore.Preview = false; island.OpenHadith(true); });
            add("0-hadith-back", () => { island.OpenHadith(false); });
            add("0-himma", () => island.OpenAtTab(3));
            add("0-report", () => island.OpenAtTab(4));
            // the prayer screen at several screen sizes (logical pixels), drawn off-screen
            LockWindow shot = null;
            var sizes = new[] { new Size(1920, 1080), new Size(1536, 864), new Size(1366, 768), new Size(1280, 720), new Size(1080, 1920) };
            foreach (var sz in sizes)
            {
                var size = sz;
                add("4-lock-" + size.Width + "x" + size.Height, () => shot = LockShot(size, Prayer.Asr));
            }
            add("5-lock-fajr", () => shot = LockShot(new Size(1920, 1080), Prayer.Fajr));
            add("6-lock-proof", () => { shot = LockShot(new Size(1366, 768), Prayer.Asr); shot.OpenProof(); });

            // the app's own windows, shown far off-screen and rendered from there
            Window win = null;
            var settings = new SettingsWindow(engine, () => { }, why => { });
            var journal = new JournalWindow(); var guide = new GuideWindow(); var ramadan = new RamadanWindow();
            Action<Window, Action> showOff = (w, show) => { w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -30000; w.Top = 0; win = w; show(); };
            foreach (var pp in new[] { new[] { 0, 0 }, new[] { 0, 1 }, new[] { 1, 0 }, new[] { 1, 1 }, new[] { 2, 0 }, new[] { 2, 1 }, new[] { 3, 1 }, new[] { 3, 2 }, new[] { 5, 2 } })
            { int pg = pp[0], pt = pp[1]; add("7-settings" + pg + "-" + pt, () => showOff(settings, () => settings.ShowTab(pg, pt))); }
            add("7-journal", () => showOff(journal, journal.ShowIt));
            add("7-guide", () => showOff(guide, guide.ShowIt));
            add("7-ramadan", () => showOff(ramadan, ramadan.ShowIt));

            // other island colours: the open island, the prayer screen and a window
            foreach (var themeId in new[] { "light", "royal", "lime" })
            {
                var id = themeId;
                add("8-" + id + "-island", () => { IslandTheme.Override = IslandTheme.Presets.First(p => p.Id == id); island.OpenAtTab(0); });
                add("8-" + id + "-lock", () => { IslandTheme.Override = IslandTheme.Presets.First(p => p.Id == id); shot = LockShot(new Size(1366, 768), Prayer.Asr); });
                add("8-" + id + "-win", () => { IslandTheme.Override = IslandTheme.Presets.First(p => p.Id == id); showOff(settings, () => settings.ShowTab(1)); });
            }
            add("9-reset", () => { IslandTheme.Override = null; island.OpenAtTab(0); });
            // story cards: one of each kind, a feed post, and the share window
            var storyWin = new StoryWindow(engine);
            foreach (var kind in StoryPool.Kinds)
            {
                var kd = kind;
                add("a-story-" + kd, () => { var it = StoryPool.Pick(kd, engine); it.Notch = StoryNotch.Text(StoryNotchLabel.Next, it, engine); var img = StoryCardView.Render(it); File.WriteAllBytes(Path.Combine(folder, "a-story-" + kd + ".png"), StoryCardView.Png(img)); });
            }
            add("a-story-post", () => { var it = StoryPool.Pick(StoryItem.Kind.Ayah, engine); it.Notch = StoryNotch.Text(StoryNotchLabel.Hijri, it, engine); var img = StoryCardView.Render(it, true); File.WriteAllBytes(Path.Combine(folder, "a-story-post.png"), StoryCardView.Png(img)); });
            add("7-story-window", () => showOff(storyWin, () => storyWin.ShowStory(null)));
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };
            string pending = null;
            Action next = () =>
            {
                if (steps.Count == 0) { Application.Current.Shutdown(); return; }
                var s = steps.Dequeue(); pending = s.Key;
                try { s.Value(); } catch (Exception ex) { File.AppendAllText(Path.Combine(folder, "errors.txt"), s.Key + ": " + ex + Environment.NewLine); }
            };
            timer.Tick += (a, b) =>
            {
                try
                {
                    if (pending.StartsWith("a-story")) { next(); return; }
                    bool isLock = pending.Contains("lock"), isWin = pending.StartsWith("7-") || pending.EndsWith("-win");
                    Window target = isWin ? win : isLock ? (Window)shot : island;
                    Save(target, Path.Combine(folder, pending + ".png"), isLock ? 0.6 : isWin ? 1.0 : 1.5, isLock || isWin ? target.Background : AZ.B(0x8A8F98));
                    if (isLock) shot.ForceClose();
                    if (isWin) target.Hide();
                }
                catch (Exception ex) { File.AppendAllText(Path.Combine(folder, "errors.txt"), pending + ": " + ex + Environment.NewLine); }
                next();
            };
            next(); timer.Start();
        }

        static LockWindow LockShot(Size size, Prayer prayer)
        {
            var m = new LockModel { Prayer = prayer, IsTest = true, AdhanTime = DateTime.UtcNow, ShownAt = DateTime.UtcNow, DoneAfter = 180, SnoozeWindowEnd = DateTime.UtcNow.AddMinutes(10) };
            string head; Msg msg; MessagePicker.AdhanMessage(prayer, false, out head, out msg);
            m.Headline = head; m.Message = msg; m.Palestine = MessagePicker.PalestineR.Pick(Content.PalestineItems);
            m.ProofDua = LockModel.ProofDuas[0]; m.Pledge = LockModel.Pledges[0].Text;
            var w = new LockWindow(m, true, LockController.ArchScale(size.Height), r => { }, () => false);
            w.Left = -30000; w.Top = 0; w.Width = size.Width; w.Height = size.Height; w.Topmost = false; w.ShowActivated = false;
            w.Show(); w.FadeTo(1, 1); w.Tick();
            return w;
        }

        static void Save(Window w, string path, double scale, Brush backdrop)
        {
            var root = (FrameworkElement)w.Content;
            root.UpdateLayout();
            double width = w.ActualWidth, height = w.ActualHeight;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var area = new Rect(0, 0, width, height + 12);
                dc.DrawRectangle(backdrop, null, area);
                // a right-to-left visual is drawn mirrored when taken out of its window: mirror it back
                if (root.FlowDirection == FlowDirection.RightToLeft) dc.PushTransform(new ScaleTransform(-1, 1, width / 2, 0));
                dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top,
                    ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, width, height) }, null, new Rect(0, 0, width, height));
                if (root.FlowDirection == FlowDirection.RightToLeft) dc.Pop();
            }
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(width * scale), (int)Math.Ceiling((height + 12) * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bmp.Render(visual);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = File.Create(path)) png.Save(f);
        }
    }
}
