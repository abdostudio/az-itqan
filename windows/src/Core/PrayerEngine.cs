using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AZItqan
{
    /// <summary>Keeps today's times fresh and fires prayer events (port of PrayerEngine.swift).
    /// Idle = one tick per minute; one per second only while the island is open / an alert shows / adhan is &lt;2.5 min away.</summary>
    public sealed class PrayerEngine
    {
        public Dictionary<Prayer, DateTime> Today = new Dictionary<Prayer, DateTime>(), Tomorrow = new Dictionary<Prayer, DateTime>();
        public DateTime? YesterdayIsha;
        public DateTime Now = DateTime.UtcNow;
        /// <summary>Set by the island while it is open / showing an alert (turns on the 1-second tick).</summary>
        public bool LiveSeconds { get { return liveSeconds; } set { if (liveSeconds != value) { liveSeconds = value; Reschedule(); } } }
        bool liveSeconds;
        public int RamadanDays; public int? RamadanDay;

        public event Action<Prayer, DateTime> OnAdhan, OnPreAlert;
        public event Action<Msg, bool> OnReminder;
        public event Action<List<FastingDay>> OnFasting;
        public event Action<DateTime, int> OnSleep;
        public event Action OnHifz, OnUmrah, OnWird, OnSadaqa, OnLastHour;
        public event Action<MorningEvening.Kind> OnAdhkar;
        public event Action<Nafl> OnNafl;
        public event Action<string, Msg> OnRahim;
        /// <summary>Fires on every tick so views can refresh countdowns.</summary>
        public event Action Ticked;

        readonly AppSettings settings; readonly Kv state = Kv.Open("state");
        DispatcherTimer timer; string dayKey = ""; HashSet<string> fired; DateTime lastReminder = DateTime.UtcNow; int reminderCount;
        static readonly Random rnd = new Random();

        public PrayerEngine(AppSettings s)
        {
            settings = s; fired = new HashSet<string>(state.StrList("fired"));
            Recompute();
            settings.Changed += () => Recompute();
            SystemEvents.PowerModeChanged += (a, e) => { if (e.Mode == PowerModes.Resume) OnUi(() => { Recompute(); Tick(); }); };
            SystemEvents.TimeChanged += (a, e) => OnUi(() => { Recompute(); Tick(); });
        }

        static void OnUi(Action a) { var app = System.Windows.Application.Current; if (app != null) app.Dispatcher.BeginInvoke(a); }
        public TimeZoneInfo Tz { get { return settings.Location.TimeZone; } }
        public DateTime LocalNow { get { return TimeZoneInfo.ConvertTimeFromUtc(Now, Tz); } }
        public int Adjust { get { return settings.HijriAdjust; } }

        public void Start()
        {
            timer = new DispatcherTimer(DispatcherPriority.Background);
            timer.Tick += (s, e) => Tick();
            Tick();
        }

        void Reschedule()
        {
            if (timer == null) return;
            timer.Stop();
            bool fast = liveSeconds || (Next.Item2 - Now).TotalSeconds < 150;
            if (fast) timer.Interval = TimeSpan.FromSeconds(1);
            else
            {
                double ms = 60000 - (DateTime.UtcNow.Second * 1000 + DateTime.UtcNow.Millisecond) + 400;
                timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1000, ms));
            }
            timer.Start();
        }

        public void Recompute()
        {
            var calc = settings.Calculator; var tz = Tz;
            Now = DateTime.UtcNow;
            Today = calc.Times(Now);
            var local = TimeZoneInfo.ConvertTimeFromUtc(Now, tz);
            var t = calc.TimesForDay(local.AddDays(1).Year, local.AddDays(1).Month, local.AddDays(1).Day);
            Tomorrow = t;
            var y = local.AddDays(-1);
            var yt = calc.TimesForDay(y.Year, y.Month, y.Day);
            YesterdayIsha = yt.ContainsKey(Prayer.Isha) ? yt[Prayer.Isha] : (DateTime?)null;
            RamadanDays = RamadanPlan.DaysUntil(local, settings.HijriAdjust);
            RamadanDay = RamadanPlan.DayOfRamadan(local, settings.HijriAdjust);
            string key = Stores.DayKey(local);
            if (key != dayKey)
            {
                dayKey = key;
                fired = new HashSet<string>(fired.Where(f => f.EndsWith("@" + key)));
                PersistFired();
            }
            Reschedule();
        }

        // ---- derived state ----

        public Tuple<Prayer, DateTime> Next
        {
            get
            {
                foreach (var p in Prayers.Fard) if (Today.ContainsKey(p) && Today[p] > Now) return Tuple.Create(p, Today[p]);
                return Tuple.Create(Prayer.Fajr, Tomorrow.ContainsKey(Prayer.Fajr) ? Tomorrow[Prayer.Fajr] : Now.AddHours(1));
            }
        }
        public Tuple<Prayer, DateTime> Current
        {
            get
            {
                Tuple<Prayer, DateTime> last = null;
                foreach (var p in Prayers.Fard) if (Today.ContainsKey(p) && Today[p] <= Now) last = Tuple.Create(p, Today[p]);
                if (last != null) return last;
                if (YesterdayIsha.HasValue) return Tuple.Create(Prayer.Isha, YesterdayIsha.Value);
                return null;
            }
        }
        /// <summary>Fuel for the idle line: full after you pray, draining toward the next prayer. Stays empty after the adhan until you confirm.</summary>
        public double Fuel
        {
            get
            {
                var cur = Current;
                if (settings.LockEnabled && cur != null)
                {
                    double since = (Now - cur.Item2).TotalSeconds;
                    if (since >= 0 && since < 3 * 3600 && !PrayerLog.PrayedAt(cur.Item2, Tz).Contains(cur.Item1)) return 0.04;
                }
                return Math.Max(0.04, 1 - Progress);
            }
        }
        public double Progress
        {
            get
            {
                var cur = Current; if (cur == null) return 0;
                double total = (Next.Item2 - cur.Item2).TotalSeconds; if (total <= 0) return 0;
                return Math.Min(1, Math.Max(0, (Now - cur.Item2).TotalSeconds / total));
            }
        }
        public bool IsFriday { get { return LocalNow.DayOfWeek == DayOfWeek.Friday; } }
        /// <summary>The Friday card's window: from Thursday's Asr until the Friday prayer.</summary>
        public bool FridayWindow
        {
            get
            {
                var d = LocalNow.DayOfWeek;
                if (d == DayOfWeek.Thursday && Today.ContainsKey(Prayer.Asr)) return Now >= Today[Prayer.Asr];
                if (d == DayOfWeek.Friday && Today.ContainsKey(Prayer.Dhuhr)) return Now < Today[Prayer.Dhuhr];
                return false;
            }
        }
        public List<FastingDay> FastingTomorrow { get { return Fasting.Reasons(LocalNow.AddDays(1), settings.HijriAdjust); } }

        // ---- events ----

        void Tick()
        {
            try { TickInner(); } catch { }
            var t = Ticked; if (t != null) t();
            Reschedule();
        }

        void TickInner()
        {
            Now = DateTime.UtcNow;
            var local = LocalNow;
            if (Stores.DayKey(local) != dayKey) Recompute();

            var lockWindow = TimeSpan.FromMinutes(Math.Max(1, settings.LockMinutes));
            foreach (var p in Prayers.Fard)
            {
                if (!Today.ContainsKey(p)) continue; var t = Today[p];
                if (Now >= t && Now < t + lockWindow && Mark("adhan-" + p.Key())) { var h = OnAdhan; if (h != null) h(p, t); }
                var pre = TimeSpan.FromMinutes(settings.PreAlertMinutes);
                if (pre > TimeSpan.Zero && Now >= t - pre && Now < t.AddSeconds(-30) && Mark("pre-" + p.Key())) { var h = OnPreAlert; if (h != null) h(p, t); }
            }

            // Morning adhkar after Fajr (once the lock is over), evening after Asr.
            if (settings.AdhkarReminders)
            {
                var delay = TimeSpan.FromMinutes(settings.LockMinutes + 5);
                if (Has(Prayer.Fajr) && Has(Prayer.Dhuhr) && Now >= Today[Prayer.Fajr] + delay && Now < Today[Prayer.Dhuhr]
                    && !MorningEvening.IsDone(MorningEvening.Kind.Morning) && Mark("adhkar-morning")) { var h = OnAdhkar; if (h != null) h(MorningEvening.Kind.Morning); }
                if (Has(Prayer.Asr) && Has(Prayer.Maghrib) && Now >= Today[Prayer.Asr] + delay && Now < Today[Prayer.Maghrib]
                    && !MorningEvening.IsDone(MorningEvening.Kind.Evening) && Mark("adhkar-evening")) { var h = OnAdhkar; if (h != null) h(MorningEvening.Kind.Evening); }
            }

            // Daily Quran portion after the chosen prayer.
            if (settings.WirdEnabled)
            {
                var wp = Prayers.FromKey(settings.WirdAfter);
                if (Has(wp) && Now >= Today[wp].AddMinutes(settings.LockMinutes + 5) && Now < Today[wp].AddHours(6))
                {
                    QuranWird.Refresh();
                    if (!QuranWird.DoneToday && Mark("wird")) { var h = OnWird; if (h != null) h(); }
                }
            }

            // Duha: from 45% between sunrise and Dhuhr until 15 min before Dhuhr.
            var duha = NaflInfo.TimeOf(Nafl.Duha, Today, Tomorrow);
            if (settings.DuhaReminder && duha.HasValue && Has(Prayer.Dhuhr) && Now >= duha.Value && Now < Today[Prayer.Dhuhr].AddMinutes(-15)
                && !NaflInfo.Did(Nafl.Duha, local) && Mark("duha")) { var h = OnNafl; if (h != null) h(Nafl.Duha); }
            // Qiyam: last third of the night until 10 min before Fajr.
            var w = QiyamWindow();
            if (settings.QiyamReminder && w != null && Now >= w.Item1 && Now < w.Item2.AddMinutes(-10) && Mark("qiyam")) { var h = OnNafl; if (h != null) h(Nafl.Qiyam); }

            // Sadaqa reminder after Dhuhr.
            if (settings.SadaqaReminder != "off" && Has(Prayer.Dhuhr) && (settings.SadaqaReminder == "daily" || IsFriday)
                && Now >= Today[Prayer.Dhuhr].AddMinutes(settings.LockMinutes + 25) && Now < Today[Prayer.Dhuhr].AddHours(5)
                && !SadaqaLog.Gave() && Mark("sadaqa")) { var h = OnSadaqa; if (h != null) h(); }

            CheckRahim();

            // Bedtime for Fajr: Fajr − sleep hours − 30 min wind-down; only if the PC is in use; at most twice a night.
            if (settings.SleepReminder)
            {
                DateTime? nextFajr = Has(Prayer.Fajr) && Now < Today[Prayer.Fajr] ? Today[Prayer.Fajr] : (Tomorrow.ContainsKey(Prayer.Fajr) ? Tomorrow[Prayer.Fajr] : (DateTime?)null);
                if (nextFajr.HasValue)
                {
                    var f = nextFajr.Value; var bed = f.AddHours(-settings.SleepHours).AddMinutes(-30);
                    if (Now >= bed && Now < f.AddMinutes(-45) && Native.IdleSeconds() < 120)
                    {
                        string k = "sleep." + (long)(f - new DateTime(1970, 1, 1)).TotalSeconds;
                        double first = state.Dbl(k + ".1"), nowS = (Now - new DateTime(1970, 1, 1)).TotalSeconds;
                        if (first == 0) { state.Set(k + ".1", nowS); var h = OnSleep; if (h != null) h(f, (int)(f - Now).TotalHours); }
                        else if (state.Dbl(k + ".2") == 0 && nowS - first >= 30 * 60) { state.Set(k + ".2", nowS); var h = OnSleep; if (h != null) h(f, (int)(f - Now).TotalHours); }
                    }
                }
            }

            // Himma: daily memorisation 20 min after Asr; Umrah box on Fridays an hour after Dhuhr.
            if (Has(Prayer.Asr) && Has(Prayer.Maghrib) && Now >= Today[Prayer.Asr].AddMinutes(20) && Now < Today[Prayer.Maghrib]
                && Hifz.HasPlan && !Hifz.DoneToday && Mark("hifz")) { var h = OnHifz; if (h != null) h(); }
            if (IsFriday && Has(Prayer.Dhuhr) && Has(Prayer.Asr) && Now >= Today[Prayer.Dhuhr].AddHours(1) && Now < Today[Prayer.Asr]
                && Umrah.Cost > 0 && Umrah.Saved < Umrah.Cost && Mark("umrah")) { var h = OnUmrah; if (h != null) h(); }
            // Friday's last hour before Maghrib, when du'a is hoped to be answered
            if (IsFriday && FridayStore.RemindLastHour && Today.ContainsKey(Prayer.Maghrib) && Now >= Today[Prayer.Maghrib].AddHours(-1) && Now < Today[Prayer.Maghrib].AddMinutes(-10) && Mark("ijaba")) { var h = OnLastHour; if (h != null) h(); }

            // Fasting reminder: the evening before, 20 minutes after Maghrib.
            if (settings.FastingReminders && Has(Prayer.Maghrib) && Has(Prayer.Isha) && Now >= Today[Prayer.Maghrib].AddMinutes(20) && Now < Today[Prayer.Isha].AddHours(3))
            {
                var reasons = FastingTomorrow;
                if (reasons.Count > 0 && Mark("fast")) { var h = OnFasting; if (h != null) h(reasons); }
            }

            // Periodic dhikr / Palestine reminders, kept away from prayer times.
            if (settings.ReminderMinutes > 0 && (Now - lastReminder).TotalMinutes >= settings.ReminderMinutes && (settings.AlwaysShowDhikr || !NearPrayer))
            {
                bool pal; var m = MakeReminder(out pal);
                var h = OnReminder; if (h != null) h(m, pal);
            }
        }

        bool Has(Prayer p) { return Today.ContainsKey(p); }

        void CheckRahim()
        {
            var lockT = TimeSpan.FromMinutes(settings.LockMinutes);
            if (settings.RahimReminders && Has(Prayer.Asr) && Has(Prayer.Isha) && Now >= Today[Prayer.Asr] + lockT + TimeSpan.FromMinutes(30) && Now < Today[Prayer.Isha].AddHours(3))
            {
                var r = Rahim.Due(DateTime.Now);
                if (r != null && Mark("rahim-" + r.Id + "-" + r.Snoozes)) { var h = OnRahim; if (h != null) h(r.Id, Rahim.Rot.Pick(Content.RahimHadith)); }
            }
            if (settings.RahimWeekly && IsFriday && Has(Prayer.Dhuhr) && Now >= Today[Prayer.Dhuhr] + lockT + TimeSpan.FromHours(1) && Now < Today[Prayer.Dhuhr].AddHours(6) && Mark("rahim-weekly"))
            { var h = OnRahim; if (h != null) h(null, Rahim.Rot.Pick(Content.RahimHadith)); }
            if (settings.RahimSeasons && Has(Prayer.Sunrise) && Has(Prayer.Maghrib) && Now >= Today[Prayer.Sunrise].AddMinutes(90) && Now < Today[Prayer.Maghrib])
            {
                int d, m, y; Hijri.Components(LocalNow, settings.HijriAdjust, out d, out m, out y);
                Msg line = null;
                if (m == 9 && d == 1) line = new Msg(L.tr("رمضان كريم… ابعت تهنئة لأهلك، وكلّم الكبار فيهم"), L.tr("صلة الرحم في رمضان أجرها مضاعف بإذن الله"));
                if (m == 10 && d == 1) line = new Msg(L.tr("عيد مبارك… كلّم أهلك وعيّد عليهم، وابدأ بالكبار"), L.tr("تقبّل الله منا ومنكم"));
                if (m == 12 && d == 10) line = new Msg(L.tr("عيد أضحى مبارك… عيّد على أهلك وصِل اللي بعيد عنك"), L.tr("تقبّل الله منا ومنكم"));
                if (line != null && Mark("rahim-season")) { var h = OnRahim; if (h != null) h(null, line); }
            }
        }

        /// <summary>The current night's last third: (start, Fajr).</summary>
        public Tuple<DateTime, DateTime> QiyamWindow()
        {
            if (Has(Prayer.Fajr) && Now < Today[Prayer.Fajr] && Has(Prayer.Maghrib))
            {
                var f = Today[Prayer.Fajr]; var ym = Today[Prayer.Maghrib].AddDays(-1);
                return Tuple.Create(ym.AddSeconds((f - ym).TotalSeconds * 2 / 3), f);
            }
            if (Has(Prayer.Maghrib) && Tomorrow.ContainsKey(Prayer.Fajr))
            {
                var m = Today[Prayer.Maghrib]; var f = Tomorrow[Prayer.Fajr];
                return Tuple.Create(m.AddSeconds((f - m).TotalSeconds * 2 / 3), f);
            }
            return null;
        }

        /// <summary>Next dhikr in the rotation (some are Palestine / Ummah duas, some about Ramadan when near).</summary>
        public Msg MakeReminder(out bool palestine)
        {
            lastReminder = DateTime.UtcNow; reminderCount++; palestine = false;
            int slot = reminderCount % 10;
            if ((slot == 2 || slot == 7) && settings.PalestineReminders) { palestine = true; return MessagePicker.PalestineDuaR.Pick(Content.PalestineDuas); }
            if (slot == 4) return MessagePicker.UmmahR.Pick(Content.UmmahDuas);
            if (slot == 6)
            {
                if (RamadanDay.HasValue) return new Msg(L.trf("رمضان كريم · اليوم %@ من رمضان", AR.Num(RamadanDay.Value)));
                if (RamadanDays >= 1 && RamadanDays <= 120) return new Msg(L.trf("رمضان بعد %@ يوم… جهّزت خطتك؟", AR.Num(RamadanDays)));
            }
            if (slot == 9 || slot == 2 || slot == 7) return MessagePicker.DuaR.Pick(Content.Duas);
            return MessagePicker.DhikrR.Pick(Content.Dhikr);
        }

        bool NearPrayer
        {
            get
            {
                foreach (var p in Prayers.Fard)
                {
                    if (!Has(p)) continue; double d = (Now - Today[p]).TotalSeconds;
                    if (d > -15 * 60 && d < settings.LockMinutes * 60 + 5 * 60) return true;
                }
                return false;
            }
        }

        bool Mark(string name)
        {
            string key = name + "@" + dayKey;
            if (fired.Contains(key)) return false;
            fired.Add(key); PersistFired(); return true;
        }
        void PersistFired() { state.Set("fired", fired.Cast<object>().ToList()); }

        /// <summary>When a prayer's time runs out.</summary>
        public DateTime PrayerEnds(Prayer p, DateTime adhan)
        {
            DateTime? end = null;
            Func<Dictionary<Prayer, DateTime>, Prayer, DateTime?> g = (d, k) => d.ContainsKey(k) ? d[k] : (DateTime?)null;
            switch (p)
            {
                case Prayer.Fajr: end = g(Today, Prayer.Sunrise); break;
                case Prayer.Dhuhr: end = g(Today, Prayer.Asr); break;
                case Prayer.Asr: end = g(Today, Prayer.Maghrib); break;
                case Prayer.Maghrib: end = g(Today, Prayer.Isha); break;
                case Prayer.Isha: end = g(Tomorrow, Prayer.Fajr); break;
            }
            if (end.HasValue && end.Value > adhan) return end.Value;
            return adhan.AddHours(2);
        }
    }
}
