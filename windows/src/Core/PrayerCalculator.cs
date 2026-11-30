using System;
using System.Collections.Generic;

namespace AZItqan
{
    /// <summary>Port of PrayerCalculator.swift (PrayTimes.org algorithm). All returned instants are UTC.</summary>
    public class PrayerCalculator
    {
        public Location Loc; public CalcMethod Method; public double AsrFactor = 1; public HighLat HighLatRule;
        public Dictionary<Prayer, int> Offsets = new Dictionary<Prayer, int>();

        /// <summary>Prayer times for the calendar day (in the city's zone) that contains <paramref name="utc"/>.</summary>
        public Dictionary<Prayer, DateTime> Times(DateTime utc)
        {
            var tz = Loc.TimeZone;
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz);
            return TimesForDay(local.Year, local.Month, local.Day);
        }

        public Dictionary<Prayer, DateTime> TimesForDay(int y, int m, int d)
        {
            var tz = Loc.TimeZone;
            var noon = new DateTime(y, m, d, 12, 0, 0, DateTimeKind.Unspecified);
            double tzHours = tz.GetUtcOffset(noon).TotalHours;
            double lat = Loc.Latitude, lng = Loc.Longitude;
            double jDate = Julian(y, m, d) - lng / (15 * 24);

            Func<double, double[]> sunPosition = jd =>
            {
                double D = jd - 2451545.0;
                double g = FixAngle(357.529 + 0.98560028 * D);
                double q = FixAngle(280.459 + 0.98564736 * D);
                double Lg = FixAngle(q + 1.915 * Dsin(g) + 0.020 * Dsin(2 * g));
                double e = 23.439 - 0.00000036 * D;
                double RA = Darctan2(Dcos(e) * Dsin(Lg), Dcos(Lg)) / 15;
                double eqt = q / 15 - FixHour(RA);
                double decl = Darcsin(Dsin(e) * Dsin(Lg));
                return new[] { decl, eqt };
            };
            Func<double, double> midDay = t => FixHour(12 - sunPosition(jDate + t)[1]);
            Func<double, double, bool, double> sunAngleTime = (angle, t, ccw) =>
            {
                double decl = sunPosition(jDate + t)[0];
                double nn = midDay(t);
                double v = (-Dsin(angle) - Dsin(decl) * Dsin(lat)) / (Dcos(decl) * Dcos(lat));
                if (!(v >= -1 && v <= 1)) return double.NaN;
                double T = Darccos(v) / 15;
                return nn + (ccw ? -T : T);
            };
            Func<double, double, double> asrTime = (factor, t) =>
            {
                double decl = sunPosition(jDate + t)[0];
                double angle = -Darccot(factor + Dtan(Math.Abs(lat - decl)));
                return sunAngleTime(angle, t, false);
            };

            double fajr = 5, sunrise = 6, dhuhr = 12, asrT = 13, sunset = 18, isha = 18;
            for (int pass = 0; pass < 2; pass++)
            {
                double f = sunAngleTime(Method.FajrAngle, fajr / 24, true);
                double sr = sunAngleTime(0.833, sunrise / 24, true);
                double dh = midDay(dhuhr / 24);
                double a = asrTime(AsrFactor, asrT / 24);
                double ss = sunAngleTime(0.833, sunset / 24, false);
                double i = Method.IshaAngle.HasValue ? sunAngleTime(Method.IshaAngle.Value, isha / 24, false) : ss;
                fajr = double.IsNaN(f) ? fajr : f; sunrise = double.IsNaN(sr) ? sunrise : sr;
                dhuhr = dh; asrT = double.IsNaN(a) ? asrT : a; sunset = double.IsNaN(ss) ? sunset : ss;
                isha = double.IsNaN(i) ? isha : i;
            }
            double fajrRaw = sunAngleTime(Method.FajrAngle, fajr / 24, true);
            double ishaRaw = Method.IshaAngle.HasValue ? sunAngleTime(Method.IshaAngle.Value, isha / 24, false) : double.NaN;

            double shift = tzHours - lng / 15;
            fajrRaw += shift; sunrise += shift; dhuhr += shift; asrT += shift; sunset += shift; ishaRaw += shift;

            // High-latitude adjustment
            double night = FixHour(sunrise - sunset);
            Func<double, double> portion = angle =>
            {
                switch (HighLatRule)
                {
                    case HighLat.MiddleOfNight: return night / 2;
                    case HighLat.SeventhOfNight: return night / 7;
                    default: return night * angle / 60;
                }
            };
            double fp = portion(Method.FajrAngle);
            if (double.IsNaN(fajrRaw) || FixHour(sunrise - fajrRaw) > fp) fajrRaw = sunrise - fp;
            if (Method.IshaAngle.HasValue)
            {
                double ip = portion(Method.IshaAngle.Value);
                if (double.IsNaN(ishaRaw) || FixHour(ishaRaw - sunset) > ip) ishaRaw = sunset + ip;
            }

            dhuhr += Method.DhuhrMinutes / 60;
            double maghrib = sunset + Method.MaghribMinutes / 60;
            if (!Method.IshaAngle.HasValue)
            {
                double extra = Method.IshaMinutes;
                if (Method.Id == "ummAlQura" && Hijri.IsRamadan(new DateTime(y, m, d))) extra += 30;
                ishaRaw = maghrib + extra / 60;
            }

            var hours = new Dictionary<Prayer, double> {
                {Prayer.Fajr, fajrRaw}, {Prayer.Sunrise, sunrise}, {Prayer.Dhuhr, dhuhr},
                {Prayer.Asr, asrT}, {Prayer.Maghrib, maghrib}, {Prayer.Isha, ishaRaw} };
            var res = new Dictionary<Prayer, DateTime>();
            foreach (var kv in hours)
            {
                if (double.IsNaN(kv.Value)) continue;
                int off; Offsets.TryGetValue(kv.Key, out off);
                int minutes = (int)Math.Round(kv.Value * 60, MidpointRounding.AwayFromZero) + off;
                minutes = Math.Max(0, minutes);
                var l = new DateTime(y, m, d, 0, 0, 0, DateTimeKind.Unspecified).AddMinutes(minutes);
                if (tz.IsInvalidTime(l)) l = l.AddHours(1);
                res[kv.Key] = TimeZoneInfo.ConvertTimeToUtc(l, tz);
            }
            return res;
        }

        static double Julian(int y, int m, int d)
        {
            double year = y, month = m;
            if (month <= 2) { year -= 1; month += 12; }
            double A = Math.Floor(year / 100);
            double B = 2 - A + Math.Floor(A / 4);
            return Math.Floor(365.25 * (year + 4716)) + Math.Floor(30.6001 * (month + 1)) + d + B - 1524.5;
        }
        static double Dtr(double d) { return d * Math.PI / 180; }
        static double Rtd(double r) { return r * 180 / Math.PI; }
        static double Dsin(double d) { return Math.Sin(Dtr(d)); }
        static double Dcos(double d) { return Math.Cos(Dtr(d)); }
        static double Dtan(double d) { return Math.Tan(Dtr(d)); }
        static double Darcsin(double x) { return Rtd(Math.Asin(x)); }
        static double Darccos(double x) { return Rtd(Math.Acos(x)); }
        static double Darctan2(double y, double x) { return Rtd(Math.Atan2(y, x)); }
        static double Darccot(double x) { return Rtd(Math.Atan(1 / x)); }
        static double Fix(double a, double b) { double r = a - b * Math.Floor(a / b); return r < 0 ? r + b : r; }
        static double FixAngle(double a) { return Fix(a, 360); }
        static double FixHour(double a) { return Fix(a, 24); }
    }
}
