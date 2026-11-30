using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AZItqan
{
    /// <summary>Tiny file-backed key/value store: %APPDATA%\AZ Itqan\&lt;name&gt;.json. Writes are debounced-by-call and atomic.</summary>
    public sealed class Kv
    {
        static readonly Dictionary<string, Kv> open = new Dictionary<string, Kv>();
        public static string Dir
        {
            get
            {
                var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AZ Itqan");
                try { Directory.CreateDirectory(d); } catch { }
                return d;
            }
        }
        public static Kv Open(string name)
        {
            Kv k;
            if (!open.TryGetValue(name, out k)) { k = new Kv(name); open[name] = k; }
            return k;
        }

        readonly string path;
        Dictionary<string, object> d = new Dictionary<string, object>();
        Kv(string name)
        {
            path = Path.Combine(Dir, name + ".json");
            try { if (File.Exists(path)) d = Json.Dict(Json.Parse(File.ReadAllText(path, Encoding.UTF8))); } catch { d = new Dictionary<string, object>(); }
        }

        public bool Has(string k) { return d.ContainsKey(k); }
        public IEnumerable<string> Keys { get { return d.Keys; } }
        public string Str(string k, string def = "") { object o; return d.TryGetValue(k, out o) && o != null ? Convert.ToString(o, CultureInfo.InvariantCulture) : def; }
        public int Int(string k, int def = 0) { object o; return d.TryGetValue(k, out o) ? Json.I(o, def) : def; }
        public double Dbl(string k, double def = 0)
        {
            object o; if (!d.TryGetValue(k, out o) || o == null) return def;
            double r; return double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out r) ? r : def;
        }
        public bool Bool(string k, bool def = false) { object o; return d.TryGetValue(k, out o) && o is bool ? (bool)o : def; }
        public List<string> StrList(string k)
        {
            object o; var l = new List<string>();
            if (d.TryGetValue(k, out o)) foreach (var x in Json.List(o)) l.Add(Json.S(x));
            return l;
        }
        public Dictionary<string, object> Dict(string k) { object o; return d.TryGetValue(k, out o) ? Json.Dict(o) : new Dictionary<string, object>(); }
        public List<object> List(string k) { object o; return d.TryGetValue(k, out o) ? Json.List(o) : new List<object>(); }

        public void Set(string k, object v) { d[k] = v; Save(); }
        public void SetQuiet(string k, object v) { d[k] = v; }
        public void Remove(string k) { if (d.Remove(k)) Save(); }

        public void Save()
        {
            try
            {
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, Json.Write(d), Encoding.UTF8);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch { }
        }
    }
}
