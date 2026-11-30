using System;
using System.Globalization;

namespace AZItqan
{
    /// <summary>Hijri date via Umm al-Qura (with a day adjustment for local moon sighting).</summary>
    public static class Hijri
    {
        static readonly UmAlQuraCalendar uq = new UmAlQuraCalendar();
        static readonly HijriCalendar tab = new HijriCalendar();

        /// <summary>Hijri day/month/year of a local (city) calendar date.</summary>
        public static void Components(DateTime localDate, int adjust, out int day, out int month, out int year)
        {
            var d = localDate.Date.AddDays(adjust);
            try { day = uq.GetDayOfMonth(d); month = uq.GetMonth(d); year = uq.GetYear(d); }
            catch { day = tab.GetDayOfMonth(d); month = tab.GetMonth(d); year = tab.GetYear(d); }
        }
        public static int Month(DateTime localDate, int adjust) { int d, m, y; Components(localDate, adjust, out d, out m, out y); return m; }
        public static int Day(DateTime localDate, int adjust) { int d, m, y; Components(localDate, adjust, out d, out m, out y); return d; }
        public static bool IsRamadan(DateTime localDate, int adjust = 0) { return Month(localDate, adjust) == 9; }

        public static string[] MonthNames
        {
            get
            {
                return new[] { L.tr("محرم"), L.tr("صفر"), L.tr("ربيع الأول"), L.tr("ربيع الآخر"), L.tr("جمادى الأولى"), L.tr("جمادى الآخرة"),
                               L.tr("رجب"), L.tr("شعبان"), L.tr("رمضان"), L.tr("شوال"), L.tr("ذو القعدة"), L.tr("ذو الحجة") };
            }
        }
        /// <summary>Gregorian month names (Arabic Levant/Egypt style) for "MMMM yyyy" strings.</summary>
        public static readonly string[] GregMonthNames = { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };

        public static string Format(DateTime localDate, int adjust = 0)
        {
            int d, m, y; Components(localDate, adjust, out d, out m, out y);
            return AR.Num(d) + " " + MonthNames[Math.Max(0, Math.Min(11, m - 1))] + " " + AR.Num(y);
        }
    }
}
