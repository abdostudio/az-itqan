using System;
using System.Collections.Generic;
using System.Linq;

namespace AZItqan
{
    /// <summary>All user preferences, persisted in %APPDATA%\AZ Itqan\settings.json. <see cref="Changed"/> fires on any change.</summary>
    public sealed class AppSettings
    {
        public static readonly AppSettings I = new AppSettings();
        readonly Kv k = Kv.Open("settings");
        public event Action Changed;
        AppSettings() { }

        void Set(string key, object v) { k.Set(key, v); var c = Changed; if (c != null) c(); }

        // Island colour (IslandTheme.swift) and how the island opens
        public string IslandThemeId { get { return k.Str("islandTheme", "az"); } set { Set("islandTheme", value); } }
        public int IslandColorA { get { return k.Int("islandColorA", 0x061230); } set { Set("islandColorA", value); } }
        public int IslandColorB { get { return k.Int("islandColorB", 0x5968F3); } set { Set("islandColorB", value); } }
        /// <summary>"hover" (half a second), "slow" (a second) or "click" (never by hovering).</summary>
        public string NotchOpen { get { return k.Str("notchOpen", "hover"); } set { Set("notchOpen", value); } }
        // Location & calculation
        public string CityId { get { return k.Str("cityID", "cairo"); } set { Set("cityID", value); } }
        public string MethodId { get { return k.Str("methodID", "egypt"); } set { Set("methodID", value); } }
        public bool Hanafi { get { return k.Str("asrSchool", "shafi") == "hanafi"; } set { Set("asrSchool", value ? "hanafi" : "shafi"); } }
        public HighLat HighLatRule { get { var s = k.Str("highLat", "angleBased"); return s == "middleOfNight" ? HighLat.MiddleOfNight : s == "seventhOfNight" ? HighLat.SeventhOfNight : HighLat.AngleBased; }
            set { Set("highLat", value == HighLat.MiddleOfNight ? "middleOfNight" : value == HighLat.SeventhOfNight ? "seventhOfNight" : "angleBased"); } }
        public int HijriAdjust { get { return k.Int("hijriAdjust"); } set { Set("hijriAdjust", Math.Max(-2, Math.Min(2, value))); } }
        public int Offset(Prayer p) { return Json.I(k.Dict("offsets").ContainsKey(p.Key()) ? k.Dict("offsets")[p.Key()] : 0); }
        public void SetOffset(Prayer p, int v)
        {
            var d = k.Dict("offsets"); d[p.Key()] = Math.Max(-30, Math.Min(30, v)); Set("offsets", d);
        }
        /// <summary>True once the city was picked automatically from the PC's time zone (done once, on the first run).</summary>
        public bool CityAutoDone { get { return k.Bool("cityAutoDone", false); } set { Set("cityAutoDone", value); } }
        public bool LocationConfirmed { get { return k.Bool("locationConfirmed", false); } set { Set("locationConfirmed", value); } }

        // Prayer screen
        public bool LockEnabled { get { return k.Bool("lockEnabled", true); } set { Set("lockEnabled", value); } }
        public List<string> LockPrayers { get { return k.Has("lockPrayers") ? k.StrList("lockPrayers") : Prayers.Fard.Select(p => p.Key()).ToList(); } set { Set("lockPrayers", value.Cast<object>().ToList()); } }
        public int LockMinutes { get { return k.Int("lockMinutes", 10); } set { Set("lockMinutes", value); } }
        public int DoneAfterMinutes { get { return k.Int("doneAfterMinutes", 3); } set { Set("doneAfterMinutes", value); } }
        public int SnoozeMinutes { get { return k.Int("snoozeMinutes", 5); } set { Set("snoozeMinutes", value); } }
        public int MaxSnoozes { get { return Math.Min(2, k.Int("maxSnoozes", 1)); } set { Set("maxSnoozes", value); } }
        public int SnoozeWindowMinutes { get { return k.Int("snoozeWindowMinutes", 10); } set { Set("snoozeWindowMinutes", value); } }
        public int FollowUpMinutes { get { return k.Int("followUpMinutes", 20); } set { Set("followUpMinutes", value); } }
        public bool DeferInMeetings { get { return k.Bool("deferInMeetings", true); } set { Set("deferInMeetings", value); } }
        public double EmergencyHoldSeconds { get { return 2; } }
        public bool Locks(Prayer p) { return LockEnabled && LockPrayers.Contains(p.Key()); }
        public void ToggleLock(Prayer p, bool on)
        {
            var s = new HashSet<string>(LockPrayers);
            if (on) s.Add(p.Key()); else s.Remove(p.Key());
            LockPrayers = Prayers.Fard.Select(x => x.Key()).Where(s.Contains).ToList();
        }

        // Alerts
        public int PreAlertMinutes { get { return k.Int("preAlertMinutes", 10); } set { Set("preAlertMinutes", value); } }
        public int ReminderMinutes { get { return k.Int("reminderMinutes", 10); } set { Set("reminderMinutes", value); } }
        public bool PalestineReminders { get { return k.Bool("palestineReminders", true); } set { Set("palestineReminders", value); } }
        public bool AdhkarReminders { get { return k.Bool("adhkarReminders", true); } set { Set("adhkarReminders", value); } }
        public bool FastingReminders { get { return k.Bool("fastingReminders", true); } set { Set("fastingReminders", value); } }
        public bool WirdEnabled { get { return k.Bool("wirdEnabled", true); } set { Set("wirdEnabled", value); } }
        public int WirdPages { get { return Math.Max(1, k.Int("wirdPages", 4)); } set { Set("wirdPages", value); } }
        public string WirdAfter { get { return k.Str("wirdAfter", "fajr"); } set { Set("wirdAfter", value); } }
        public bool DuhaReminder { get { return k.Bool("duhaReminder", true); } set { Set("duhaReminder", value); } }
        public bool QiyamReminder { get { return k.Bool("qiyamReminder", true); } set { Set("qiyamReminder", value); } }
        public string SadaqaReminder { get { return k.Str("sadaqaReminder", "daily"); } set { Set("sadaqaReminder", value); } }
        public bool SleepReminder { get { return k.Bool("sleepReminder", true); } set { Set("sleepReminder", value); } }
        public int SleepHours { get { return Math.Min(9, Math.Max(6, k.Int("sleepHours", 7))); } set { Set("sleepHours", value); } }
        public bool RahimReminders { get { return k.Bool("rahimReminders", true); } set { Set("rahimReminders", value); } }
        public bool RahimWeekly { get { return k.Bool("rahimWeekly", true); } set { Set("rahimWeekly", value); } }
        public bool RahimSeasons { get { return k.Bool("rahimSeasons", true); } set { Set("rahimSeasons", value); } }
        public bool AlwaysShowDhikr { get { return k.Bool("alwaysShowDhikr", false); } set { Set("alwaysShowDhikr", value); } }
        public int PeekSeconds { get { return k.Int("peekSeconds", 7); } set { Set("peekSeconds", value); } }

        // Buddy
        public bool BuddyEnabled { get { return k.Bool("buddyEnabled", true); } set { Set("buddyEnabled", value); } }
        public string BuddyName { get { return k.Str("buddyName", ""); } set { Set("buddyName", value); } }
        public string BuddyPhone { get { return k.Str("buddyPhone", ""); } set { Set("buddyPhone", value); } }

        // Sound
        public bool SoundEnabled { get { return k.Bool("soundEnabled", true); } set { Set("soundEnabled", value); } }
        public string SoundName { get { return k.Str("soundName", "adhan-mix"); } set { Set("soundName", value); } }
        public double AdhanVolume { get { return k.Dbl("adhanVolume", 0.8); } set { Set("adhanVolume", value); } }

        // App
        public string Language { get { return k.Str("language", "ar"); } set { Set("language", value); } }
        public string DialectCode { get { return k.Str("dialect", "eg"); } set { Set("dialect", value); } }
        public bool StartWithWindows { get { return k.Bool("startWithWindows", true); } set { Set("startWithWindows", value); } }
        public bool AllScreens { get { return k.Bool("islandAllScreens", false); } set { Set("islandAllScreens", value); } }
        public bool Onboarded { get { return k.Bool("onboarded", false); } set { Set("onboarded", value); } }

        public Location Location
        {
            get { var c = Cities.ById(CityId) ?? Cities.All[0]; return c.Location; }
        }
        public bool TimeZoneMatches
        {
            get
            {
                var now = DateTime.UtcNow;
                return Location.TimeZone.GetUtcOffset(now) == TimeZoneInfo.Local.GetUtcOffset(now);
            }
        }
        public PrayerCalculator Calculator
        {
            get
            {
                var c = new PrayerCalculator { Loc = Location, Method = CalcMethod.ById(MethodId), AsrFactor = Hanafi ? 2 : 1, HighLatRule = HighLatRule };
                foreach (var p in Prayers.All) { int o = Offset(p); if (o != 0) c.Offsets[p] = o; }
                return c;
            }
        }
    }
}
