using System;
using System.Drawing;
using System.Windows.Forms;

namespace AZItqan
{
    /// <summary>System-tray icon: next prayer in the tooltip, menu with times and shortcuts.</summary>
    public sealed class TrayIcon : IDisposable
    {
        readonly NotifyIcon icon = new NotifyIcon(); readonly ContextMenuStrip menu = new ContextMenuStrip(); readonly PrayerEngine engine;
        public Action Settings, Journal, Guide, Ramadan, TestLock, Exit, Updates; public Action<MorningEvening.Kind> Adhkar;

        public TrayIcon(PrayerEngine e)
        {
            engine = e;
            icon.Icon = AppIcon.Tray(); icon.Visible = true; icon.ContextMenuStrip = menu;
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkColors()); menu.ForeColor = Color.White; menu.BackColor = Color.FromArgb(13, 26, 69);
            menu.Font = new Font("Segoe UI", 10f); menu.ShowImageMargin = false;
            if (!Lang.En) { menu.RightToLeft = RightToLeft.Yes; }
            menu.Opening += (s, a) => Rebuild();
            icon.MouseDoubleClick += (s, a) => { if (Settings != null) Settings(); };
            Update();
        }

        public void Update()
        {
            try
            {
                var n = engine.Next; string t = n.Item1.Arabic(engine.IsFriday && n.Item1 == Prayer.Dhuhr) + " · " + AR.Countdown((n.Item2 - engine.Now).TotalSeconds) + " · " + AR.Time(n.Item2, engine.Tz, true);
                icon.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            }
            catch { }
        }

        void Rebuild()
        {
            menu.Items.Clear();
            foreach (var p in Prayers.All)
            {
                string time = engine.Today.ContainsKey(p) ? AR.Time(engine.Today[p], engine.Tz, true) : "—";
                var it = new ToolStripMenuItem(p.Arabic(engine.IsFriday && p == Prayer.Dhuhr) + "    " + time) { Enabled = true };
                bool next = p == engine.Next.Item1 && p != Prayer.Sunrise;
                it.Font = new Font(menu.Font, next ? FontStyle.Bold : FontStyle.Regular); it.ForeColor = next ? Color.FromArgb(212, 255, 36) : Color.White; it.Click += (s, a) => { };
                menu.Items.Add(it);
            }
            menu.Items.Add(new ToolStripSeparator());
            Add(MorningEvening.Title(MorningEvening.Kind.Morning), () => { if (Adhkar != null) Adhkar(MorningEvening.Kind.Morning); });
            Add(MorningEvening.Title(MorningEvening.Kind.Evening), () => { if (Adhkar != null) Adhkar(MorningEvening.Kind.Evening); });
            Add(L.tr("يومياتي"), () => { if (Journal != null) Journal(); });
            Add(L.tr("إزاي أصلّي صح؟"), () => { if (Guide != null) Guide(); });
            Add(L.tr("خطة رمضان"), () => { if (Ramadan != null) Ramadan(); });
            menu.Items.Add(new ToolStripSeparator());
            Add(L.tr("الإعدادات"), () => { if (Settings != null) Settings(); });
            Add(L.tr("جرّب شاشة الصلاة"), () => { if (TestLock != null) TestLock(); });
            menu.Items.Add(new ToolStripSeparator());
            Add(L.tr("خروج"), () => { if (Exit != null) Exit(); });
        }
        void Add(string text, Action a) { var it = new ToolStripMenuItem(text); it.Click += (s, e) => a(); menu.Items.Add(it); }

        public void Dispose() { icon.Visible = false; icon.Dispose(); menu.Dispose(); }

        sealed class DarkColors : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return Color.FromArgb(40, 255, 255, 255); } }
            public override Color MenuItemBorder { get { return Color.FromArgb(60, 255, 255, 255); } }
            public override Color MenuBorder { get { return Color.FromArgb(70, 255, 255, 255); } }
            public override Color ToolStripDropDownBackground { get { return Color.FromArgb(13, 26, 69); } }
            public override Color ImageMarginGradientBegin { get { return Color.FromArgb(13, 26, 69); } }
            public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(13, 26, 69); } }
            public override Color ImageMarginGradientEnd { get { return Color.FromArgb(13, 26, 69); } }
            public override Color SeparatorDark { get { return Color.FromArgb(70, 255, 255, 255); } }
            public override Color SeparatorLight { get { return Color.FromArgb(0, 0, 0, 0); } }
        }
    }
}
