using System;
using System.Collections.Generic;
using System.Linq;

namespace AZItqan
{
    public class City
    {
        public string Id, Name, NameEn, Country, CountryEn, Tz, Method; public double Lat, Lng;
        public string Display { get { return Lang.En ? NameEn : Name; } }
        public string CountryDisplay { get { return Lang.En ? CountryEn : Country; } }
        public Location Location { get { return new Location { Name = Display, Latitude = Lat, Longitude = Lng, TimeZoneId = Tz }; } }
    }

    public static class Cities
    {
        static List<City> all;
        public static List<City> All
        {
            get
            {
                if (all != null) return all;
                all = new List<City>();
                foreach (var o in Json.List(Json.Parse(Res.Text("cities.json"))))
                {
                    var d = Json.Dict(o);
                    all.Add(new City { Id = Json.S(d["id"]), Name = Json.S(d["name"]), NameEn = Json.S(d["nameEn"]), Country = Json.S(d["country"]),
                        CountryEn = Json.S(d["countryEn"]), Tz = Json.S(d["tz"]), Method = Json.S(d["method"]),
                        Lat = Convert.ToDouble(d["lat"]), Lng = Convert.ToDouble(d["lng"]) });
                }
                return all;
            }
        }
        public static City ById(string id) { return All.FirstOrDefault(c => c.Id == id); }
        public static IEnumerable<City> Search(string q)
        {
            q = (q ?? "").Trim().ToLowerInvariant();
            if (q.Length == 0) return All;
            return All.Where(c => c.Name.Contains(q) || c.NameEn.ToLowerInvariant().Contains(q) || c.Country.Contains(q) || c.CountryEn.ToLowerInvariant().Contains(q));
        }
    }
}
