using System;
using System.Collections.Generic;
using System.Linq;

namespace AZItqan
{
    public enum Prayer { Fajr, Sunrise, Dhuhr, Asr, Maghrib, Isha }

    public static class Prayers
    {
        public static readonly Prayer[] Fard = { Prayer.Fajr, Prayer.Dhuhr, Prayer.Asr, Prayer.Maghrib, Prayer.Isha };
        public static readonly Prayer[] All = { Prayer.Fajr, Prayer.Sunrise, Prayer.Dhuhr, Prayer.Asr, Prayer.Maghrib, Prayer.Isha };
        public static string Key(this Prayer p) { return p.ToString().ToLowerInvariant(); }
        public static Prayer FromKey(string k) { Prayer r; return Enum.TryParse(k, true, out r) ? r : Prayer.Fajr; }
        public static string Arabic(this Prayer p, bool friday = false)
        {
            switch (p)
            {
                case Prayer.Fajr: return L.tr("الفجر");
                case Prayer.Sunrise: return L.tr("الشروق");
                case Prayer.Dhuhr: return friday ? L.tr("الجمعة") : L.tr("الظهر");
                case Prayer.Asr: return L.tr("العصر");
                case Prayer.Maghrib: return L.tr("المغرب");
                default: return L.tr("العشاء");
            }
        }
    }

    public class CalcMethod
    {
        public string Id, Arabic;
        public double FajrAngle; public double? IshaAngle;
        public double IshaMinutes, MaghribMinutes, DhuhrMinutes;
        public CalcMethod(string id, string ar, double fajr, double? isha = null, double ishaMin = 0, double maghribMin = 0, double dhuhrMin = 0)
        { Id = id; Arabic = ar; FajrAngle = fajr; IshaAngle = isha; IshaMinutes = ishaMin; MaghribMinutes = maghribMin; DhuhrMinutes = dhuhrMin; }

        public static List<CalcMethod> All { get { return all ?? (all = Build()); } }
        static List<CalcMethod> all;
        static List<CalcMethod> Build()
        {
            return new List<CalcMethod> {
                new CalcMethod("egypt", L.tr("الهيئة المصرية العامة للمساحة"), 19.5, 17.5),
                new CalcMethod("ummAlQura", L.tr("أم القرى (السعودية)"), 18.5, null, 90),
                new CalcMethod("mwl", L.tr("رابطة العالم الإسلامي"), 18, 17),
                new CalcMethod("dubai", L.tr("الإمارات (الهيئة العامة للشؤون الإسلامية)"), 18.2, 18.2),
                new CalcMethod("kuwait", L.tr("الكويت"), 18, 17.5),
                new CalcMethod("qatar", L.tr("قطر"), 18, null, 90),
                new CalcMethod("jordan", L.tr("الأردن وفلسطين"), 18, 18, 0, 5),
                new CalcMethod("karachi", L.tr("جامعة العلوم الإسلامية بكراتشي"), 18, 18),
                new CalcMethod("turkey", L.tr("رئاسة الشؤون الدينية التركية"), 18, 17),
                new CalcMethod("morocco", L.tr("المغرب"), 19, 17),
                new CalcMethod("algeria", L.tr("الجزائر"), 18, 17),
                new CalcMethod("tunisia", L.tr("تونس"), 18, 18),
                new CalcMethod("singapore", L.tr("سنغافورة وماليزيا وإندونيسيا"), 20, 18),
                new CalcMethod("isna", L.tr("أمريكا الشمالية (ISNA)"), 15, 15),
                new CalcMethod("france", L.tr("فرنسا (UOIF)"), 12, 12),
                new CalcMethod("russia", L.tr("روسيا"), 16, 15),
            };
        }
        public static CalcMethod ById(string id) { return All.FirstOrDefault(m => m.Id == id) ?? All[0]; }
    }

    public class Location
    {
        public string Name; public double Latitude, Longitude; public string TimeZoneId;
        public TimeZoneInfo TimeZone { get { return TzMap.Find(TimeZoneId); } }
    }

    public enum HighLat { AngleBased, MiddleOfNight, SeventhOfNight }
}
