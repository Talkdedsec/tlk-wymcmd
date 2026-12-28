using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Wymcmd
{
    /// Teknik kullanıcılar için komut satırı sürümü. Ekranlı programla aynı kodu ve aynı kayıtları kullanır, kayıtlara yazmaz.
    static class Konsol
    {
        public const int Tamam = 0, Hata = 1, YoneticiGerek = 2, KaynakKapali = 3, Bulunamadi = 4;

        class YanlisKullanim : Exception { public YanlisKullanim(string m) : base(m) { } }

        static string T(string s, params object[] a) { return Dil.T(s, a); }
        static bool json, renkli;
        static readonly object yaziKilit = new object();

        static int Main(string[] arg)
        {
            Kayit.Yazma = false;
            if (arg.Length == 3 && arg[0] == "--gorev") // yönetici onayıyla açılan yardımcı kopya
            {
                try { if (arg[1] == "gizle" || arg[1] == "goster") Gorev.Yap(arg[1], arg[2]); return Tamam; }
                catch (Exception) { return Hata; }
            }
            var eski = Console.OutputEncoding;
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch (IOException) { }
            renkli = !Console.IsOutputRedirected && Environment.GetEnvironmentVariable("NO_COLOR") == null;
            try { return Calistir(arg); }
            catch (YanlisKullanim e) { Yanlis(e.Message); return Hata; }
            catch (UnauthorizedAccessException) { Yanlis(T("Bunun için yönetici izni gerekiyor.")); return YoneticiGerek; }
            catch (Exception e) { Yanlis(e.Message); return Hata; }
            finally { try { Console.ResetColor(); Console.OutputEncoding = eski; } catch (IOException) { } }
        }

        static int Calistir(string[] arg)
        {
            var s = new Secenek(arg);
            Dil.Sec(s.Deger("--lang") ?? "");
            json = s.Var("--json");
            string yer = s.Deger("--records");
            if (yer != null) { if (!Directory.Exists(yer)) throw new YanlisKullanim(T("Klasör yok: {0}", yer)); Kayit.Klasor = Path.GetFullPath(yer); }
            else
            {
                string yan = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "kayitlar"), oteki = Path.Combine(YerelKlasor, "ana-kayitlar");
                Kayit.Klasor = File.Exists(Path.Combine(yan, "pencereler.jsonl")) || !Directory.Exists(oteki) ? yan : oteki;
            }
            string komut = s.Sozcuk(0) ?? "help";
            if (s.Var("--version")) komut = "version";
            if (s.Var("--help")) komut = "help";
            switch (komut)
            {
                case "help": s.Bitir(9); Console.WriteLine(Dil.Tr ? YardimTr : YardimEn); return Tamam;
                case "version": s.Bitir(1); Console.WriteLine("wymcmd " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3)); return Tamam;
                case "list": return Liste(s);
                case "openers": return Acanlar(s);
                case "why": return Neden(s);
                case "watch": return Izle(s);
                case "history": return Gecmis(s);
                case "sources": return Kaynaklar(s);
                case "tasks": return Gorevler(s);
                case "task": return GorevDegis(s);
                case "tree": return Agac(s);
                case "check": return Kontroller(s);
                case "export": return Aktar(s);
                default: throw new YanlisKullanim(T("Böyle bir komut yok: {0}. Yardım için: wymcmd-cli help", komut));
            }
        }

        static string YerelKlasor { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wymcmd2"); } }

        // ---- seçenekler ----

        /// "--ad deger", "--ad=deger" ve düz sözcükler. Tanınmayan ya da kullanılmayan seçenek hata sayılır.
        public class Secenek
        {
            static readonly HashSet<string> Degerli = new HashSet<string> { "--lang", "--records", "--last", "--days", "--type", "--find", "--count", "--for", "--source" };
            readonly Dictionary<string, string> l = new Dictionary<string, string>();
            readonly List<string> sozcuk = new List<string>();
            readonly HashSet<string> bakilan = new HashSet<string> { "--lang", "--json", "--records", "--help", "--version" };

            public Secenek(string[] arg)
            {
                for (int i = 0; i < arg.Length; i++)
                {
                    string a = arg[i];
                    if (a == "-h" || a == "/?") a = "--help";
                    if (!a.StartsWith("--")) { sozcuk.Add(a); continue; }
                    int e = a.IndexOf('=');
                    string ad = e < 0 ? a : a.Substring(0, e), deger = e < 0 ? null : a.Substring(e + 1);
                    if (Degerli.Contains(ad) && deger == null)
                    {
                        if (i + 1 >= arg.Length) throw new YanlisKullanim(T("{0} bir değer ister.", ad));
                        deger = arg[++i];
                    }
                    l[ad] = deger ?? "";
                }
            }
            public bool Var(string ad) { bakilan.Add(ad); return l.ContainsKey(ad); }
            public string Deger(string ad) { bakilan.Add(ad); string v; return l.TryGetValue(ad, out v) ? v : null; }
            public string Sozcuk(int i) { return i < sozcuk.Count ? sozcuk[i] : null; }
            public double Sayi(string ad, double yoksa)
            {
                string v = Deger(ad);
                double d;
                if (v == null) return yoksa;
                if (!double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d) || !(d > 0 && d <= 1000000)) throw new YanlisKullanim(T("{0} için sayı bekleniyordu: {1}", ad, v));
                return d;
            }
            /// Yazım hatası sessizce geçilmesin.
            public void Bitir(int enCokSozcuk)
            {
                foreach (var a in l.Keys) if (!bakilan.Contains(a)) throw new YanlisKullanim(T("Bu komutta böyle bir seçenek yok: {0}", a));
                if (sozcuk.Count > enCokSozcuk) throw new YanlisKullanim(T("Fazladan yazı: {0}", sozcuk[enCokSozcuk]));
            }
        }

        // ---- yazdırma ----

        static void Yaz(string s, ConsoleColor? c = null)
        {
            lock (yaziKilit)
            {
                if (renkli && c != null) Console.ForegroundColor = c.Value;
                Console.WriteLine(Temiz(s));
                if (renkli) Console.ResetColor();
            }
        }
        static void Yanlis(string s) { Console.Error.WriteLine("wymcmd-cli: " + Temiz(s)); }
        /// Komutun içine gizlenmiş uçbirim kodları ekranı bozmasın.
        public static string Temiz(string s)
        {
            var b = new StringBuilder(s.Length);
            foreach (char c in s) b.Append(char.IsControl(c) && c != '\n' && c != '\t' ? '·' : c);
            return b.ToString();
        }
        static void Alan(string ad, string deger) { if (!string.IsNullOrEmpty(deger)) Yaz("  " + ad.PadRight(16) + " " + deger.Replace("\n", "\n" + new string(' ', 19))); }
        static void Nesne(object o) { lock (yaziKilit) Console.WriteLine(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(o)); }
        static string Satir(string s) { return Yazim.Kisalt(s.Replace("\r", " ").Replace("\n", " "), 200); }
        static string Kod(int? k) { return k == null ? "?" : k.Value + " (0x" + k.Value.ToString("X") + ")"; }

        // ---- kayıtlar ----

        /// Ana kayıtlar ve nöbetçide bekleyenler; hiçbiri taşınmaz ya da değiştirilmez.
        static List<Olay> Kayitlar(Secenek s)
        {
            var l = Kayit.Oku();
            if (s.Deger("--records") == null)
                foreach (var ad in new[] { "alinan.jsonl", "pencereler.jsonl" })
                {
                    string d = Path.Combine(YerelKlasor, "kayitlar", ad);
                    try { if (File.Exists(d)) l.AddRange(Kayit.Birlestir(Kayit.Coz(Kayit.Satirlar(d)), l)); }
                    catch (IOException e) { Yanlis(e.Message); }
                }
            return l.OrderByDescending(o => o.Zaman).ToList();
        }

        static List<Olay> Suz(Secenek s, List<Olay> l)
        {
            double gun = s.Sayi("--days", 0);
            string tur = s.Deger("--type"), bul = s.Deger("--find");
            if (tur != null && !Disa.Turler.ContainsValue(tur)) throw new YanlisKullanim(T("Tür şunlardan biri olmalı: {0}", string.Join(", ", Disa.Turler.Values)));
            return l.Where(o => (gun == 0 || o.Zaman >= DateTime.Now.AddDays(-gun)) && (tur == null || Disa.Tur(o) == tur) && (bul == null || Gecer(o, bul))).ToList();
        }
        public static bool Gecer(Olay o, string q)
        {
            return new[] { Yazim.Baslik(o), o.Komut, o.Dosya, o.GorevYol, o.Pid.ToString() }.Concat(o.Zincir).Any(x => x.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || x.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        static int Liste(Secenek s)
        {
            int n = (int)s.Sayi("--last", 50);
            var l = Suz(s, Kayitlar(s)).Take(n).ToList();
            s.Bitir(1);
            if (json) { Nesne(l.ConvertAll(Disa.Nesne)); return Tamam; }
            if (l.Count == 0) { Yaz(T("Kayıt yok.")); return Tamam; }
            foreach (var o in l) SatirYaz(o);
            return Tamam;
        }
        static void SatirYaz(Olay o)
        {
            Yaz(o.Kimlik6 + "  " + Yazim.Uzun(o.Zaman) + "  " + Yazim.Sure(o).PadLeft(8) + "  " + (o.CikisKodu == null ? "?" : o.CikisKodu.ToString()).PadLeft(5) + "  " + Yazim.Baslik(o), o.Uyari.Count > 0 ? ConsoleColor.Yellow : (ConsoleColor?)null);
            Yaz("        " + Satir(o.Komut), ConsoleColor.DarkGray);
        }

        static int Acanlar(Secenek s)
        {
            var g = Suz(s, Kayitlar(s)).GroupBy(o => o.Anahtar).OrderByDescending(x => x.Count()).ToList();
            s.Bitir(1);
            if (json)
            {
                Nesne(g.ConvertAll(x => (object)new Dictionary<string, object> { { "opener", Yazim.Baslik(x.First()) }, { "type", Disa.Tur(x.First()) }, { "count", x.Count() }, { "first", Disa.Saat(x.Last().Zaman) }, { "last", Disa.Saat(x.First().Zaman) },
                    { "everyMinutes", Math.Round(Yazim.DuzenDk(x), 1) }, { "failed", x.Count(Sonuclar.Hata) }, { "warnings", x.Any(o => o.Uyari.Count > 0) }, { "lastId", x.First().Kimlik6 } }));
                return Tamam;
            }
            if (g.Count == 0) Yaz(T("Kayıt yok."));
            foreach (var x in g)
            {
                Yaz(x.Count().ToString().PadLeft(5) + "  " + Yazim.Baslik(x.First()) + "  [" + Yazim.TurAdi(x.First()) + "]", x.Any(o => o.Uyari.Count > 0) ? ConsoleColor.Yellow : (ConsoleColor?)null);
                Yaz("       " + T("son: {0} ({1})", Yazim.Uzun(x.First().Zaman), x.First().Kimlik6) + (Yazim.Duzen(x) == null ? "" : ", " + Yazim.Duzen(x)), ConsoleColor.DarkGray);
            }
            return Tamam;
        }

        static int Neden(Secenek s)
        {
            string kim = s.Sozcuk(1) ?? "last";
            var l = Kayitlar(s);
            s.Bitir(2);
            var o = kim == "last" ? l.FirstOrDefault() : l.FirstOrDefault(x => x.Kimlik6.StartsWith(kim, StringComparison.OrdinalIgnoreCase));
            if (o == null) { Yanlis(kim == "last" ? T("Kayıt yok.") : T("Bu numarayla kayıt yok: {0}", kim)); return Bulunamadi; }
            if (json) { var n = Disa.Nesne(o); n["sha256"] = Denetim.Ozet(o.Dosya); Nesne(n); return Tamam; }
            Ayrinti(o);
            return Tamam;
        }

        static void Ayrinti(Olay o)
        {
            Yaz(Yazim.Kim(o), ConsoleColor.Green);
            Alan("id", o.Kimlik6);
            Alan(T("Açılış"), Yazim.Uzun(o.Zaman) + ", " + Yazim.Sure(o));
            Alan(T("Ne çalıştı"), o.Komut);
            Alan(T("çözülmüş hâli"), Denetim.Acilmis(o.Komut));
            Alan("PID", o.Pid == 0 ? "" : o.Pid.ToString());
            Alan(T("Bitiş"), o.CikisKodu == null ? "" : Kod(o.CikisKodu) + ", " + Sonuclar.Kod(o.CikisKodu.Value));
            Alan(T("Görevin yeri"), o.GorevYol);
            Alan(T("Tahmin"), o.GorevTahmin);
            Alan(T("Programı başlatan"), o.BaslatanGorev == "" ? "" : T("görev: {0}", o.BaslatanGorev));
            Alan(T("Nasıl bilindi"), Yazim.KanitYazi(o));
            Alan(T("Dosya"), o.Dosya);
            Alan("SHA-256", Denetim.Ozet(o.Dosya));
            Alan(T("Dijital imza"), Yazim.Imza(o.Imza));
            foreach (var u in o.Uyari) Yaz("  ! " + T(u), ConsoleColor.Yellow);
            Yaz("");
            Yaz(T("Kim kimi açtı"));
            for (int i = o.Zincir.Count - 1, k = 0; i >= 0; i--, k++)
                Yaz("  " + new string(' ', 2 * k) + (k == 0 ? "" : "└ ") + Satir(o.Zincir[i]) + (i == o.SebepNo ? "   <- " + T("asıl açan") : ""), i == o.SebepNo ? ConsoleColor.Green : ConsoleColor.Gray);
            if (o.Icinde.Count > 0) { Yaz(""); Yaz(T("İçinde çalışanlar")); foreach (var x in o.Icinde) Yaz("  " + Satir(x)); }
            if (o.GorevYol != "") { Yaz(""); Yaz(T("Penceresiz yapmak için:") + " wymcmd-cli task hide \"" + o.GorevYol + "\""); }
        }

        // ---- canlı izleme ----

        static int Izle(Secenek s)
        {
            string bul = s.Deger("--find");
            int adet = (int)s.Sayi("--count", 0);
            double sure = s.Sayi("--for", 0);
            bool bitir = s.Var("--end");
            if (bitir && string.IsNullOrEmpty(bul)) throw new YanlisKullanim(T("--end yalnız --find ile kullanılır; yoksa gelen her pencere kapatılırdı."));
            s.Bitir(1);
            var z = new Izleyici();
            int sayi = 0;
            var isler = new BlockingCollection<Action>();
            var bitti = new ManualResetEvent(false);
            var acik = new List<Olay>(); // yalnız sırayı işleyen kol dokunur
            Action<Olay> kapandi = o =>
            {
                if (!acik.Remove(o)) return;
                if (o.Bitis != null) o.Sure = Math.Max(0, (o.Bitis.Value - o.Zaman).TotalSeconds);
                if (o.Surec != null) o.Icinde = z.Icindekiler(o.Surec);
                if (json) Nesne(Disa.Nesne(o));
                else if (o.Bitis != null) Yaz("        " + T("{0} kapandı: {1}, kod {2}", o.Kimlik6, Yazim.Sure(o), Kod(o.CikisKodu)), ConsoleColor.DarkGray);
                if (adet > 0 && ++sayi >= adet) bitti.Set();
            };
            z.Acildi += o =>
            {
                var t = Task.Factory.StartNew(() =>
                {
                    try { Cozucu.Coz(o); }
                    catch (Exception) { o.Ne = o.Surec.Ad; o.Tur = "bilinmiyor"; o.Baslik = "Bilinmiyor: " + o.Ne; }
                });
                isler.Add(() =>
                {
                    t.Wait();
                    if (bul != null && !Gecer(o, bul)) return;
                    acik.Add(o);
                    var son1 = bitir && !o.SahipTahmin ? z.Sonlandir(o.Surec) : Izleyici.Son.Olmadi;
                    o.Sonlandirildi = son1 == Izleyici.Son.Oldu;
                    // çok hızlı kapanan pencerenin "kapandı" haberi "açıldı"dan önce gelmiş olabilir
                    Action son = () => { if (o.Bitis != null) kapandi(o); };
                    if (json) { son(); return; }
                    Yaz(o.Kimlik6 + "  " + o.Zaman.ToString("HH:mm:ss.fff") + "  " + Yazim.Kim(o), o.Uyari.Count > 0 ? ConsoleColor.Yellow : ConsoleColor.Green);
                    Yaz("        " + Satir(o.Komut));
                    foreach (var u in o.Uyari) Yaz("      ! " + T(u), ConsoleColor.Yellow);
                    if (o.Sonlandirildi) Yaz("        " + T("sonlandırıldı"), ConsoleColor.Yellow);
                    else if (bitir && o.SahipTahmin) Yaz("        " + T("sonlandırılmadı: pencerenin kime ait olduğu kesin değil"), ConsoleColor.Yellow);
                    else if (son1 == Izleyici.Son.Korunuyor) Yaz("        " + T("sonlandırılmadı: içinde Windows'un ya da bir kurulumun işi çalışıyor"), ConsoleColor.Yellow);
                    else if (bitir && o.Bitis == null) Yaz("        " + T("sonlandırılamadı"), ConsoleColor.Yellow);
                    son();
                });
            };
            z.Kapandi += o => isler.Add(() => kapandi(o));
            var kol = new Thread(() => { foreach (var i in isler.GetConsumingEnumerable()) try { i(); } catch (Exception e) { Yanlis(e.Message); } }) { IsBackground = true };
            kol.Start();
            Console.CancelKeyPress += (g, e) => { e.Cancel = true; bitti.Set(); };
            z.Baslat();
            if (!json) Yaz(T("İzliyor. Durdurmak için Ctrl+C."), ConsoleColor.DarkGray);
            bool zamani = !bitti.WaitOne(sure > 0 ? TimeSpan.FromSeconds(sure) : Timeout.InfiniteTimeSpan);
            z.Durdur(); // bundan sonra yeni iş gelmez
            isler.Add(() => { foreach (var o in acik.ToArray()) kapandi(o); });
            isler.CompleteAdding();
            kol.Join(5000);
            return zamani && adet > 0 ? Bulunamadi : Tamam; // istenen sayıda pencere gelmeden süre doldu
        }

        // ---- geriye dönük ----

        static string Aciklama(string kaynak, string durum)
        {
            if (durum == Izler.Acik) return T("okunabiliyor");
            if (durum == Izler.Yavas) return T("kayıt çok büyük, 5 saniyede bakılamadı; history yine de dener");
            if (durum == Izler.Yonetici) return T("okumak için yönetici olarak aç");
            switch (kaynak)
            {
                case "task": return T("kapalı; yönetici olarak açmak için:") + " wevtutil sl " + Gunluk.Ad + " /e:true";
                case "security": return T("kayıt yok; süreç denetimi kapalı olabilir. Yönetici olarak açmak için:") + " auditpol /set /subcategory:{0CCE922B-69AE-11D9-BED3-505054503030} /success:enable";
                case "sysmon": return T("Sysmon kurulu değil ya da kayıt yok");
                default: return T("kayıt yok");
            }
        }

        static int Kaynaklar(Secenek s)
        {
            s.Bitir(1);
            var l = Izler.Kaynaklar.Select(k => new { Ad = k, Hal = Izler.Durum(k) }).ToList();
            if (json) { Nesne(l.Select(x => new Dictionary<string, object> { { "source", x.Ad }, { "state", x.Hal }, { "note", Aciklama(x.Ad, x.Hal) } })); return Tamam; }
            foreach (var x in l) Yaz(x.Ad.PadRight(12) + x.Hal.PadRight(9) + Aciklama(x.Ad, x.Hal), x.Hal == Izler.Acik ? ConsoleColor.Green : ConsoleColor.Gray);
            return Tamam;
        }

        static int Gecmis(Secenek s)
        {
            double gun = s.Sayi("--days", 1);
            int n = (int)s.Sayi("--last", 200);
            string secilen = s.Deger("--source"), bul = s.Deger("--find");
            bool hepsi = s.Var("--all");
            s.Bitir(1);
            var ist = secilen == null ? Izler.Kaynaklar : secilen.Split(',');
            foreach (var k in ist) if (!Izler.Kaynaklar.Contains(k)) throw new YanlisKullanim(T("Kaynak şunlardan biri olmalı: {0}", string.Join(", ", Izler.Kaynaklar)));
            var hal = ist.ToDictionary(k => k, k => Izler.Durum(k));
            var acik = ist.Where(k => hal[k] == Izler.Acik || hal[k] == Izler.Yavas).ToList();
            foreach (var k in ist) if (!acik.Contains(k)) Yanlis(k + ": " + Aciklama(k, hal[k]));
            if (acik.Count == 0) return hal.ContainsValue(Izler.Yonetici) ? YoneticiGerek : KaynakKapali;
            var yarim = new List<string>();
            var bulunan = Izler.Bul(acik, TimeSpan.FromDays(gun), hepsi, yarim);
            foreach (var k in yarim) Yanlis(k + ": " + T("kayıt çok büyük, yalnız en yeni bölümü okunabildi"));
            var l = bulunan.Where(x => bul == null || (x.Program + "\n" + x.Komut + "\n" + x.UstAd + "\n" + x.UstKomut + "\n" + x.Gorev).IndexOf(bul, StringComparison.OrdinalIgnoreCase) >= 0).Take(n).ToList();
            if (json)
            {
                Nesne(l.ConvertAll(x => new Dictionary<string, object> { { "time", Disa.Saat(x.Zaman) }, { "source", x.Kaynak }, { "program", x.Program }, { "command", x.Komut }, { "pid", x.Pid }, { "parentPid", x.UstPid }, { "parent", x.UstAd }, { "parentCommand", x.UstKomut }, { "task", x.Gorev }, { "user", x.Kullanici }, { "exitCode", x.Kod } }));
                return Tamam;
            }
            foreach (var x in l)
            {
                Yaz(Yazim.Uzun(x.Zaman) + "  " + x.Kaynak.PadRight(10) + "  " + x.Program + (x.Pid == 0 ? "" : " (" + x.Pid + ")") + (x.Kod == null ? "" : "  " + T("kod {0}", Kod(x.Kod))));
                if (x.Komut != "") Yaz("        " + Satir(x.Komut), ConsoleColor.DarkGray);
                string ust = x.Gorev != "" ? T("görev: {0}", x.Gorev) : x.UstAd != "" ? T("açan: {0}", Satir(x.UstKomut != "" ? x.UstKomut : x.UstAd)) : "";
                if (ust != "") Yaz("        " + ust, ConsoleColor.Green);
            }
            Yaz(l.Count == 0 ? T("Bu süre içinde kayıt yok.") : T("Bunlar başlatılan konsol programları; pencerenin ekranda göründüğü kesin değil."), ConsoleColor.DarkGray);
            return Tamam;
        }

        // ---- görevler ----

        static int Gorevler(Secenek s)
        {
            s.Bitir(1);
            var l = Adaylar.Bul();
            if (json) { Nesne(l.ConvertAll(o => new Dictionary<string, object> { { "name", o.Baslik }, { "type", Disa.Tur(o) }, { "enabled", o.Aday.Acik }, { "when", o.Aday.Zaman }, { "next", o.Aday.Sonraki == DateTime.MaxValue ? null : Disa.Saat(o.Aday.Sonraki) }, { "last", o.Aday.Son == null ? null : Disa.Saat(o.Aday.Son.Value) }, { "command", o.Komut }, { "location", o.Aday.Yer } })); return Tamam; }
            if (l.Count == 0) Yaz(T("Siyah pencere açabilecek görev ya da başlangıç programı bulunamadı."));
            foreach (var o in l)
            {
                Yaz((o.Aday.Acik ? "+ " : "- ") + o.Aday.Yer + "  [" + (o.Aday.Acik ? o.Aday.Zaman : T("kapalı")) + "]", o.Aday.Acik ? (ConsoleColor?)null : ConsoleColor.DarkGray);
                Yaz("    " + Satir(o.Komut), ConsoleColor.DarkGray);
            }
            return Tamam;
        }

        static int GorevDegis(Secenek s)
        {
            string ne = s.Sozcuk(1), yol = s.Sozcuk(2);
            s.Bitir(3);
            var isler = new Dictionary<string, string> { { "hide", "gizle" }, { "restore", "goster" }, { "off", "kapat" }, { "on", "ac" } };
            if (ne == null || yol == null || !isler.ContainsKey(ne)) throw new YanlisKullanim(T("Kullanım: {0}", "wymcmd-cli task hide|restore|off|on \\Task"));
            if (!yol.StartsWith("\\")) yol = "\\" + yol;
            var h = Gorev.Hal(yol);
            if (h == null) { Yanlis(T("Bu görev artık yok ya da okumaya iznimiz yok.")); return Bulunamadi; }
            if (ne == "hide" && !h.Uygun) { Yanlis(h.Penceresiz ? T("Penceresiz çalışıyor") : T("Pencere buradan gizlenemiyor")); return h.Penceresiz ? Tamam : Hata; }
            if (ne == "restore" && !h.Penceresiz) { Yanlis(T("Bu görevi wymcmd gizlememiş.")); return Hata; }
            bool oldu = Gorev.Uygula(isler[ne], yol);
            if (json) Nesne(new Dictionary<string, object> { { "task", yol }, { "action", ne }, { "done", oldu } });
            else if (oldu) Yaz(T("Yapıldı: {0}", yol), ConsoleColor.Green);
            else Yanlis(T("Yapılamadı. Yönetici onayı verilmemiş olabilir."));
            return oldu ? Tamam : Hata;
        }

        // ---- süreç ağacı, kontrol, dışa aktarma ----

        class Canli { public int Pid, Ust; public string Ad = "", Komut = ""; public DateTime Basla; }

        static int Agac(Secenek s)
        {
            int pid;
            if (!int.TryParse(s.Sozcuk(1) ?? "", out pid)) throw new YanlisKullanim(T("Kullanım: {0}", "wymcmd-cli tree <pid>"));
            s.Bitir(2);
            var l = new Dictionary<int, Canli>();
            using (var a = new ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, Name, CommandLine, CreationDate FROM Win32_Process"))
                foreach (ManagementObject m in a.Get())
                {
                    var c = new Canli { Pid = (int)(uint)m["ProcessId"], Ust = (int)(uint)m["ParentProcessId"], Ad = (string)m["Name"] ?? "", Komut = (string)m["CommandLine"] ?? "" };
                    if (m["CreationDate"] != null) c.Basla = ManagementDateTimeConverter.ToDateTime((string)m["CreationDate"]);
                    l[c.Pid] = c;
                }
            Canli x;
            if (!l.TryGetValue(pid, out x)) { Yanlis(T("Bu numarayla çalışan program yok: {0}", pid)); return Bulunamadi; }
            // numara yeniden kullanılmışsa "üst" sonradan başlamış görünür; o bağ sayılmaz
            Func<Canli, Canli> ust = c => { Canli u; return c.Ust != 0 && l.TryGetValue(c.Ust, out u) && u.Pid != c.Pid && u.Basla <= c.Basla ? u : null; };
            var yukari = new List<Canli>();
            for (var u = x; u != null && yukari.Count < 50; u = ust(u)) yukari.Insert(0, u);
            var satir = new List<KeyValuePair<int, Canli>>();
            for (int i = 0; i < yukari.Count; i++) satir.Add(new KeyValuePair<int, Canli>(i, yukari[i]));
            Action<Canli, int> asagi = null;
            asagi = (c, d) => { foreach (var a in l.Values.Where(y => ust(y) == c).OrderBy(y => y.Basla)) { satir.Add(new KeyValuePair<int, Canli>(d, a)); if (d < 60) asagi(a, d + 1); } };
            asagi(x, yukari.Count);
            if (json) { Nesne(satir.ConvertAll(k => new Dictionary<string, object> { { "depth", k.Key }, { "pid", k.Value.Pid }, { "parentPid", k.Value.Ust }, { "name", k.Value.Ad }, { "command", k.Value.Komut }, { "started", k.Value.Basla == DateTime.MinValue ? null : Disa.Saat(k.Value.Basla) } })); return Tamam; }
            foreach (var k in satir) Yaz(new string(' ', 2 * k.Key) + k.Value.Ad + " (" + k.Value.Pid + ")  " + Satir(k.Value.Komut), k.Value == x ? ConsoleColor.Green : (ConsoleColor?)null);
            return Tamam;
        }

        static int Kontroller(Secenek s)
        {
            s.Bitir(1);
            // kapalıyken kayıt ayarı ekranlı programındır, burada sorulmaz
            var l = Kontrol.Bak(true, true);
            if (json) { Nesne(l.ConvertAll(o => new Dictionary<string, object> { { "check", o.Baslik }, { "problem", o.Denetleme.Sorun }, { "result", o.Denetleme.Sonuc } })); return Tamam; }
            foreach (var o in l) { Yaz((o.Denetleme.Sorun ? "! " : "  ") + o.Baslik, o.Denetleme.Sorun ? ConsoleColor.Yellow : ConsoleColor.Green); Yaz("    " + o.Denetleme.Sonuc, ConsoleColor.DarkGray); }
            return Tamam;
        }

        static int Aktar(Secenek s)
        {
            string d = s.Sozcuk(1);
            if (d == null || !Disa.Uygun(d)) throw new YanlisKullanim(T("Kullanım: {0}", "wymcmd-cli export file.csv|file.json"));
            var l = Suz(s, Kayitlar(s));
            s.Bitir(2);
            Disa.Yaz(l, Path.GetFullPath(d));
            if (!json) Yaz(T("{0} kayıt yazıldı: {1}", l.Count, Path.GetFullPath(d)));
            return Tamam;
        }

        const string YardimEn = @"wymcmd command line: who opened that console window?

  watch      show console windows as they open
             --find <text>  --count <n>  --for <seconds>  --end (with --find: end the match)
  why [id]   everything known about one window (default: the last one)
  list       recorded windows            --last <n>  --days <n>  --type <t>  --find <text>
  openers    who opened them, how often  --days <n>  --type <t>  --find <text>
  history    programs started while nothing was watching, from the logs of Windows
             --days <n>  --source task,security,sysmon,powershell  --find <text>  --last <n>  --all
  sources    which logs of Windows can be read
  tasks      tasks and startup programs that can open a console window
  task       hide|restore|off|on <\Task>   change a scheduled task
  tree       <pid>   parents and children of a running program
  check      settings that make Command Prompt open and close
  export     <file.csv|file.json>   --days <n>  --type <t>  --find <text>

  --json     machine-readable output (watch: one object per line)
  --lang     tr or en
  --records  <folder>   read the records of another copy

Exit codes: 0 done, 1 error, 2 needs administrator, 3 log is off, 4 not found
Commands can contain passwords. Look before you share the output.";

        const string YardimTr = @"wymcmd komut satırı: o siyah pencereyi kim açtı?

  watch      pencereleri açıldıkça gösterir
             --find <yazı>  --count <n>  --for <saniye>  --end (--find ile: eşleşeni sonlandırır)
  why [id]   bir pencere hakkında bilinen her şey (yazılmazsa sonuncusu)
  list       kayıtlı pencereler          --last <n>  --days <n>  --type <t>  --find <yazı>
  openers    kim, kaç kez açtı           --days <n>  --type <t>  --find <yazı>
  history    hiçbir şey izlemiyorken başlatılanlar, Windows'un kayıtlarından
             --days <n>  --source task,security,sysmon,powershell  --find <yazı>  --last <n>  --all
  sources    Windows'un hangi kayıtları okunabiliyor
  tasks      siyah pencere açabilecek görevler ve başlangıç programları
  task       hide|restore|off|on <\Görev>   zamanlanmış görevi değiştirir
  tree       <pid>   çalışan programın üstleri ve altları
  check      Komut İstemi'nin açılıp kapanmasına yol açan ayarlar
  export     <dosya.csv|dosya.json>   --days <n>  --type <t>  --find <yazı>

  --json     makinenin okuyacağı çıktı (watch: her satır bir nesne)
  --lang     tr ya da en
  --records  <klasör>   başka bir kopyanın kayıtlarını okur

Çıkış kodları: 0 tamam, 1 hata, 2 yönetici izni gerek, 3 kayıt kapalı, 4 bulunamadı
Komutların içinde parola geçebilir. Çıktıyı paylaşmadan önce bak.";
    }
}
