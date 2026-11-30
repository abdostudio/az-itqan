using System;
using System.Collections.Generic;

namespace AZItqan
{
    /// <summary>IANA zone id → Windows zone id (the cities in cities.json). On non-Windows hosts (tests) IANA ids work directly.</summary>
    public static class TzMap
    {
        static readonly Dictionary<string, string[]> map = new Dictionary<string, string[]>
        {
            {"Africa/Addis_Ababa", new[]{"E. Africa Standard Time"}}, {"Africa/Algiers", new[]{"W. Central Africa Standard Time"}},
            {"Africa/Bamako", new[]{"Greenwich Standard Time"}}, {"Africa/Cairo", new[]{"Egypt Standard Time"}},
            {"Africa/Casablanca", new[]{"Morocco Standard Time"}}, {"Africa/Dakar", new[]{"Greenwich Standard Time"}},
            {"Africa/Dar_es_Salaam", new[]{"E. Africa Standard Time"}}, {"Africa/Djibouti", new[]{"E. Africa Standard Time"}},
            {"Africa/Johannesburg", new[]{"South Africa Standard Time"}}, {"Africa/Khartoum", new[]{"Sudan Standard Time","South Africa Standard Time"}},
            {"Africa/Lagos", new[]{"W. Central Africa Standard Time"}}, {"Africa/Mogadishu", new[]{"E. Africa Standard Time"}},
            {"Africa/Nairobi", new[]{"E. Africa Standard Time"}}, {"Africa/Ndjamena", new[]{"W. Central Africa Standard Time"}},
            {"Africa/Niamey", new[]{"W. Central Africa Standard Time"}}, {"Africa/Nouakchott", new[]{"Greenwich Standard Time"}},
            {"Africa/Tripoli", new[]{"Libya Standard Time","Egypt Standard Time"}}, {"Africa/Tunis", new[]{"W. Central Africa Standard Time"}},
            {"America/Argentina/Buenos_Aires", new[]{"Argentina Standard Time"}}, {"America/Chicago", new[]{"Central Standard Time"}},
            {"America/Detroit", new[]{"Eastern Standard Time"}}, {"America/Edmonton", new[]{"Mountain Standard Time"}},
            {"America/Los_Angeles", new[]{"Pacific Standard Time"}}, {"America/New_York", new[]{"Eastern Standard Time"}},
            {"America/Sao_Paulo", new[]{"E. South America Standard Time"}}, {"America/Toronto", new[]{"Eastern Standard Time"}},
            {"America/Vancouver", new[]{"Pacific Standard Time"}},
            {"Asia/Aden", new[]{"Arab Standard Time"}}, {"Asia/Almaty", new[]{"Central Asia Standard Time","West Asia Standard Time"}},
            {"Asia/Amman", new[]{"Jordan Standard Time"}}, {"Asia/Baghdad", new[]{"Arabic Standard Time"}},
            {"Asia/Bahrain", new[]{"Arab Standard Time"}}, {"Asia/Baku", new[]{"Azerbaijan Standard Time"}},
            {"Asia/Beirut", new[]{"Middle East Standard Time"}}, {"Asia/Brunei", new[]{"Singapore Standard Time"}},
            {"Asia/Damascus", new[]{"Syria Standard Time"}}, {"Asia/Dhaka", new[]{"Bangladesh Standard Time"}},
            {"Asia/Dubai", new[]{"Arabian Standard Time"}}, {"Asia/Gaza", new[]{"West Bank Standard Time","Egypt Standard Time"}},
            {"Asia/Hebron", new[]{"West Bank Standard Time","Egypt Standard Time"}}, {"Asia/Jakarta", new[]{"SE Asia Standard Time"}},
            {"Asia/Jerusalem", new[]{"Israel Standard Time"}}, {"Asia/Kabul", new[]{"Afghanistan Standard Time"}},
            {"Asia/Karachi", new[]{"Pakistan Standard Time"}}, {"Asia/Kolkata", new[]{"India Standard Time"}},
            {"Asia/Kuala_Lumpur", new[]{"Singapore Standard Time"}}, {"Asia/Kuwait", new[]{"Arab Standard Time"}},
            {"Asia/Muscat", new[]{"Arabian Standard Time"}}, {"Asia/Qatar", new[]{"Arab Standard Time"}},
            {"Asia/Riyadh", new[]{"Arab Standard Time"}}, {"Asia/Seoul", new[]{"Korea Standard Time"}},
            {"Asia/Shanghai", new[]{"China Standard Time"}}, {"Asia/Singapore", new[]{"Singapore Standard Time"}},
            {"Asia/Tashkent", new[]{"West Asia Standard Time"}}, {"Asia/Tehran", new[]{"Iran Standard Time"}},
            {"Asia/Tokyo", new[]{"Tokyo Standard Time"}},
            {"Australia/Perth", new[]{"W. Australia Standard Time"}}, {"Australia/Sydney", new[]{"AUS Eastern Standard Time"}},
            {"Europe/Amsterdam", new[]{"W. Europe Standard Time"}}, {"Europe/Berlin", new[]{"W. Europe Standard Time"}},
            {"Europe/Brussels", new[]{"Romance Standard Time"}}, {"Europe/Copenhagen", new[]{"Romance Standard Time"}},
            {"Europe/Dublin", new[]{"GMT Standard Time"}}, {"Europe/Istanbul", new[]{"Turkey Standard Time"}},
            {"Europe/London", new[]{"GMT Standard Time"}}, {"Europe/Madrid", new[]{"Romance Standard Time"}},
            {"Europe/Moscow", new[]{"Russian Standard Time"}}, {"Europe/Oslo", new[]{"W. Europe Standard Time"}},
            {"Europe/Paris", new[]{"Romance Standard Time"}}, {"Europe/Rome", new[]{"W. Europe Standard Time"}},
            {"Europe/Sarajevo", new[]{"Central European Standard Time"}}, {"Europe/Stockholm", new[]{"W. Europe Standard Time"}},
            {"Europe/Tirane", new[]{"Central Europe Standard Time"}}, {"Europe/Vienna", new[]{"W. Europe Standard Time"}},
            {"Europe/Zurich", new[]{"W. Europe Standard Time"}}, {"Indian/Comoro", new[]{"E. Africa Standard Time"}},
            {"Pacific/Auckland", new[]{"New Zealand Standard Time"}},
        };
        static readonly Dictionary<string, TimeZoneInfo> cache = new Dictionary<string, TimeZoneInfo>();

        public static TimeZoneInfo Find(string iana)
        {
            if (string.IsNullOrEmpty(iana)) return TimeZoneInfo.Local;
            TimeZoneInfo z;
            lock (cache) { if (cache.TryGetValue(iana, out z)) return z; }
            z = Resolve(iana);
            lock (cache) cache[iana] = z;
            return z;
        }

        static TimeZoneInfo Resolve(string iana)
        {
            string[] ids;
            if (map.TryGetValue(iana, out ids))
                foreach (var id in ids) { try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { } }
            try { return TimeZoneInfo.FindSystemTimeZoneById(iana); } catch { }
            return TimeZoneInfo.Local;
        }
    }
}
