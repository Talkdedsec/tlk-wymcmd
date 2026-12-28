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
                    o.Zaman.ToString("yyyy-MM-dd HH:mm:ss"), o.Tur, Hucre(Yazim.Baslik(o)), Hucre(o.Komut),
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
            foreach (var o in l)
                c.Add(new Dictionary<string, object>
                {
                    { "time", o.Zaman.ToString("yyyy-MM-ddTHH:mm:sszzz") }, { "type", o.Tur }, { "opener", Yazim.Baslik(o) }, { "command", o.Komut }, { "seconds", o.Sure },
                    { "exitCode", o.CikisKodu }, { "task", o.GorevYol }, { "file", o.Dosya }, { "signature", Yazim.Imza(o.Imza) }, { "warnings", o.Uyari.ConvertAll(x => Dil.T(x)) }, { "chain", o.Zincir }
                });
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(c);
        }
    }
}
