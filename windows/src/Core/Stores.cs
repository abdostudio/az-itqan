using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AZItqan
{
    /// <summary>Small on-device stores: prayer log, journal, sadaqa, zakat, hifz/umrah, rahim, wird, Ramadan plan.</summary>
    public static class Stores
    {
        public static string DayKey(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static string DayKeyIn(DateTime utc, TimeZoneInfo tz) { return DayKey(TimeZoneInfo.ConvertTimeFromUtc(utc, tz)); }
    }

    /// <summary>Prayers confirmed with the testimony. Nothing leaves this PC.</summary>
    public static class PrayerLog
    {
        static readonly Kv kv = Kv.Open("prayerlog");
        public static void Mark(Prayer p, DateTime adhanUtc, TimeZoneInfo tz, bool emergency)
        {
            string day = Stores.DayKeyIn(adhanUtc, tz);
            var d = kv.Dict(day);
            string cur = d.ContainsKey(p.Key()) ? Json.S(d[p.Key()]) : null;
            if (cur == "prayed" && emergency) return;   // a real "prayed" is never downgraded
            d[p.Key()] = emergency ? "emergency" : "prayed";
            kv.Set(day, d);
        }
        public static HashSet<Prayer> Prayed(DateTime localDate)
        {
            var d = kv.Dict(Stores.DayKey(localDate));
            return new HashSet<Prayer>(d.Where(x => Json.S(x.Value) == "prayed" || Json.S(x.Value) == "late").Select(x => Prayers.FromKey(x.Key)));
        }
        /// <summary>Prayers confirmed in their time ("late" ones are left out).</summary>
        public static HashSet<Prayer> OnTime(DateTime localDate)
        {
            var d = kv.Dict(Stores.DayKey(localDate));
            return new HashSet<Prayer>(d.Where(x => Json.S(x.Value) == "prayed").Select(x => Prayers.FromKey(x.Key)));
        }
        /// <summary>Explicit edit from the report: "prayed", "late", or "" to clear.</summary>
        public static void Set(DateTime localDate, Prayer p, string status)
        {
            string day = Stores.DayKey(localDate); var d = kv.Dict(day);
            if (string.IsNullOrEmpty(status)) d.Remove(p.Key()); else d[p.Key()] = status;
            kv.Set(day, d);
        }
        /// <summary>"prayed", "emergency" or "" for a day/prayer.</summary>
        public static string Status(DateTime localDate, Prayer p)
        {
            var d = kv.Dict(Stores.DayKey(localDate));
            return d.ContainsKey(p.Key()) ? Json.S(d[p.Key()]) : "";
        }
        public static HashSet<Prayer> PrayedAt(DateTime utc, TimeZoneInfo tz) { return Prayed(TimeZoneInfo.ConvertTimeFromUtc(utc, tz)); }
        public static int Streak(DateTime localNow)
        {
            int n = 0; var d = localNow.Date;
            if (Prayed(d).Count < 5) d = d.AddDays(-1);
            while (Prayed(d).Count >= 5 && n < 3650) { n++; d = d.AddDays(-1); }
            return n;
        }
    }

    public class JournalEntry
    {
        public string Ayah = "", ReadNext = "", DuaSelf = ""; public List<string> Surahs = new List<string>();
        public bool IsEmpty { get { return Surahs.Count == 0 && new[] { Ayah, ReadNext, DuaSelf }.All(s => string.IsNullOrWhiteSpace(s)); } }
    }

    public static class Journal
    {
        static readonly Kv kv = Kv.Open("journal");
        public static JournalEntry Entry(DateTime d)
        {
            var x = kv.Dict(Stores.DayKey(d));
            var e = new JournalEntry();
            if (x.Count == 0) return e;
            e.Ayah = Json.S(x.ContainsKey("ayah") ? x["ayah"] : ""); e.ReadNext = Json.S(x.ContainsKey("readNext") ? x["readNext"] : "");
            e.DuaSelf = Json.S(x.ContainsKey("duaSelf") ? x["duaSelf"] : "");
            if (x.ContainsKey("surahs")) e.Surahs = Json.List(x["surahs"]).Select(Json.S).ToList();
            return e;
        }
        public static void Save(JournalEntry e, DateTime d)
        {
            if (e.IsEmpty) { kv.Remove(Stores.DayKey(d)); return; }
            kv.Set(Stores.DayKey(d), new Dictionary<string, object> { { "ayah", e.Ayah }, { "readNext", e.ReadNext }, { "duaSelf", e.DuaSelf }, { "surahs", e.Surahs.Cast<object>().ToList() } });
        }
        public static bool WroteToday { get { return !Entry(DateTime.Now).IsEmpty; } }
        public static string Prompt(Prayer p)
        {
            var qs = new[] { L.tr("إيه الآية اللي لمستك النهارده؟"), L.tr("دعيت بإيه النهارده؟"), L.tr("قريت بإيه في صلاتك النهارده؟") };
            var r = new Random();
            if (p == Prayer.Fajr) { var f = new[] { L.tr("إيه الآية اللي لمستك في صلاة الفجر؟"), qs[1], qs[2] }; return f[r.Next(3)]; }
            return qs[r.Next(3)];
        }
        public static List<KeyValuePair<DateTime, JournalEntry>> Week()
        {
            return Enumerable.Range(0, 7).Select(i => DateTime.Now.Date.AddDays(-i)).Select(d => new KeyValuePair<DateTime, JournalEntry>(d, Entry(d))).ToList();
        }
        public static List<KeyValuePair<string, int>> SurahCounts()
        {
            var c = new Dictionary<string, int>();
            foreach (var d in Week()) foreach (var n in d.Value.Surahs) c[n] = (c.ContainsKey(n) ? c[n] : 0) + 1;
            return c.OrderByDescending(x => x.Value).ToList();
        }
        public static List<string> NewSurahsThisWeek()
        {
            var before = new HashSet<string>();
            for (int i = 7; i < 28; i++) foreach (var s in Entry(DateTime.Now.Date.AddDays(-i)).Surahs) before.Add(s);
            return Week().SelectMany(w => w.Value.Surahs).Distinct().Where(s => !before.Contains(s)).OrderBy(s => s).ToList();
        }
        public static string Suggestion()
        {
            var sc = SurahCounts();
            if (sc.Count == 0 || sc[0].Value < 3) return null;
            var read = new HashSet<string>(Week().SelectMany(w => w.Value.Surahs));
            var next = Content.ShortSurahs.FirstOrDefault(s => !read.Contains(s.Key));
            if (next.Key == null) return null;
            return L.trf("الأسبوع ده قريت %@ %@ مرات… جرّب سورة %@ (%@ آية)؟", Content.SurahDisplay(sc[0].Key), AR.Num(sc[0].Value), Content.SurahDisplay(next.Key), AR.Num(next.Value));
        }
        public static int DaysWrittenThisWeek { get { return Week().Count(w => !w.Value.IsEmpty); } }
    }

    public static class SadaqaLog
    {
        static readonly Kv kv = Kv.Open("sadaqa");
        public static bool Gave(DateTime? d = null) { return kv.Bool(Stores.DayKey(d ?? DateTime.Now)); }
        public static void MarkGiven(bool on = true) { kv.Set(Stores.DayKey(DateTime.Now), on); }
        public static int Count(int days) { int n = 0; for (int i = 0; i < days; i++) if (Gave(DateTime.Now.AddDays(-i))) n++; return n; }
        public static readonly List<Msg> Motivation = new List<Msg> {
            new Msg(L.tr("ما نقصت صدقةٌ من مال"), L.tr("رواه مسلم")),
            new Msg(L.tr("اتقوا النار ولو بشقّ تمرة"), L.tr("متفق عليه")),
            new Msg(L.tr("الصدقة تطفئ الخطيئة كما يطفئ الماء النار"), L.tr("رواه الترمذي")),
            new Msg(L.tr("مثل الذين ينفقون أموالهم في سبيل الله كمثل حبة أنبتت سبع سنابل"), L.tr("البقرة ٢٦١")),
            new Msg(L.tr("صدقة صغيرة كل يوم أحسن من كبيرة مرة… والقليل الدائم أحب إلى الله")),
            new Msg(L.tr("فكّر في أهل غزة النهارده… ولو بالقليل من جهة موثوقة")) };
        public static readonly List<Msg> FreeIdeas = new List<Msg> {
            new Msg(L.tr("تبسّمك في وجه أخيك صدقة"), L.tr("رواه الترمذي")),
            new Msg(L.tr("الكلمة الطيبة صدقة"), L.tr("متفق عليه")),
            new Msg(L.tr("كل تسبيحة صدقة، وكل تحميدة صدقة، وكل تهليلة صدقة"), L.tr("رواه مسلم")),
            new Msg(L.tr("إماطة الأذى عن الطريق صدقة"), L.tr("متفق عليه")),
            new Msg(L.tr("كل معروف صدقة"), L.tr("رواه البخاري")),
            new Msg(L.tr("ابعت رسالة حلوة لحد زعلان أو تعبان")),
            new Msg(L.tr("كلّم حد كبير في عيلتك واسأل عليه")),
            new Msg(L.tr("ادعي لحد بظهر الغيب… دعوة المسلم لأخيه مستجابة"), L.tr("رواه مسلم")),
            new Msg(L.tr("سامح حد زعّلك… والعفو صدقة على نفسك")),
            new Msg(L.tr("صلّي ركعتين الضحى… تجزئ عن صدقة كل مفاصلك"), L.tr("رواه مسلم")) };
        public static readonly Rotator Rot = new Rotator("recent.sadaqa", 3), FreeRot = new Rotator("recent.freeSadaqa", 10);
    }

    /// <summary>Easy zakat: nisab = 85 g of 24k gold; gold in other karats valued as 24k equivalent.</summary>
    public static class Zakat
    {
        static readonly Kv kv = Kv.Open("zakat");
        public static double Cash { get { return kv.Dbl("cash"); } set { kv.Set("cash", value); } }
        public static double Gold24 { get { return kv.Dbl("gold24"); } set { kv.Set("gold24", value); } }
        public static double Gold21 { get { return kv.Dbl("gold21"); } set { kv.Set("gold21", value); } }
        public static double Gold18 { get { return kv.Dbl("gold18"); } set { kv.Set("gold18", value); } }
        public static double GoldPrice { get { return kv.Dbl("goldPrice"); } set { kv.Set("goldPrice", value); } }
        public static double Receivables { get { return kv.Dbl("receivables"); } set { kv.Set("receivables", value); } }
        public static double Debts { get { return kv.Dbl("debts"); } set { kv.Set("debts", value); } }
        public static string Currency { get { return kv.Str("currency", L.tr("جنيه")); } set { kv.Set("currency", value); } }
        public static int DueMonth { get { return kv.Int("dueMonth"); } set { kv.Set("dueMonth", value); } }
        public static int DueDay { get { return kv.Int("dueDay"); } set { kv.Set("dueDay", value); } }

        public static double GoldValue { get { return (Gold24 + Gold21 * 21 / 24 + Gold18 * 18 / 24) * GoldPrice; } }
        public static double Total { get { return Math.Max(0, Cash + GoldValue + Receivables - Debts); } }
        public static double Nisab { get { return 85 * GoldPrice; } }
        public static bool ReachesNisab { get { return GoldPrice > 0 && Total >= Nisab; } }
        public static double Amount { get { return ReachesNisab ? Total * 0.025 : 0; } }
        public static int? DaysUntilDue(int adjust)
        {
            if (DueMonth <= 0 || DueDay <= 0) return null;
            for (int n = 0; n <= 400; n++)
            {
                var d = DateTime.Now.Date.AddDays(n);
                int dd, mm, yy; Hijri.Components(d, adjust, out dd, out mm, out yy);
                if (mm == DueMonth && dd == DueDay) return n;
            }
            return null;
        }
    }

    public static class Hifz
    {
        static readonly Kv kv = Kv.Open("himma");
        public static readonly List<KeyValuePair<string, double>> Goals = new List<KeyValuePair<string, double>> {
            new KeyValuePair<string, double>("all", 604), new KeyValuePair<string, double>("five", 100),
            new KeyValuePair<string, double>("amma", 23), new KeyValuePair<string, double>("tabarak", 20) };
        public static string GoalTitle(string id)
        {
            switch (id) { case "all": return L.tr("القرآن كله"); case "five": return L.tr("٥ أجزاء"); case "amma": return L.tr("جزء عمّ"); case "tabarak": return L.tr("جزء تبارك"); default: return L.tr("اختار"); }
        }
        public static readonly int[] Months = { 3, 6, 12, 24, 36, 60 };
        public static string MonthsTitle(int m)
        {
            switch (m) { case 3: return L.tr("٣ شهور"); case 6: return L.tr("٦ شهور"); case 12: return L.tr("سنة"); case 24: return L.tr("سنتين"); case 36: return L.tr("٣ سنين"); default: return L.tr("٥ سنين"); }
        }
        public static string Goal { get { return kv.Str("hifz.goal"); } set { kv.Set("hifz.goal", value); } }
        public static int DurationMonths { get { int m = kv.Int("hifz.months"); return m == 0 ? 12 : m; } set { kv.Set("hifz.months", value); } }
        public static double Memorized { get { return kv.Dbl("hifz.done"); } set { kv.Set("hifz.done", value); } }
        public static string LastDay { get { return kv.Str("hifz.last"); } set { kv.Set("hifz.last", value); } }
        public static double Total { get { var g = Goals.FirstOrDefault(x => x.Key == Goal); return g.Key == null ? 0 : g.Value; } }
        public static bool HasPlan { get { return Total > 0; } }
        public static double Progress { get { return Total > 0 ? Math.Min(1, Memorized / Total) : 0; } }
        public static double PagesPerDay { get { double left = Math.Max(0, Total - Memorized); return Math.Max(0.2, left / Math.Max(1, DurationMonths * 30)); } }
        public static int LinesPerDay { get { return (int)Math.Ceiling(PagesPerDay * 15); } }
        public static bool DoneToday { get { return LastDay == Stores.DayKey(DateTime.Now); } }
        public static void LogToday()
        {
            if (DoneToday) return;
            kv.SetQuiet("hifz.before", Memorized);
            Memorized = Math.Min(Total, Memorized + PagesPerDay); LastDay = Stores.DayKey(DateTime.Now);
        }
        /// <summary>Takes back today's «حفظت».</summary>
        public static void UndoToday()
        {
            if (!DoneToday) return;
            // without a saved figure (marked by an older build) subtract today's portion
            double back = kv.Has("hifz.before") ? kv.Dbl("hifz.before") : Math.Max(0, Memorized - PagesPerDay);
            kv.Remove("hifz.before"); Memorized = back; LastDay = "";
        }
        /// <summary>Start over: no plan and nothing memorised.</summary>
        public static void Reset() { Goal = ""; DurationMonths = 12; Memorized = 0; LastDay = ""; kv.Remove("hifz.before"); }
        public static DateTime? FinishDate
        {
            get { if (!HasPlan || Memorized >= Total) return null; return DateTime.Now.AddDays(Math.Ceiling((Total - Memorized) / PagesPerDay)); }
        }
        public static string LinesText(int lines)
        {
            if (lines < 15) return lines == 1 ? L.tr("سطر واحد") : L.trf("%@ أسطر", AR.Num(lines));
            int pages = lines / 15, rest = lines % 15;
            string p = pages == 1 ? L.tr("صفحة") : L.trf("%@ صفحة", AR.Num(pages));
            return rest == 0 ? p : L.trf("%@ و%@ أسطر", p, AR.Num(rest));
        }
    }

    public static class Umrah
    {
        static readonly Kv kv = Kv.Open("himma");
        public static double Cost { get { return kv.Dbl("umrah.cost"); } set { kv.Set("umrah.cost", value); } }
        public static double Saved { get { return kv.Dbl("umrah.saved"); } set { kv.Set("umrah.saved", value); } }
        public static double Monthly { get { return kv.Dbl("umrah.monthly"); } set { kv.Set("umrah.monthly", value); } }
        public static double Progress { get { return Cost > 0 ? Math.Min(1, Saved / Cost) : 0; } }
        public static int? MonthsLeft { get { if (Cost <= 0 || Monthly <= 0) return null; return (int)Math.Ceiling(Math.Max(0, Cost - Saved) / Monthly); } }
        public static DateTime? Eta { get { var m = MonthsLeft; return m.HasValue ? DateTime.Now.AddMonths(m.Value) : (DateTime?)null; } }
        public static void Reset() { Cost = 0; Saved = 0; Monthly = 0; }
    }

    public class Relative
    {
        public string Id = Guid.NewGuid().ToString("N"), Name = ""; public int EveryDays = 7, Snoozes;
        public DateTime? Last = DateTime.Now, SnoozedUntil;
        public Dictionary<string, object> ToDict()
        {
            return new Dictionary<string, object> { { "id", Id }, { "name", Name }, { "everyDays", EveryDays }, { "snoozes", Snoozes },
                { "last", Last.HasValue ? Last.Value.ToString("o") : "" }, { "snoozedUntil", SnoozedUntil.HasValue ? SnoozedUntil.Value.ToString("o") : "" } };
        }
        static DateTime? P(object o) { DateTime d; var s = Json.S(o); return s.Length > 0 && DateTime.TryParse(s, null, DateTimeStyles.RoundtripKind, out d) ? d : (DateTime?)null; }
        public static Relative From(Dictionary<string, object> d)
        {
            return new Relative { Id = Json.S(d["id"]), Name = Json.S(d["name"]), EveryDays = Json.I(d["everyDays"], 7), Snoozes = Json.I(d["snoozes"]), Last = P(d["last"]), SnoozedUntil = P(d["snoozedUntil"]) };
        }
    }

    public static class Rahim
    {
        static readonly Kv kv = Kv.Open("rahim");
        public static List<Relative> People = Load();
        static List<Relative> Load() { try { return kv.List("people").Select(o => Relative.From(Json.Dict(o))).ToList(); } catch { return new List<Relative>(); } }
        public static void Save() { kv.Set("people", People.Select(p => (object)p.ToDict()).ToList()); }
        public static Relative Add() { var r = new Relative(); People.Add(r); Save(); return r; }
        public static void Remove(string id) { People.RemoveAll(p => p.Id == id); Save(); }
        public static int? DaysSince(Relative r, DateTime? now = null)
        {
            if (!r.Last.HasValue) return null;
            return (int)((now ?? DateTime.Now).Date - r.Last.Value.ToLocalTime().Date).TotalDays;
        }
        /// <summary>The most overdue person whose turn has come.</summary>
        public static Relative Due(DateTime now)
        {
            return People.Where(r => r.Name.Trim().Length > 0 && (!r.SnoozedUntil.HasValue || now >= r.SnoozedUntil.Value)
                                     && (!DaysSince(r, now).HasValue || DaysSince(r, now).Value >= r.EveryDays))
                .OrderByDescending(r => (DaysSince(r, now) ?? 999) - r.EveryDays).FirstOrDefault();
        }
        public static void MarkContacted(string id) { var r = People.FirstOrDefault(p => p.Id == id); if (r == null) return; r.Last = DateTime.Now; r.SnoozedUntil = null; Save(); }
        public static void Snooze(string id)
        {
            var r = People.FirstOrDefault(p => p.Id == id); if (r == null) return;
            var t = DateTime.Today.AddHours(20.5); if ((t - DateTime.Now).TotalMinutes < 30) t = DateTime.Now.AddHours(3);
            r.SnoozedUntil = t; r.Snoozes++; Save();
        }
        public static void SkipToday(string id)
        {
            var r = People.FirstOrDefault(p => p.Id == id); if (r == null) return;
            r.SnoozedUntil = DateTime.Today.AddDays(1).AddHours(10); r.Snoozes++; Save();
        }
        public static int Contacted(int days) { var from = DateTime.Now.AddDays(-days); return People.Count(p => p.Name.Length > 0 && (p.Last ?? DateTime.MinValue) >= from); }
        public static readonly int[] Frequencies = { 1, 3, 7, 14, 30 };
        public static string FreqTitle(int d)
        {
            switch (d) { case 1: return L.tr("كل يوم"); case 3: return L.tr("كل ٣ أيام"); case 7: return L.tr("كل أسبوع"); case 14: return L.tr("كل أسبوعين"); default: return L.tr("كل شهر"); }
        }
        public static readonly Rotator Rot = new Rotator("recent.rahim", 4), IdeaRot = new Rotator("recent.rahimIdea", 5);
    }

    /// <summary>الورد اليومي: N pages a day through the 604-page mushaf.</summary>
    public static class QuranWird
    {
        static readonly Kv kv = Kv.Open("state");
        public const int TotalPages = 604;
        public static int Page { get { return Math.Max(1, kv.Int("wird.page", 1)); } set { kv.Set("wird.page", Math.Min(TotalPages, Math.Max(1, value))); } }
        public static int Streak { get { Refresh(); return kv.Int("wird.streak"); } }
        public static int Khatmas { get { return kv.Int("wird.khatmas"); } }
        public static bool DoneToday { get { return kv.Str("wird.lastDay") == Stores.DayKey(DateTime.Now); } }
        public static void Refresh()
        {
            string last = kv.Str("wird.lastDay");
            if (last.Length > 0 && last != Stores.DayKey(DateTime.Now) && last != Stores.DayKey(DateTime.Now.AddDays(-1)) && kv.Int("wird.streak") != 0) kv.Set("wird.streak", 0);
        }
        public static int RangeTo(int pages) { return Math.Min(TotalPages, Page + Math.Max(1, pages) - 1); }
        public static double KhatmaProgress { get { return (Page - 1) / (double)TotalPages; } }
        public static void MarkRead(int pages)
        {
            if (DoneToday) return;
            // remembered so a mistaken tap can be taken back exactly
            kv.SetQuiet("wird.undo", Page + "," + kv.Int("wird.streak") + "," + Khatmas); kv.SetQuiet("wird.undoDay", kv.Str("wird.lastDay"));
            int next = RangeTo(pages) + 1;
            if (next > TotalPages) { next = 1; kv.SetQuiet("wird.khatmas", Khatmas + 1); }
            kv.SetQuiet("wird.page", next);
            kv.SetQuiet("wird.streak", kv.Int("wird.streak") + 1);
            kv.Set("wird.lastDay", Stores.DayKey(DateTime.Now));
        }
        /// <summary>Takes back today's «قرأت»: the bookmark, streak and khatma count return to what they were.</summary>
        public static void UndoToday(int pages)
        {
            if (!DoneToday) return;
            var old = kv.Str("wird.undo").Split(',');
            int p, s, k;
            if (old.Length == 3 && int.TryParse(old[0], out p) && int.TryParse(old[1], out s) && int.TryParse(old[2], out k))
            {
                kv.SetQuiet("wird.page", p); kv.SetQuiet("wird.streak", s); kv.SetQuiet("wird.khatmas", k);
                string day = kv.Str("wird.undoDay"); if (day.Length == 0) kv.Remove("wird.lastDay"); else kv.SetQuiet("wird.lastDay", day);
            }
            else
            {
                // marked before the undo note existed: step back one portion
                int back = Page - Math.Max(1, pages);
                kv.SetQuiet("wird.page", back >= 1 ? back : Math.Max(1, TotalPages + back));
                kv.SetQuiet("wird.streak", Math.Max(0, kv.Int("wird.streak") - 1)); kv.Remove("wird.lastDay");
            }
            kv.Remove("wird.undo"); kv.Set("wird.undoDay", "");
        }
        /// <summary>Start over: first page, no streak, no khatmas.</summary>
        public static void Reset() { foreach (var key in new[] { "wird.page", "wird.streak", "wird.khatmas", "wird.lastDay", "wird.undo", "wird.undoDay" }) kv.Remove(key); }

        public static readonly List<Msg> Motivation = new List<Msg> {
            new Msg(L.tr("خيركم من تعلّم القرآن وعلّمه"), L.tr("رواه البخاري")),
            new Msg(L.tr("اقرؤوا القرآن فإنه يأتي يوم القيامة شفيعًا لأصحابه"), L.tr("رواه مسلم")),
            new Msg(L.tr("من قرأ حرفًا من كتاب الله فله به حسنة، والحسنة بعشر أمثالها"), L.tr("رواه الترمذي")),
            new Msg(L.tr("إنّ هذا القرآن يهدي للتي هي أقوم"), L.tr("الإسراء ٩")),
            new Msg(L.tr("كتابٌ أنزلناه إليك مباركٌ ليدّبّروا آياته"), L.tr("ص ٢٩")),
            new Msg(L.tr("صفحات قليلة كل يوم… وختمة كاملة بإذن الله"), L.tr("الاستمرار أهم من الكتير")) };
        public static readonly Rotator Rot = new Rotator("recent.wird", 4);
        public static string MushafUrl { get { return "https://quran.com/page/" + Page; } }
    }

    public class RamadanGoal { public string Id = Guid.NewGuid().ToString("N"), Text = ""; public bool Done; }

    /// <summary>"My plan for Ramadan": goals written ahead, stored per Hijri year.</summary>
    public static class RamadanPlan
    {
        static readonly Kv kv = Kv.Open("state");
        public static readonly string[] Suggestions = {
            L.tr("ختم القرآن مرة على الأقل"), L.tr("صلاة التراويح كل يوم"), L.tr("صدقة يومية ولو قليلة"), L.tr("قيام العشر الأواخر"),
            L.tr("تفطير صائم"), L.tr("ورد أذكار الصباح والمساء"), L.tr("تقليل السوشيال ميديا"), L.tr("صلة الرحم"),
            L.tr("دعاء يومي لفلسطين"), L.tr("صدقة لأهل غزة"), L.tr("مشروع تصميم رمضاني"), L.tr("الاعتكاف ولو يوم") };

        public static int TargetYear(int adj) { int d, m, y; Hijri.Components(DateTime.Now, adj, out d, out m, out y); return m <= 9 ? y : y + 1; }
        static string Key { get { return "ramadanPlan." + TargetYear(AppSettings.I.HijriAdjust); } }
        public static List<RamadanGoal> Goals()
        {
            return kv.List(Key).Select(o => { var d = Json.Dict(o); return new RamadanGoal { Id = Json.S(d["id"]), Text = Json.S(d["text"]), Done = d.ContainsKey("done") && d["done"] is bool && (bool)d["done"] }; }).ToList();
        }
        public static void Save(List<RamadanGoal> g) { kv.Set(Key, g.Select(x => (object)new Dictionary<string, object> { { "id", x.Id }, { "text", x.Text }, { "done", x.Done } }).ToList()); }
        public static List<RamadanGoal> Pending() { return Goals().Where(g => !g.Done).ToList(); }

        public static bool IsRamadan(int adj) { return Hijri.IsRamadan(DateTime.Now, adj); }
        public static int DaysUntil(DateTime local, int adj)
        {
            if (Hijri.IsRamadan(local, adj)) return 0;
            for (int n = 1; n <= 400; n++) if (Hijri.IsRamadan(local.AddDays(n), adj)) return n;
            return 0;
        }
        public static int? DayOfRamadan(DateTime local, int adj) { int d, m, y; Hijri.Components(local, adj, out d, out m, out y); return m == 9 ? d : (int?)null; }
    }
}
