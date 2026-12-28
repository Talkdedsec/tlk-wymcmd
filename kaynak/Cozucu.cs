using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text;
using System.Web.Script.Serialization;

namespace Wymcmd
{
    /// Ekrana gelen bir siyah pencere.
    class Olay
    {
        [ScriptIgnore] public Surec Surec;
        [ScriptIgnore] public IntPtr Pencere;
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

        public Olay() { Ne = Komut = Kim = Oneri = Dosya = Tur = Baslik = GorevYol = Imza = BaslangicYer = ""; SebepNo = -1; Uyari = new List<string>(); Zincir = new List<string>(); Icinde = new List<string>(); }
        public string Anahtar { get { return Tur + "|" + Baslik; } }

        public string SureYazi
        {
            get
            {
                if (Sure == null) return Surec != null ? "açık" : "?";
                if (Sure < 60) return Sure.Value.ToString("0.0") + " sn";
                return Sure < 3600 ? (int)(Sure / 60) + " dk" : (int)(Sure / 3600) + " sa " + (int)(Sure / 60 % 60) + " dk";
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

        public static void Coz(Olay o)
        {
            var s = o.Surec;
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
                o.Kim = cocuk != s ? cocuk.Ad + " (onu açan program kapanmış)" : "Bilinmiyor (açan program hemen kapanmış)";
                o.Oneri = "Açan program, wymcmd onu göremeden kapanmış. Aynı pencere tekrar gelirse komuta bak.";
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
                    ? Adaylar.Baslangiclar().Find(x => x.Dosya != "" && (Izleyici.Es(x.Dosya, cocuk.Yol) ? Izleyici.Es(x.Komut.Replace("\"", ""), cocuk.Komut.Replace("\"", "")) : cocuk.Komut.IndexOf(x.Dosya, StringComparison.OrdinalIgnoreCase) >= 0)) : null;
                if (b != null)
                {
                    o.Tur = "baslangic";
                    o.Baslik = b.Baslik;
                    o.BaslangicYer = b.BaslangicYer;
                    o.Dosya = b.Dosya;
                    o.Kim = "Başlangıç programı: " + b.Baslik;
                    return;
                }
                o.Baslik = "Sen ya da başlangıç programı";
                o.Kim = "Sen ya da başlangıç programı (Windows masaüstü)";
                o.Oneri = "Simge, Başlat menüsü veya klasörden açılmış. Sen açmadıysan: Görev Yöneticisi > Başlangıç uygulamaları.";
            }
            else if (Izleyici.Es(sebep.Ad, "svchost.exe") || Izleyici.Es(sebep.Ad, "taskeng.exe"))
            {
                var h = Hizmetler(sebep.Pid);
                if (h.Exists(x => Izleyici.Es(x.Key, "Schedule")) || Izleyici.Es(sebep.Ad, "taskeng.exe"))
                {
                    bool kesin;
                    string g = GorevBul(cocuk, out kesin);
                    o.Tur = "gorev";
                    o.GorevYol = g != null && kesin ? g : "";
                    o.Baslik = g == null ? "Adı okunamayan görev: " + cocuk.Ad : g.Substring(g.LastIndexOf('\\') + 1);
                    o.Dosya = cocuk.Yol;
                    o.Kim = g == null ? "Zamanlanmış görev (adı okunamadı)" : "Zamanlanmış görev: " + g + (kesin ? "" : " (büyük ihtimalle)");
                    o.Oneri = o.GorevYol != "" ? "Bu pencereyi istemiyorsan görevi buradan kapatabilirsin."
                        : g != null ? "Görevden tam emin olunamadı. Görev Zamanlayıcı'da " + g + " görevine bak."
                        : "Görev Zamanlayıcı'da bu komutu çalıştıran görevi arayabilirsin.";
                }
                else HizmetYaz(o, h, sebep);
            }
            else if (Izleyici.Es(sebep.Ad, "services.exe"))
                HizmetYaz(o, Hizmetler(cocuk.Pid), cocuk);
            else if (Izleyici.Es(sebep.Ad, "WmiPrvSE.exe"))
            {
                o.Baslik = "Windows yönetim altyapısı";
                o.Kim = "Windows yönetim altyapısı (WMI)";
                o.Oneri = "Bir program bunu Windows üzerinden dolaylı açtırmış; asıl program görünmüyor.";
            }
            else
            {
                var h = Hizmetler(sebep.Pid);
                o.Kim = Tanit(sebep) + (h.Count > 0 ? " (hizmet: " + h[0].Value + ")" : "");
                o.Baslik = KisaAd(sebep);
                o.Imza = Denetim.Imza(sebep.Yol);
                if (o.Imza == Denetim.Yok && Denetim.SupheliYer(sebep.Yol)) o.Uyari.Add("Pencereyi açan program imzasız ve geçici ya da indirilenler klasöründen çalışıyor.");
                o.Oneri = "Pencereyi bu program açıyor. Ayarlarına bak, güncelle ya da kullanmıyorsan kaldır.";
                if (sebep.Pid == Process.GetCurrentProcess().Id)
                {
                    o.Baslik = "Deneme penceresi";
                    o.Oneri = "Bu pencereyi sen denedin. Yakalama çalışıyor.";
                    o.Uyari.Clear();
                }
            }
        }

        static void HizmetYaz(Olay o, List<KeyValuePair<string, string>> h, Surec s)
        {
            o.Dosya = s.Yol;
            o.Tur = "hizmet";
            o.Baslik = h.Count == 0 ? KisaAd(s) : h[0].Value;
            o.Kim = "Windows hizmeti: " + (h.Count == 0 ? Tanit(s) : h[0].Value + (h.Count > 1 ? " (+" + (h.Count - 1) + ")" : ""));
            o.Oneri = "Hizmetler ekranında (services.msc) bu adla bulabilirsin.";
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

        static string Tanit(Surec s)
        {
            try
            {
                var b = FileVersionInfo.GetVersionInfo(s.Yol);
                string ad = (b.FileDescription ?? "").Trim(), firma = (b.CompanyName ?? "").Trim();
                if (ad != "" && !Izleyici.Es(ad, s.Ad)) return ad + " (" + s.Ad + (firma != "" ? ", " + firma : "") + ")";
                if (firma != "") return s.Ad + " (" + firma + ")";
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

        /// Çalışma saati ve dosya adı tutan zamanlanmış görevi arar.
        static string GorevBul(Surec s, out bool kesin) { lock (Gorev.Kilit) return GorevAra(s, out kesin); }

        static string GorevAra(Surec s, out bool kesin)
        {
            kesin = false;
            string tahmin = null;
            double enYakin = 3;
            int enIyi = 0;
            try
            {
                dynamic z = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
                z.Connect();
                var sira = new Stack<object>();
                sira.Push(z.GetFolder("\\"));
                while (sira.Count > 0)
                {
                    dynamic k = sira.Pop();
                    try { foreach (dynamic a in k.GetFolders(0)) sira.Push(a); } catch { }
                    try
                    {
                        foreach (dynamic g in k.GetTasks(1))
                        {
                            try
                            {
                                double fark = Math.Abs(((DateTime)g.LastRunTime - s.Basla).TotalSeconds);
                                if (fark > 5) continue;
                                int skor = 0; // 1: aynı program ya da betik, 2: parametreleri de aynı
                                foreach (dynamic e in g.Definition.Actions)
                                {
                                    if ((int)e.Type != 0) continue;
                                    string d = Environment.ExpandEnvironmentVariables((string)e.Path ?? "").Trim('"', ' ');
                                    d = d.Substring(d.LastIndexOf('\\') + 1);
                                    if (d == "" || !(Izleyici.Es(d, s.Ad) || Izleyici.Es(d + ".exe", s.Ad) || s.Komut.IndexOf(d, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                                    string arg = ((string)e.Arguments ?? "").Trim();
                                    skor = Math.Max(skor, arg != "" && s.Komut.IndexOf(arg, StringComparison.OrdinalIgnoreCase) >= 0 ? 2 : 1);
                                }
                                if (skor > enIyi || (skor == enIyi && fark < enYakin))
                                { tahmin = (string)g.Path; enYakin = fark; enIyi = skor; kesin = skor > 0; }
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            }
            catch (Exception e) { Kayit.Hata("görev", e); }
            return tahmin;
        }
    }

    /// Kayıtlar programın yanındaki "kayitlar" klasöründe, her satır bir pencere.
    static class Kayit
    {
        static readonly object kilit = new object();
        public static readonly string Klasor = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "kayitlar");
        static readonly string Dosya = Path.Combine(Klasor, "pencereler.jsonl");
        const int EnCok = 2000;

        public static void Yaz(Olay o)
        {
            lock (kilit)
            {
                if (o.Yazildi) return;
                o.Yazildi = true;
                Ekle(Dosya, new JavaScriptSerializer().Serialize(o));
            }
        }

        /// Nöbetçi için: pencere açılınca bir, kapanınca bir satır (bilgisayar aniden kapansa da ilki kalır).
        public static void Satir(Olay o) { lock (kilit) Ekle(Dosya, new JavaScriptSerializer().Serialize(o)); }

        /// Dosya çok uzadıysa en yeni 2000 satırı bırakır.
        public static string[] Kirp()
        {
            lock (kilit)
            {
                if (!File.Exists(Dosya)) return new string[0];
                var satirlar = File.ReadAllLines(Dosya, Encoding.UTF8);
                if (satirlar.Length <= EnCok) return satirlar;
                var kalan = new string[EnCok];
                Array.Copy(satirlar, satirlar.Length - EnCok, kalan, 0, EnCok);
                File.WriteAllLines(Dosya, kalan, new UTF8Encoding(false));
                return kalan;
            }
        }

        public static List<Olay> Oku()
        {
            var satirlar = new string[0];
            try { satirlar = Kirp(); } catch (Exception e) { Hata("okuma", e); }
            return Coz(satirlar);
        }

        /// Nöbetçinin biriktirdiklerini alır ve onun dosyasını boşaltır. Dosya o an kullanılıyorsa boş döner, sonra yine denenir.
        public static List<Olay> NobetcidenAl(string klasor)
        {
            string asil = Path.Combine(klasor, "pencereler.jsonl"), alinan = Path.Combine(klasor, "alinan.jsonl");
            try
            {
                if (!File.Exists(alinan)) { if (!File.Exists(asil)) return new List<Olay>(); File.Move(asil, alinan); }
                return Coz(File.ReadAllLines(alinan, Encoding.UTF8));
            }
            catch (IOException) { return new List<Olay>(); }
            catch (Exception e) { Hata("nöbetçi kaydı", e); return new List<Olay>(); }
        }

        static List<Olay> Coz(string[] satirlar)
        {
            var l = new List<Olay>();
            {
                try
                {
                    var c = new JavaScriptSerializer();
                    for (int i = 0; i < satirlar.Length; i++)
                        try { var o = c.Deserialize<Olay>(satirlar[i]); o.Zaman = o.Zaman.ToLocalTime(); o.Yazildi = true;
                            if (o.Baslik == "") { o.Tur = o.Kim.StartsWith("Zamanlanmış görev") ? "gorev" : o.Kim.StartsWith("Windows hizmeti") ? "hizmet" : o.Kim.StartsWith("Sen ") ? "kullanici" : o.Kim.StartsWith("Bilinmiyor") ? "bilinmiyor" : "program"; o.Baslik = o.Kim; }
                            l.Add(o); }
                        catch { }
                }
                catch (Exception e) { Hata("okuma", e); }
            }
            return l;
        }

        public static void Sil() { lock (kilit) { try { File.Delete(Dosya); } catch (Exception e) { Hata("silme", e); } } }

        public static void Hata(string yer, Exception e)
        {
            lock (kilit) Ekle(Path.Combine(Klasor, "hata.txt"), DateTime.Now + " " + yer + ": " + e);
        }

        static void Ekle(string dosya, string satir)
        {
            try
            {
                Directory.CreateDirectory(Klasor);
                if (dosya != Dosya && File.Exists(dosya) && new FileInfo(dosya).Length > 1000000) File.Delete(dosya);
                File.AppendAllText(dosya, satir + Environment.NewLine, new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
