using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AZItqan
{
    /// <summary>Picks the user's city for them: from the PC's time zone (no permission needed) or, if they ask, from Windows
    /// location services. The position is only used to find the nearest city on this device; nothing is sent anywhere.</summary>
    public static class CityDetect
    {
        /// <summary>Arabic/Latin text for matching: no diacritics, alef/ya/ta-marbuta unified, lower case.</summary>
        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char ch in s.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                char c = ch;
                if (c == 'أ' || c == 'إ' || c == 'آ' || c == 'ٱ') c = 'ا';
                else if (c == 'ى') c = 'ي';
                else if (c == 'ة') c = 'ه';
                else if (c == 'ؤ') c = 'و';
                else if (c == 'ئ') c = 'ي';
                if (c == 'ـ') continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Trim();
        }

        /// <summary>The city for this PC's time zone. Where several countries share a zone, the country with most cities wins.</summary>
        public static City FromTimeZone()
        {
            var local = TimeZoneInfo.Local; var now = DateTime.UtcNow;
            Func<City, TimeZoneInfo> zone = c => { try { return TzMap.Find(c.Tz); } catch { return null; } };
            var same = Cities.All.Where(c => { var z = zone(c); return z != null && z.Id == local.Id; }).ToList();
            if (same.Count == 0) same = Cities.All.Where(c => { var z = zone(c); return z != null && z.GetUtcOffset(now) == local.GetUtcOffset(now); }).ToList();
            if (same.Count == 0) return null;
            string region = ""; try { region = RegionInfo.CurrentRegion.EnglishName; } catch { }
            var byRegion = same.Where(c => string.Equals(c.CountryEn, region, StringComparison.OrdinalIgnoreCase)).ToList();
            if (byRegion.Count > 0) return byRegion[0];
            return same.GroupBy(c => c.CountryEn).OrderByDescending(g => g.Count()).First().First();
        }

        public static City Nearest(double lat, double lng, out double km)
        {
            City best = null; double bd = double.MaxValue;
            foreach (var c in Cities.All)
            {
                double d = Distance(lat, lng, c.Lat, c.Lng);
                if (d < bd) { bd = d; best = c; }
            }
            km = bd; return best;
        }

        static double Distance(double la1, double lo1, double la2, double lo2)
        {
            const double R = 6371; double r = Math.PI / 180;
            double dLa = (la2 - la1) * r, dLo = (lo2 - lo1) * r;
            double a = Math.Sin(dLa / 2) * Math.Sin(dLa / 2) + Math.Cos(la1 * r) * Math.Cos(la2 * r) * Math.Sin(dLo / 2) * Math.Sin(dLo / 2);
            return 2 * R * Math.Asin(Math.Min(1, Math.Sqrt(a)));
        }

        /// <summary>Asks Windows for the position (Wi-Fi / IP based, a few seconds). failed gets "denied" or "nodata".</summary>
        public static void Locate(Action<City> found, Action<string> failed)
        {
            var disp = System.Windows.Application.Current.Dispatcher;
            Task.Run(() =>
            {
                string error = null; City city = null;
                try
                {
                    using (var w = new System.Device.Location.GeoCoordinateWatcher(System.Device.Location.GeoPositionAccuracy.Default))
                    {
                        bool ok = w.TryStart(false, TimeSpan.FromSeconds(12));
                        var loc = w.Position.Location;
                        if (ok && !loc.IsUnknown) { double km; city = Nearest(loc.Latitude, loc.Longitude, out km); }
                        else error = w.Permission == System.Device.Location.GeoPositionPermission.Denied || w.Status == System.Device.Location.GeoPositionStatus.Disabled ? "denied" : "nodata";
                    }
                }
                catch (Exception ex) { AppLog.Write("locate: " + ex.Message); error = "nodata"; }
                disp.BeginInvoke(new Action(() => { if (city != null) found(city); else failed(error ?? "nodata"); }));
            });
        }
    }
}
