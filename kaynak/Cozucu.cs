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
        /// gorev, hizmet, program, kullanici, bilinmiyor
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

        public Olay() { Ne = Komut = Kim = Oneri = Dosya = Tur = Baslik = GorevYol = Imza = BaslangicYer = GorevTahmin = Kanit = HizmetAd = ""; SebepNo = -1; Uyari = new List<string>(); Zincir = new List<string>(); Icinde = new List<string>(); }
        /// Aynı açanı tanımak için; ekrandaki addan ve dilden bağımsızdır.
        [ScriptIgnore] public string Anahtar { get { return Tur + "|" + Kimlik.ToLowerInvariant(); } }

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
                    case "program": return Dosya != "" ? Regex.Replace(Dosya, @"\d+(\.\d+)+", "#") : Baslik;
                    case "kullanici": case "bilinmiyor": return Cozucu.IsAdi(Komut);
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
            while (sebep != null && Araci.Contains(sebep.Ad)) { cocuk = sebep; sebep = sebep.Ust; }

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
                    ? Adaylar.Baslangiclar().Find(x => x.Dosya != "" && (KomutAyni(cocuk.Komut, x.Dosya, x.Arguman) || KomutAyni(cocuk.Komut, x.Komut, ""))) : null;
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
                if (h.Exists(x => Izleyici.Es(x.Key, "Schedule")) || Izleyici.Es(sebep.Ad, "taskeng.exe"))
                {
                    string kanit, g = GorevBul(cocuk, out kanit);
                    o.Tur = "gorev";
                    o.Kanit = kanit;
                    if (kanit != "") o.GorevYol = g; else o.GorevTahmin = g;
                    o.Baslik = g == "" ? "Adı okunamayan görev: " + cocuk.Ad : g.Substring(g.LastIndexOf('\\') + 1);
                    o.Dosya = cocuk.Yol;
                }
                else HizmetYaz(o, h, sebep);
            }
            else if (Izleyici.Es(sebep.Ad, "services.exe"))
                HizmetYaz(o, Hizmetler(cocuk.Pid), cocuk);
            else if (Izleyici.Es(sebep.Ad, "WmiPrvSE.exe"))
            {
                o.Baslik = "Windows yönetim altyapısı";
            }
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
            }
        }

        static void HizmetYaz(Olay o, List<KeyValuePair<string, string>> h, Surec s)
        {
            o.Dosya = s.Yol;
            o.Tur = "hizmet";
            o.Baslik = h.Count == 0 ? KisaAd(s) : h[0].Value;
            o.HizmetAd = h.Count == 0 ? "" : h[0].Key;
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

        static List<KeyValuePair<string, string>> Hizmetler(int pid)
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
                            if (KomutAyni(s.Komut, yol, arg) || KomutAyni(s.Komut, (string)e.Path ?? "", arg)) y.Tam = true;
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
