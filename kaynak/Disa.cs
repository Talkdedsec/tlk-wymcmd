using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Wymcmd
{
    /// Kayıtları tabloya (.csv) ya da .json dosyasına yazar.
    static class Disa
    {
        public static bool Uygun(string dosya)
        {
            string u = Path.GetExtension(dosya).ToLowerInvariant();
            return u == ".csv" || u == ".json";
        }

        public static void Yaz(IEnumerable<Olay> l, string dosya)
        {
            if (!Uygun(dosya)) throw new ArgumentException("Yalnız .csv ve .json / only .csv and .json");
            bool csv = Path.GetExtension(dosya).ToLowerInvariant() == ".csv";
            File.WriteAllText(dosya, csv ? Csv(l) : Json(l), new UTF8Encoding(csv)); // Excel Türkçe harfleri böyle tanır
        }

        public static string Csv(IEnumerable<Olay> l)
        {
            var b = new StringBuilder("time,type,opener,command,seconds,exit_code,task,file,signature,warnings\r\n");
            foreach (var o in l)
                b.Append(string.Join(",", new[]
                {
                    o.Zaman.ToString("yyyy-MM-dd HH:mm:ss"), Tur(o), Hucre(Yazim.Baslik(o)), Hucre(o.Komut),
                    o.Sure == null ? "" : o.Sure.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                    o.CikisKodu == null ? "" : o.CikisKodu.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Hucre(o.GorevYol), Hucre(o.Dosya), Hucre(Yazim.Imza(o.Imza)), Hucre(string.Join(" ", o.Uyari.ConvertAll(x => Dil.T(x))))
                })).Append("\r\n");
            return b.ToString();
        }

        /// = + - @ ile başlayan yazı tablo programında formül olarak çalışmasın.
        static string Hucre(string s)
        {
            if (s.Length > 0 && "=+-@\t\r".IndexOf(s[0]) >= 0) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        static string Json(IEnumerable<Olay> l)
        {
            var c = new List<object>();
            foreach (var o in l) c.Add(Nesne(o));
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(c);
        }

        /// Dışarıya İngilizce verilir ki betikler dile göre değişmesin.
        public static readonly Dictionary<string, string> Turler = new Dictionary<string, string>
        { { "gorev", "task" }, { "baslangic", "startup" }, { "hizmet", "service" }, { "program", "program" }, { "kullanici", "user" }, { "wmi", "wmi" }, { "bilinmiyor", "unknown" } };
        public static string Tur(Olay o) { string t; return Turler.TryGetValue(o.Tur, out t) ? t : o.Tur; }
        public static string Saat(DateTime t) { return t.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", System.Globalization.CultureInfo.InvariantCulture); }

        public static Dictionary<string, object> Nesne(Olay o)
        {
            return new Dictionary<string, object>
            {
                { "id", o.Kimlik6 }, { "time", Saat(o.Zaman) }, { "type", Tur(o) }, { "opener", Yazim.Baslik(o) }, { "command", o.Komut }, { "decoded", Denetim.Acilmis(o.Komut) }, { "seconds", o.Sure },
                { "exitCode", o.CikisKodu }, { "pid", o.Pid }, { "task", o.GorevYol }, { "taskGuess", o.GorevTahmin }, { "taskEvidence", Kanit(o.Kanit) }, { "ownerIsGuess", o.SahipTahmin }, { "programStartedByTask", o.BaslatanGorev }, { "service", o.HizmetAd }, { "script", o.Betik },
                { "file", o.Dosya }, { "signature", Yazim.Imza(o.Imza) }, { "warnings", o.Uyari.ConvertAll(x => Dil.T(x)) }, { "chain", o.Zincir }, { "inside", o.Icinde }, { "ended", o.Sonlandirildi }, { "recorder", o.Nobetci }, { "fromLog", o.Gecmis }
            };
        }
        static string Kanit(string k) { return k == "numara" ? "pid" : k == "gunluk" ? "log" : k == "komut" ? "command" : ""; }
    }
}
