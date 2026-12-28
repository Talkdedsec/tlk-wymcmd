using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Wymcmd
{
    static class Yazim
    {
        static string T(string s, params object[] a) { return Dil.T(s, a); }

        /// Ekrandaki ad. Program, görev ve hizmet adları olduğu gibi kalır; bizim verdiğimiz adlar seçili dilde yazılır.
        public static string Baslik(Olay o)
        {
            string ad = o.Tur == "wmi" || o.Tur == "kullanici" || o.Tur == "bilinmiyor" ? Cozucu.IsAdi(o.Betik != "" ? o.Betik : o.Komut) : "";
            ad = ad.Substring(ad.LastIndexOf('\\') + 1);
            if (o.Tur == "wmi" && o.Baslik == "Windows yönetim altyapısı") return T("Windows'a çalıştırtılan: {0}", ad);
            if (o.Tur == "kullanici") return T("Masaüstünden açılan: {0}", ad);
            if (o.Tur == "bilinmiyor") return ad == "" || ad == "?" ? T("Çok hızlı kapanan pencere") : T("Bilinmiyor: {0}", ad);
            if (o.Tur == "gorev" && o.GorevYol == "" && o.Baslik.StartsWith("Adı okunamayan görev")) return T("Adı okunamayan görev: {0}", o.Ne);
            return o.Baslik == "Deneme penceresi" || o.Baslik == "Windows yönetim altyapısı" ? T(o.Baslik) : o.Baslik;
        }

        public static string Kim(Olay o)
        {
            if (o.Tur == "kullanici") return T("Sen ya da başlangıç programı (Windows masaüstü)");
            string ad = o.GorevYol != "" ? o.GorevYol : o.GorevTahmin != "" ? T("{0} (tahmin)", o.GorevTahmin) : Baslik(o);
            return TurAdi(o) + ": " + ad;
        }

        public static string KanitYazi(Olay o)
        {
            return o.Kanit == "" ? "" : o.Kanit == "komut" ? T("Komutu bu görevle birebir aynı, o sırada çalışan başka eş görev yok") : T("Windows'un verdiği işlem numarasından, kesin");
        }

        public static string Imza(string s)
        {
            if (s == "" || s == Denetim.Yok || s == "Doğrulanamadı" || s == "Geçerli") return s == "" ? "" : T(s);
            return s.Replace("(geçerli)", T("(geçerli)"));
        }

        public static string Uzun(DateTime t) { return t.ToString(Dil.Tr ? "dd.MM.yyyy HH:mm:ss" : "yyyy-MM-dd HH:mm:ss"); }
        public static string Kisa(DateTime t) { return t.ToString(Dil.Tr ? "dd.MM HH:mm" : "MMM d, HH:mm"); }
        public static string Gun(DateTime t) { return t.ToString(Dil.Tr ? "dd.MM" : "MMM d"); }

        public static string Sure(Olay o)
        {
            if (o.Sure == null) return o.Surec != null ? T("açık") : "?";
            double s = o.Sure.Value;
            return s < 60 ? T("{0} sn", s.ToString("0.0")) : s < 3600 ? T("{0} dk", (int)(s / 60)) : T("{0} sa {1} dk", (int)(s / 3600), (int)(s / 60 % 60));
        }

        public static string TurAdi(Olay o)
        {
            switch (o.Tur)
            {
                case "gorev": return T("Zamanlanmış görev");
                case "baslangic": return T("Başlangıç programı");
                case "hizmet": return T("Windows hizmeti");
                case "kullanici": return T("Windows masaüstü");
                case "wmi": return T("Windows yönetim altyapısı");
                case "bilinmiyor": return T("Açan bulunamadı");
                default: return T("Program");
            }
        }

        public static string Once(DateTime t)
        {
            var f = DateTime.Now - t;
            if (f.TotalMinutes < 1) return T("az önce");
            if (f.TotalMinutes < 60) return T("{0} dk önce", (int)f.TotalMinutes);
            if (t.Date == DateTime.Today) return t.ToString("HH:mm");
            if (t.Date == DateTime.Today.AddDays(-1)) return T("dün {0}", t.ToString("HH:mm"));
            return Kisa(t);
        }

        public static string Kisalt(string s, int n) { return s.Length <= n ? s : s.Substring(0, n - 1) + "…"; }

        /// Yalnız adı aratır; komutun kendisi (içinde özel bilgi olabilir) internete gitmez.
        public static string AramaSozu(Olay o)
        {
            if (o.Tur == "kullanici" || o.Tur == "wmi" || o.Tur == "bilinmiyor") return null;
            string dosya = o.Tur == "program" && o.Dosya != "" ? Path.GetFileName(o.Dosya) : "";
            return T("{0} neden siyah pencere açıyor", (o.Baslik + (Izleyici.Es(dosya, o.Baslik) ? "" : " " + dosya)).Trim());
        }

        /// Bakılacak asıl dosya: komutta geçen betik ya da program; Windows'un kendi dosyalarını saymaz.
        public static string Hedef(Olay o)
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            var l = new List<string>();
            if (o.Tur == "program") l.Add(o.Dosya);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(o.Komut, "[A-Za-z]:\\\\[^\"<>|*?]+?\\.\\w{2,4}(?=[\"\\s]|$)")) l.Add(m.Value);
            l.Add(o.Dosya);
            return l.FirstOrDefault(d => d != "" && !d.StartsWith(win, StringComparison.OrdinalIgnoreCase) && File.Exists(d));
        }

        /// Düzenli geliyorsa "yaklaşık 30 dakikada bir" gibi yazar, yoksa null.
        public static string Duzen(IEnumerable<Olay> olaylar)
        {
            double orta = DuzenDk(olaylar);
            if (orta <= 0) return null;
            if (orta < 55) return T("yaklaşık {0} dakikada bir", Math.Max(1, Math.Round(orta)));
            if (orta < 23 * 60) return T("yaklaşık {0} saatte bir", Math.Round(orta / 60, 1).ToString("0.#"));
            return orta < 25 * 60 ? T("yaklaşık günde bir") : T("yaklaşık {0} günde bir", Math.Round(orta / 1440, 1).ToString("0.#"));
        }

        /// Gelişler arası olağan süre (dakika); düzensizse 0.
        public static double DuzenDk(IEnumerable<Olay> olaylar)
        {
            var z = new List<DateTime>();
            foreach (var o in olaylar.OrderBy(x => x.Zaman))
                if (z.Count == 0 || (o.Zaman - z[z.Count - 1]).TotalSeconds > 50) z.Add(o.Zaman);
            if (z.Count < 4) return 0;
            z = z.Skip(Math.Max(0, z.Count - 30)).ToList();
            var ara = z.Skip(1).Select((t, i) => (t - z[i]).TotalMinutes).OrderBy(x => x).ToList();
            double orta = ara[ara.Count / 2];
            if (ara.Count(x => Math.Abs(x - orta) <= Math.Max(0.5, orta * 0.12)) < ara.Count * 0.7) return 0;
            return orta;
        }
    }
}
