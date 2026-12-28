using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Wymcmd
{
    /// Kayıtlar programın yanındaki "kayitlar" klasöründe, her satır bir pencere.
    /// Oraya yazılamıyorsa kullanıcının kendi klasörü kullanılır; yazılamayan kayıt bellekte bekler, kaybolmaz.
    static class Kayit
    {
        static readonly object kilit = new object();
        public const int EnCok = 5000;
        static string klasor;

        /// Yönetici izniyle açılan yardımcı kopya hiçbir dosyaya yazmaz: klasörü başkası değiştirmiş olabilir.
        public static bool Yazma = true;
        /// Son yazma denemesi başarısız mı?
        public static bool Sorun { get; private set; }

        public static string Klasor
        {
            get
            {
                lock (kilit)
                    return klasor ?? (klasor = YerSec(Winget ? YerelYer : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "kayitlar"), YerelYer));
            }
            set { lock (kilit) klasor = value; }
        }
        public static string YerelYer { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wymcmd2", "ana-kayitlar"); } }

        /// winget ile mi kuruldu? Program o zaman ortak bir klasördeki bağlantıdan açılır; kayıtlar oraya değil kullanıcının klasörüne yazılır.
        public static bool Winget { get { return WingetMi(System.Reflection.Assembly.GetEntryAssembly().Location); } }
        public static bool WingetMi(string exe)
        {
            if (exe.IndexOf(@"\WinGet\Links\", StringComparison.OrdinalIgnoreCase) >= 0 || exe.IndexOf(@"\WinGet\Packages\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            try { return (File.GetAttributes(exe) & FileAttributes.ReparsePoint) != 0; } catch (Exception) { return false; }
        }
        static string Dosya { get { return Path.Combine(Klasor, "pencereler.jsonl"); } }

        public static string YerSec(string asil, string yedek)
        {
            if (!Yazma) return asil;
            try
            {
                Directory.CreateDirectory(asil);
                string d = Path.Combine(asil, "yazma-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(d, "x");
                File.Delete(d);
                return asil;
            }
            catch (Exception)
            {
                try
                {
                    Directory.CreateDirectory(yedek);
                    foreach (var ad in new[] { "pencereler.jsonl", "ayarlar.json" }) // salt okunur yerdeki eski kayıtlar kaybolmasın
                    {
                        string eski = Path.Combine(asil, ad), yeni = Path.Combine(yedek, ad);
                        if (File.Exists(eski) && !File.Exists(yeni)) File.Copy(eski, yeni);
                    }
                }
                catch (Exception) { } // yazarken yine denenir ve kullanıcıya söylenir
                return yedek;
            }
        }

        public static bool Yaz(Olay o)
        {
            lock (kilit)
            {
                if (o.Yazildi) return true;
                return o.Yazildi = Satir(Metin(o));
            }
        }

        public static string Metin(Olay o) { return new JavaScriptSerializer().Serialize(o); }

        /// Nöbetçi için: pencere açılınca bir, kapanınca bir satır (bilgisayar aniden kapansa da ilki kalır).
        public static bool Satir(string metin) { lock (kilit) { bool oldu = Ekle(Dosya, metin); Sorun = !oldu; return oldu; } }

        /// Başka bir kopya o an yazıyor olsa da okur.
        public static string[] Satirlar(string dosya)
        {
            using (var r = new StreamReader(new FileStream(dosya, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8))
                return r.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// Yer açmak gerekince kimler kalsın: önce her açanın son 20 kaydı, sonra en yeniler. Çok sık gelen bir pencere, seyrek geleni listeden silemez.
        public static bool[] Kalacaklar(IList<string> anahtarlar, int enCok)
        {
            var kal = new bool[anahtarlar.Count];
            var sayi = new Dictionary<string, int>();
            int n = 0;
            for (int i = kal.Length - 1; i >= 0 && n < enCok; i--)
            {
                int s;
                sayi.TryGetValue(anahtarlar[i], out s);
                if (s >= 20) continue;
                sayi[anahtarlar[i]] = s + 1;
                kal[i] = true;
                n++;
            }
            for (int i = kal.Length - 1; i >= 0 && n < enCok; i--) if (!kal[i]) { kal[i] = true; n++; }
            return kal;
        }

        /// Dosya çok uzadıysa eskileri siler. Biraz fazla siler ki her açılışta yeniden yazılmasın.
        public static string[] Kirp()
        {
            lock (kilit)
            {
                if (!File.Exists(Dosya)) return new string[0];
                var satirlar = Satirlar(Dosya);
                if (satirlar.Length <= EnCok || !Yazma) return satirlar;
                var dolu = new List<string>();
                var anahtar = new List<string>();
                foreach (var s in satirlar) foreach (var o in Coz(new[] { s })) { dolu.Add(s); anahtar.Add(o.Anahtar); }
                var kal = Kalacaklar(anahtar, EnCok * 9 / 10);
                int sira = 0;
                dolu.RemoveAll(x => !kal[sira++]);
                var kalan = dolu.ToArray();
                Yerine(Dosya, string.Join(Environment.NewLine, kalan) + Environment.NewLine);
                return kalan;
            }
        }

        /// Önce yanına yazar, sonra yer değiştirir; yarıda kalırsa eski dosya sağlam kalır.
        public static void Yerine(string dosya, string icerik)
        {
            string yeni = dosya + ".yeni";
            using (var s = new FileStream(yeni, FileMode.Create, FileAccess.Write))
            {
                var b = new UTF8Encoding(false).GetBytes(icerik);
                s.Write(b, 0, b.Length);
                s.Flush(true);
            }
            if (File.Exists(dosya)) File.Replace(yeni, dosya, null); else File.Move(yeni, dosya);
        }

        public static List<Olay> Oku()
        {
            var satirlar = new string[0];
            try { satirlar = Kirp(); } catch (Exception e) { Hata("okuma", e); }
            return Coz(satirlar);
        }

        /// Nöbetçinin biriktirdiklerini alır. Dosya o an kullanılıyorsa boş döner, sonra yine denenir.
        /// "alinan.jsonl", kayıtlar yazıldığı kesinleşince silinir.
        public static List<Olay> NobetcidenAl(string yer)
        {
            string asil = Path.Combine(yer, "pencereler.jsonl"), alinan = Path.Combine(yer, "alinan.jsonl");
            try
            {
                if (!File.Exists(alinan)) { if (!File.Exists(asil)) return new List<Olay>(); File.Move(asil, alinan); }
                return Coz(File.ReadAllLines(alinan, Encoding.UTF8));
            }
            catch (IOException) { return new List<Olay>(); }
            catch (Exception e) { Hata("nöbetçi kaydı", e); return new List<Olay>(); }
        }

        /// Aynı pencerenin açılış ve kapanış satırından sonuncusu kalır; listede zaten olanlar gelmez.
        public static List<Olay> Birlestir(List<Olay> gelen, List<Olay> olan)
        {
            var son = new Dictionary<string, Olay>();
            var sira = new List<string>();
            foreach (var o in gelen)
            {
                string a = o.Pid + "|" + o.Zaman.Ticks + "|" + o.Komut;
                if (!son.ContainsKey(a)) sira.Add(a);
                son[a] = o;
            }
            var l = new List<Olay>();
            foreach (var a in sira)
            {
                var o = son[a];
                if (!olan.Exists(x => x.Pid == o.Pid && x.Komut == o.Komut && Math.Abs((x.Zaman - o.Zaman).TotalMilliseconds) < 50)) l.Add(o);
            }
            return l;
        }

        public static List<Olay> Coz(string[] satirlar)
        {
            var l = new List<Olay>();
            var c = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            foreach (var satir in satirlar)
            {
                if (satir.Trim() == "") continue;
                try
                {
                    var o = c.Deserialize<Olay>(satir);
                    o.Zaman = o.Zaman.ToLocalTime();
                    o.Yazildi = true;
                    if (o.Baslik == "") // ilk sürümün kayıtları
                    {
                        o.Tur = o.Kim.StartsWith("Zamanlanmış görev") ? "gorev" : o.Kim.StartsWith("Windows hizmeti") ? "hizmet" : o.Kim.StartsWith("Sen ") ? "kullanici" : o.Kim.StartsWith("Bilinmiyor") ? "bilinmiyor" : "program";
                        o.Baslik = o.Kim;
                    }
                    l.Add(o);
                }
                catch (Exception) { } // yarım kalmış satır, gerisini engellemesin
            }
            return l;
        }

        public static bool Sil() { lock (kilit) { try { File.Delete(Dosya); return true; } catch (Exception e) { Hata("silme", e); return false; } } }

        public static void Hata(string yer, Exception e)
        {
            lock (kilit) Ekle(Path.Combine(Klasor, "hata.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + yer + ": " + e);
        }

        static bool Ekle(string dosya, string satir)
        {
            if (!Yazma) return false;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dosya));
                if (dosya.EndsWith("hata.txt") && File.Exists(dosya) && new FileInfo(dosya).Length > 1000000) File.Delete(dosya);
                using (var s = new FileStream(dosya, FileMode.Append, FileAccess.Write, FileShare.Read))
                {
                    long bas = s.Length;
                    var b = new UTF8Encoding(false).GetBytes(satir + Environment.NewLine);
                    try { s.Write(b, 0, b.Length); s.Flush(); }
                    catch (IOException) { try { s.SetLength(bas); } catch (IOException) { } throw; } // disk doldu: yarım satır bırakma
                }
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
