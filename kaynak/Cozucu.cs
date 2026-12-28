using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Wymcmd
{
    /// Ekrana gelen bir siyah pencere.
    class Olay
    {
        [ScriptIgnore] public Surec Surec;
        [ScriptIgnore] public IntPtr Pencere;
        [ScriptIgnore] public string Arguman = "";
        [ScriptIgnore] public Aday Aday; // yakalanmış pencere değil, olası açan
        public DateTime Zaman { get; set; }
        [ScriptIgnore] public DateTime? Bitis;
        public double? Sure { get; set; }
        public string Ne { get; set; }
        public string Komut { get; set; }
        public string Kim { get; set; }
        public string Oneri { get; set; }
        public string Dosya { get; set; }
        public List<string> Zincir { get; set; }
        public List<string> Icinde { get; set; }
        /// gorev, hizmet, program, kullanici, wmi, bilinmiyor
        public string Tur { get; set; }
        public string Baslik { get; set; }
        public string GorevYol { get; set; }
        /// Kesin bulunamayan görev için en yakın tahmin
        public string GorevTahmin { get; set; }
        /// Görev nereden bilindi: numara, gunluk (ikisi de Windows'un verdiği işlem numarası), komut (tam eşleşme)
        public string Kanit { get; set; }
        /// Hizmetin değişmeyen kısa adı
        public string HizmetAd { get; set; }
        public int Pid { get; set; }
        /// Pencereyi açan, kendisi ekranda görünmeyen betiğin komutu (wscript, pythonw gibi)
        public string Betik { get; set; }
        /// Uzun süredir açık olan programı ilk başlatan görev (pencereyi o an görev açtırmış sayılmaz)
        public string BaslatanGorev { get; set; }
        /// Pencerenin sahibi Windows'tan öğrenilemedi, tahmin edildi
        public bool SahipTahmin { get; set; }
        /// "Gelince sonlandır" kuralı ya da kullanıcı kapattı
        public bool Sonlandirildi { get; set; }
        /// Yakalanmadı, Windows'un görev geçmişinden okundu
        public bool Gecmis { get; set; }
        public string Imza { get; set; }
        /// Başlangıç programıysa kayıtlı olduğu yer
        public string BaslangicYer { get; set; }
        public int? CikisKodu { get; set; }
        public bool Nobetci { get; set; } // wymcmd kapalıyken nöbetçi kaydetti
        [ScriptIgnore] public Denetleme Denetleme;
        /// Zincirde asıl sebebin sırası (0 = pencerenin kendisi)
        public int SebepNo { get; set; }
        public List<string> Uyari { get; set; }
        [ScriptIgnore] public bool Yazildi;

        public Olay() { BaslatanGorev = ""; Ne = Komut = Kim = Oneri = Dosya = Tur = Baslik = GorevYol = Imza = BaslangicYer = GorevTahmin = Kanit = HizmetAd = Betik = ""; SebepNo = -1; Uyari = new List<string>(); Zincir = new List<string>(); Icinde = new List<string>(); }
        /// Aynı açanı tanımak için; ekrandaki addan ve dilden bağımsızdır.
        [ScriptIgnore] public string Anahtar { get { return Tur + "|" + Kimlik.ToLowerInvariant(); } }

        /// "Gelince sonlandır" açanın her penceresine değil, yalnız bu komuta uygulanır. Her seferinde değişen uzun sayılar önemsenmez.
        [ScriptIgnore]
        public string KomutAnahtari { get { return Anahtar + "\n" + Regex.Replace(Komut.Trim().ToLowerInvariant(), @"\b(?=[0-9a-f-]*\d)[0-9a-f]{8,}(-[0-9a-f]{4,})*\b|\d{5,}", "#"); } }

        /// Komut satırında kaydı göstermek için kısa numara; kaydedilip okununca değişmez.
        [ScriptIgnore]
        public string Kimlik6
        {
            get
            {
                long ms = Zaman.ToUniversalTime().Ticks / TimeSpan.TicksPerMillisecond;
                using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(Pid + "|" + ms + "|" + Komut)), 0, 3).Replace("-", "").ToLowerInvariant();
            }
        }

        /// Uzun listede aynı ad binlerce kez hesaplanmasın.
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> saklanan = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
        static string Sakla(string tur, string s, Func<string, string> yap)
        {
            string v;
            if (saklanan.TryGetValue(tur + s, out v)) return v;
            if (saklanan.Count > 5000) saklanan.Clear();
            return saklanan[tur + s] = yap(s);
        }

        string Kimlik
        {
            get
            {
                switch (Tur)
                {
                    case "gorev": return GorevYol != "" ? GorevYol : "?" + (GorevTahmin != "" ? GorevTahmin : Baslik);
                    case "hizmet": return HizmetAd != "" ? HizmetAd : Baslik;
                    case "baslangic": return BaslangicYer + "|" + Baslik;
                    // "app-1.2.3" gibi klasörler her güncellemede değişir
                    case "program": return Dosya != "" ? Sakla("p", Dosya, x => Regex.Replace(x, @"\d+(\.\d+)+", "#")) : Baslik;
                    case "kullanici": case "wmi": case "bilinmiyor": return Sakla("k", Betik != "" ? Betik : Komut, Cozucu.IsAdi);
                    default: return Baslik;
                }
            }
        }
    }

    /// "Bunu kim açtı?" sorusunu yanıtlar.
    static class Cozucu
    {
        // Kendisi sebep olmayan, yalnız başkasının işini yapan programlar.
        static readonly HashSet<string> Araci = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "cmd.exe", "powershell.exe", "pwsh.exe", "conhost.exe", "OpenConsole.exe", "wscript.exe", "cscript.exe",
          "sh.exe", "bash.exe", "node.exe", "python.exe", "pythonw.exe", "py.exe", "rundll32.exe", "mshta.exe", "git.exe", "env.exe" };

        // Araçların ekranda hiç görünmeyenleri: açtıkları pencerenin sebebi içlerindeki betiktir.
        static readonly HashSet<string> Gorunmez = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "wscript.exe", "mshta.exe", "pythonw.exe", "rundll32.exe" };

        // Testler bilgisayarın kendi hizmetleri ve başlangıç kayıtları yerine örnek verebilsin
        public static Func<int, List<KeyValuePair<string, string>>> Hizmetler = HizmetOku;
        public delegate string GorevArama(Surec s, out string kanit);
        public static GorevArama GorevAra = GorevBul;
        public static Func<List<Olay>> Baslangic = () => Adaylar.Baslangiclar(true);
        public static Func<List<KeyValuePair<string, string>>> Abonelikler = AbonelikOku;

        /// Komutun asıl çalıştırdığı dosya: "cmd /c C:\\x\\yedek.bat" için yedek.bat'ın yolu.
        public static string IsAdi(string komut)
        {
            string ilk = null;
            foreach (Match m in Regex.Matches(komut, "[^\"<>|*?\\r\\n]*?\\.(?:bat|cmd|ps1|py|js|vbs|exe|com)(?=[\"\\s,;)]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                string y = m.Value.Trim();
                int i = Regex.Match(y, @"[A-Za-z]:\\|\\\\").Index; // önündeki parametreleri at
                y = i > 0 ? y.Substring(i) : y.IndexOf(":\\", StringComparison.Ordinal) == 1 || y.StartsWith(@"\\") ? y : y.Substring(y.LastIndexOf(' ') + 1);
                if (y == "" || y.Contains("://")) continue;
                if (!Araci.Contains(y.Substring(y.LastIndexOf('\\') + 1))) return y;
                ilk = ilk ?? y;
            }
            if (ilk != null) return ilk;
            komut = komut.Trim();
            return komut.Length > 80 ? komut.Substring(0, 80) : komut;
        }

        public static void Coz(Olay o)
        {
            var s = o.Surec;
            o.Pid = s.Pid;
            o.Ne = s.Ad;
            o.Komut = s.Komut != "" ? s.Komut : (s.Yol != "" ? s.Yol : s.Ad);
            o.Zincir.Clear();
            o.Uyari = Denetim.Komut(o.Komut);
            for (var u = s; u != null && o.Zincir.Count < 15; u = u.Ust)
            {
                string k = u.Komut != "" ? u.Komut : u.Yol;
                if (k.Length > 500) k = k.Substring(0, 500) + "…";
                o.Zincir.Add(u.Ad + "  (" + u.Pid + ")  " + k);
                if (u.Ust == null && u.UstPid > 4) o.Zincir.Add("(önceden kapanmış program, no " + u.UstPid + ")");
            }

            Surec cocuk = s, sebep = s.Ust;
            List<KeyValuePair<string, string>> kendi;
            while (sebep != null && Araci.Contains(sebep.Ad))
            {
                if (Gorunmez.Contains(sebep.Ad)) o.Betik = sebep.Komut != "" ? sebep.Komut : sebep.Ad;
                cocuk = sebep; sebep = sebep.Ust;
            }

            if (sebep == null)
            {
                o.Dosya = cocuk.Yol;
                o.Tur = "bilinmiyor";
                o.Baslik = "Bilinmiyor: " + cocuk.Ad;
                o.SebepNo = Sira(s, cocuk);
                return;
            }

            o.Dosya = sebep.Yol;
            o.SebepNo = Sira(s, sebep);
            o.Tur = "program";
            if (Izleyici.Es(sebep.Ad, "explorer.exe"))
            {
                o.Tur = "kullanici";
                // Windows açıldıktan az sonra geldiyse ve başlangıç listesindeyse açan odur
                var b = sebep.Basla != DateTime.MinValue && (cocuk.Basla - sebep.Basla).TotalMinutes < 5
                    ? Baslangic().Find(x => x.Dosya != "" && (KomutAyni(cocuk.Komut, x.Dosya, x.Arguman) || KomutAyni(cocuk.Komut, x.Komut, ""))) : null;
                if (b != null)
                {
                    o.Tur = "baslangic";
                    o.Baslik = b.Baslik;
                    o.BaslangicYer = b.BaslangicYer;
                    o.Dosya = b.Dosya;
                    return;
                }
                o.Baslik = "Sen ya da başlangıç programı";
            }
            else if (Izleyici.Es(sebep.Ad, "svchost.exe") || Izleyici.Es(sebep.Ad, "taskeng.exe"))
            {
                var h = Hizmetler(sebep.Pid);
                string kanit = "", g = "";
                bool gorev = Izleyici.Es(sebep.Ad, "taskeng.exe") || h.Exists(x => Izleyici.Es(x.Key, "Schedule"));
                if (gorev)
                {
                    g = GorevAra(cocuk, out kanit);
                    if (g == "" && h.Count > 1) gorev = false; // aynı süreçte başka hizmetler de var, görev olduğu söylenemez
                }
                if (gorev)
                {
                    o.Tur = "gorev";
                    o.Kanit = kanit;
                    if (o.SahipTahmin) o.Kanit = kanit = ""; // pencerenin kendisi tahminse görev de tahmindir
                    if (kanit != "") o.GorevYol = g; else o.GorevTahmin = g;
                    o.Baslik = g == "" ? "Adı okunamayan görev: " + cocuk.Ad : g.Substring(g.LastIndexOf('\\') + 1);
                    o.Dosya = cocuk.Yol;
                }
                else HizmetYaz(o, h, sebep);
            }
            else if (Izleyici.Es(sebep.Ad, "services.exe"))
                HizmetYaz(o, Hizmetler(cocuk.Pid), cocuk);
            else if (Izleyici.Es(sebep.Ad, "WmiPrvSE.exe") || Izleyici.Es(sebep.Ad, "scrcons.exe"))
            {
                // Bir program ya da kalıcı bir kayıt işi Windows'a yaptırmış; isteyen, zincirde görünmez.
                o.Tur = "wmi";
                o.Baslik = "Windows yönetim altyapısı";
                var a = Abonelikler().Find(x => x.Value != "" && TamYazim(cocuk.Komut) == TamYazim(x.Value));
                if (a.Key != null) o.Baslik = a.Key;
                if (a.Key != null || Izleyici.Es(sebep.Ad, "scrcons.exe")) o.Uyari.Add("Bu komutu Windows'a yerleştirilmiş kalıcı bir kayıt (WMI aboneliği) çalıştırıyor. Kurum bilgisayarlarında olağandır, evde zararlı yazılımlar da kullanır.");
            }
            else if (sebep.Ust != null && Izleyici.Es(sebep.Ust.Ad, "services.exe") && (kendi = Hizmetler(sebep.Pid)).Count > 0)
                HizmetYaz(o, kendi, sebep);
            else
            {
                o.Baslik = KisaAd(sebep);
                o.Imza = Denetim.Imza(sebep.Yol);
                if (o.Imza == Denetim.Yok && Denetim.SupheliYer(sebep.Yol)) o.Uyari.Add("Pencereyi açan program imzasız ve geçici ya da indirilenler klasöründen çalışıyor.");
                if (sebep.Pid == Process.GetCurrentProcess().Id)
                {
                    o.Baslik = "Deneme penceresi";
                    o.Uyari.Clear();
                }
                else DolayliGorev(o, s, sebep);
            }
        }

        /// Görev > program > siyah pencere: programı başlatan görev kanıtlanabiliyorsa asıl açan odur.
        static void DolayliGorev(Olay o, Surec s, Surec program)
        {
            var ilk = program;
            while (ilk.Ust != null && !Izleyici.Es(ilk.Ust.Ad, "svchost.exe") && !Izleyici.Es(ilk.Ust.Ad, "taskeng.exe")) ilk = ilk.Ust;
            if (ilk.Ust == null || o.SahipTahmin) return;
            if (!Izleyici.Es(ilk.Ust.Ad, "taskeng.exe") && !Hizmetler(ilk.Ust.Pid).Exists(x => Izleyici.Es(x.Key, "Schedule"))) return;
            string kanit, g = GorevAra(ilk, out kanit);
            if (kanit == "" || string.IsNullOrEmpty(g)) return;
            // görev programı saatler önce açtıysa pencere artık görevin değil programın işidir
            if (ilk.Basla == DateTime.MinValue || (s.Basla - ilk.Basla).TotalMinutes > 2) { o.BaslatanGorev = g; return; }
            o.Tur = "gorev";
            o.Kanit = kanit;
            o.GorevYol = g;
            o.Baslik = g.Substring(g.LastIndexOf('\\') + 1);
            o.SebepNo = Sira(s, ilk.Ust);
        }

        static void HizmetYaz(Olay o, List<KeyValuePair<string, string>> h, Surec s)
        {
            o.Dosya = s.Yol;
            o.Tur = "hizmet";
            // aynı program birden çok hizmeti barındırıyorsa hangisi olduğu bilinemez, hepsi yazılır
            h.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            o.Baslik = h.Count == 0 ? KisaAd(s) : string.Join(", ", h.ConvertAll(x => x.Value).GetRange(0, Math.Min(3, h.Count)).ToArray()) + (h.Count > 3 ? "…" : "");
            o.HizmetAd = string.Join(",", h.ConvertAll(x => x.Key).ToArray());
        }

        static int Sira(Surec s, Surec aranan)
        {
            int i = 0;
            for (var u = s; u != null; u = u.Ust, i++) if (u == aranan) return i;
            return -1;
        }

        static string KisaAd(Surec s)
        {
            try
            {
                string ad = (FileVersionInfo.GetVersionInfo(s.Yol).FileDescription ?? "").Trim();
                if (ad != "") return ad;
            }
            catch { }
            return s.Ad;
        }

        /// Kalıcı WMI komutları: ad ve komut. Okumak çoğu bilgisayarda yönetici izni ister; izin yoksa boş döner.
        static List<KeyValuePair<string, string>> AbonelikOku()
        {
            var l = new List<KeyValuePair<string, string>>();
            try
            {
                using (var a = new ManagementObjectSearcher(@"root\subscription", "SELECT Name, CommandLineTemplate, ExecutablePath FROM CommandLineEventConsumer"))
                    foreach (ManagementObject m in a.Get())
                        l.Add(new KeyValuePair<string, string>((string)m["Name"], (string)m["CommandLineTemplate"] ?? (string)m["ExecutablePath"] ?? ""));
            }
            catch (ManagementException) { }
            catch (UnauthorizedAccessException) { }
            catch (Exception e) { Kayit.Hata("wmi aboneliği", e); }
            return l;
        }

        static List<KeyValuePair<string, string>> HizmetOku(int pid)
        {
            var l = new List<KeyValuePair<string, string>>();
            try
            {
                using (var a = new ManagementObjectSearcher("SELECT Name, DisplayName FROM Win32_Service WHERE ProcessId=" + pid))
                    foreach (ManagementObject m in a.Get())
                        l.Add(new KeyValuePair<string, string>((string)m["Name"], (string)m["DisplayName"]));
            }
            catch (Exception e) { Kayit.Hata("hizmet", e); }
            return l;
        }

        /// Saati tutan bir görev ve komutunun ne kadar uyduğu.
        public class GorevAdayi { public string Yol; public double Fark; public bool Tam, Program; }

        /// Kesin sayılan: komutu harfi harfine aynı olan tek görev. Yalnız program adı tutuyorsa tahmindir; hiçbiri tutmuyorsa ad verilmez.
        public static string GorevSec(List<GorevAdayi> l, out bool kesin)
        {
            var uyan = l.FindAll(x => x.Tam);
            kesin = uyan.Count == 1;
            if (uyan.Count == 0) uyan = l.FindAll(x => x.Program);
            uyan.Sort((a, b) => a.Fark.CompareTo(b.Fark));
            return uyan.Count == 0 ? "" : uyan[0].Yol;
        }

        static string Duz(string s) { return Regex.Replace(s.Replace("\"", ""), @"\s+", " ").Trim().ToLowerInvariant(); }

        /// Çalışan komut, kayıttaki program ve parametrelerin aynısı mı?
        public static bool KomutAyni(string calisan, string program, string arg)
        {
            string c = Duz(calisan), b = Duz(Environment.ExpandEnvironmentVariables(program) + " " + Environment.ExpandEnvironmentVariables(arg ?? ""));
            if (b == "" || !c.EndsWith(b, StringComparison.Ordinal)) return false;
            return c.Length == b.Length || c[c.Length - b.Length - 1] == '\\' || c[c.Length - b.Length - 1] == ' ';
        }

        /// Programı tam yoluyla, gerisi olduğu gibi: iki komut baştan sona aynı mı diye bakmak için.
        static string TamYazim(string k)
        {
            var m = Regex.Match(k.Trim(), "^(\"[^\"]+\"|\\S+)(.*)$", RegexOptions.Singleline);
            return Adaylar.Coz(m.Groups[1].Value).ToLowerInvariant() + " " + Environment.ExpandEnvironmentVariables(m.Groups[2].Value).Trim();
        }

        /// Görevi kanıtlayacak kadar sıkı karşılaştırma: aynı program ve harfi harfine aynı parametreler.
        public static bool KomutTam(string calisan, string program, string arg)
        {
            string c = calisan.Trim(), a = Environment.ExpandEnvironmentVariables(arg ?? "").Trim(), p = Adaylar.Coz(program ?? "");
            if (p == "") return false;
            bool toplu = p.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase);
            if (toplu)
            {
                // Windows toplu iş dosyasını şöyle açar: cmd.exe /c ""C:\x.bat" parametre"
                var m = Regex.Match(c, "^(\"[^\"]*\\\\cmd\\.exe\"|(?:\\S*\\\\)?cmd(?:\\.exe)?)\\s+/c\\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
                if (!m.Success || !Izleyici.Es(Adaylar.Coz(m.Groups[1].Value), Path.Combine(Environment.SystemDirectory, "cmd.exe"))) return false;
                c = m.Groups[2].Value.Trim();
                if (c.StartsWith("\"\"") && c.EndsWith("\"")) c = c.Substring(1, c.Length - 2).Trim();
            }
            if (!c.EndsWith(a, StringComparison.Ordinal)) return false;
            string bas = c.Substring(0, c.Length - a.Length);
            if (a != "" && !bas.EndsWith(" ") && !bas.EndsWith("\"")) return false;
            bas = bas.Trim();
            if (bas.Length > 1 && bas[0] == '"' && bas.IndexOf('"', 1) == bas.Length - 1) bas = bas.Substring(1, bas.Length - 2);
            return bas != "" && bas.IndexOf('"') < 0 && Izleyici.Es(Adaylar.Coz(bas), p);
        }

        /// Bu programı başlatan görev. kanit boşsa sonuç yalnız tahmindir.
        static string GorevBul(Surec s, out string kanit)
        {
            lock (Gorev.Kilit)
            {
                kanit = "";
                try
                {
                    dynamic z = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
                    z.Connect();
                    foreach (dynamic r in z.GetRunningTasks(1))
                        try { if ((int)r.EnginePID == s.Pid) { kanit = "numara"; return (string)r.Path; } } catch { } // o sırada bitmiş olabilir
                    string g = Gunluk.GorevBul(s.Pid, s.Basla);
                    if (g != null) { kanit = "gunluk"; return g; }

                    bool kesin;
                    g = GorevSec(YakinGorevler(z, s), out kesin);
                    if (kesin) kanit = "komut";
                    return g;
                }
                catch (Exception e) { Kayit.Hata("görev", e); return ""; }
            }
        }

        static List<GorevAdayi> YakinGorevler(dynamic z, Surec s)
        {
            var l = new List<GorevAdayi>();
            var sira = new Stack<object>();
            sira.Push(z.GetFolder("\\"));
            while (sira.Count > 0)
            {
                dynamic k = sira.Pop();
                try { foreach (dynamic a in k.GetFolders(0)) sira.Push(a); } catch { }
                dynamic gorevler;
                try { gorevler = k.GetTasks(1); } catch { continue; }
                foreach (dynamic g in gorevler)
                    try
                    {
                        double fark = Math.Abs(((DateTime)g.LastRunTime - s.Basla).TotalSeconds);
                        if (fark > 5) continue;
                        var y = new GorevAdayi { Yol = (string)g.Path, Fark = fark };
                        foreach (dynamic e in g.Definition.Actions)
                        {
                            if ((int)e.Type != 0) continue;
                            string yol = Adaylar.Coz((string)e.Path ?? ""), arg = (string)e.Arguments ?? "";
                            if (KomutTam(s.Komut, yol, arg)) y.Tam = true;
                            string ad = yol.Substring(yol.LastIndexOf('\\') + 1);
                            if (ad != "" && (Izleyici.Es(ad, s.Ad) || s.Komut.IndexOf(ad, StringComparison.OrdinalIgnoreCase) >= 0)) y.Program = true;
                        }
                        if (y.Tam || y.Program) l.Add(y);
                    }
                    catch { } // okunamayan görev atlanır
            }
            return l;
        }
    }
}
