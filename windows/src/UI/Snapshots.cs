using System;
using System.Collections.Generic;
using System.IO;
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

            var steps = new Queue<KeyValuePair<string, Action>>();
            Action<string, Action> add = (name, act) => steps.Enqueue(new KeyValuePair<string, Action>(name, act));
            add("0-idle", () => { });
            for (int i = 0; i < 5; i++) { int tab = i; add("1-tab" + tab, () => island.OpenAtTab(tab)); }
            add("1-reader", () => island.OpenReader(MorningEvening.Kind.Morning));
            add("1-reader-evening", () => island.OpenReader(MorningEvening.Kind.Evening));
            add("2-peek", () => { island.OpenAtTab(0); island.GoIdle(); island.ShowAlert(new Alert { Kind = "peek", Peek = true, Text = "سبحان الله وبحمده، سبحان الله العظيم", Source = "متفق عليه", Seconds = 30 }); });
            add("3-alert", () => { island.DismissAlert(); island.ShowAlert(new Alert { Kind = "info", Icon = "🔔", Title = "قرّب ميعاد العصر", Text = "الأذان بعد ١٠ د — احفظ شغلك", Seconds = 30 }.Add("ابعت لصاحبك", () => { }, true)); });
            add("3-alert2", () => { island.DismissAlert(); island.ShowAlert(new Alert { Kind = "info", Icon = "🌙", Title = "تذكير بالصيام", Text = "بكرة الاثنين إن شاء الله — نوِيت؟", Seconds = 30 }.Add("نويت", () => { }, true).Add("مش المرة دي", () => { })); });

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
                    bool isLock = pending.Contains("lock");
                    Save(isLock ? (Window)shot : island, Path.Combine(folder, pending + ".png"), isLock ? 0.6 : 1.5, isLock ? shot.Background : AZ.B(0x8A8F98));
                    if (isLock) shot.ForceClose();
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
