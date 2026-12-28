using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace Wymcmd
{
    /// Windows'un kendi kayıtlarında kalmış bir program başlatma.
    class Iz
    {
        public DateTime Zaman;
        public string Kaynak = "", Program = "", Komut = "", UstAd = "", UstKomut = "", Gorev = "", Kullanici = "";
        public int Pid, UstPid;
        public int? Kod;
    }

    /// Geriye dönük arama: hiçbir şey izlemiyorken açılanlar, Windows'ta açık olan kayıtlardan bulunur.
    /// Hiçbir kaydı açmaz ya da değiştirmez, yalnız okur.
    static class Izler
    {
        public const string Acik = "open", Kapali = "off", Yonetici = "admin", Yok = "missing";
        public static readonly string[] Kaynaklar = { "task", "security", "sysmon", "powershell" };
        const int EnCok = 50000;

        static string Gunluk1(string kaynak)
        {
            switch (kaynak)
            {
                case "task": return Gunluk.Ad;
                case "security": return "Security";
                case "sysmon": return "Microsoft-Windows-Sysmon/Operational";
                default: return "Microsoft-Windows-PowerShell/Operational";
            }
        }
        static string Olaylar(string kaynak) { return kaynak == "security" ? "EventID=4688" : kaynak == "sysmon" ? "EventID=1" : kaynak == "task" ? "EventID=129" : "EventID=4104"; }

        /// Kaynak şu an okunabiliyor mu ve içinde işe yarar kayıt var mı?
        public static string Durum(string kaynak)
        {
            try
            {
                using (var r = new EventLogReader(new EventLogQuery(Gunluk1(kaynak), PathType.LogName, "*[System[" + Olaylar(kaynak) + "]]") { ReverseDirection = true }))
                using (var e = r.ReadEvent())
                {
                    if (e != null) return Acik;
                    if (kaynak != "task") return Kapali;
                    using (var a = new EventLogConfiguration(Gunluk.Ad)) return a.IsEnabled ? Acik : Kapali;
                }
            }
            catch (EventLogNotFoundException) { return Yok; }
            catch (UnauthorizedAccessException) { return Yonetici; }
            catch (EventLogException) { return Yok; }
        }

        /// Yeniden eskiye. Yalnız konsol programları; hepsi istenirse ötekiler de.
        public static List<Iz> Bul(IEnumerable<string> kaynaklar, TimeSpan sure, bool hepsi)
        {
            var l = new List<Iz>();
            foreach (var k in kaynaklar)
            {
                if (k == "task")
                {
                    foreach (var b in Gunluk.Oku(sure, true)) l.Add(new Iz { Zaman = b.Zaman, Kaynak = k, Program = Adaylar.Coz(b.Program), Pid = b.Pid, Gorev = b.Gorev, Kod = b.Kod });
                    continue;
                }
                var gelen = new List<Iz>();
                var saat = Stopwatch.StartNew();
                string sorgu = "*[System[" + Olaylar(k) + " and TimeCreated[timediff(@SystemTime) <= " + (long)sure.TotalMilliseconds + "]]]";
                using (var r = new EventLogReader(new EventLogQuery(Gunluk1(k), PathType.LogName, sorgu) { ReverseDirection = true }))
                    for (var e = r.ReadEvent(); e != null && saat.Elapsed.TotalSeconds < 30 && gelen.Count < EnCok; e = r.ReadEvent())
                        using (e) { var i = Coz(k, e.ToXml()); if (i != null) gelen.Add(i); }
                // PowerShell her parçayı ayrı yazar; aynı çalışmanın yalnız ilk parçası kalır
                if (k == "powershell") gelen = gelen.GroupBy(x => x.Pid + "|" + x.Zaman.Date.Ticks).Select(g => g.Last()).ToList();
                l.AddRange(gelen);
            }
            var bak = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            Func<string, bool> konsol = y => { bool v; if (!bak.TryGetValue(y, out v)) bak[y] = v = Adaylar.KonsolMu(y); return v; };
            return Birlestir(l.Where(x => x.Kaynak == "powershell" || hepsi || (!x.Program.EndsWith("\\conhost.exe", StringComparison.OrdinalIgnoreCase) && konsol(x.Program))).ToList());
        }

        /// Olayın alanlarını adıyla okur; sürümden sürüme sıraları değişir.
        public static Iz Coz(string kaynak, string xml)
        {
            var kok = XElement.Parse(xml);
            XNamespace n = kok.Name.Namespace;
            var sis = kok.Element(n + "System");
            var veri = new Dictionary<string, string>();
            var ed = kok.Element(n + "EventData");
            if (sis == null || ed == null) return null;
            foreach (var d in ed.Elements(n + "Data")) { var ad = d.Attribute("Name"); if (ad != null) veri[ad.Value] = d.Value; }
            Func<string, string> al = ad => { string v; return veri.TryGetValue(ad, out v) && v != "-" ? v : ""; };
            var i = new Iz { Kaynak = kaynak, Zaman = DateTime.Parse(sis.Element(n + "TimeCreated").Attribute("SystemTime").Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal).ToLocalTime() };
            switch (kaynak)
            {
                case "security":
                    i.Program = al("NewProcessName"); i.Komut = al("CommandLine"); i.UstAd = al("ParentProcessName");
                    i.Pid = Sayi(al("NewProcessId")); i.UstPid = Sayi(al("ProcessId"));
                    i.Kullanici = al("TargetUserName") != "" ? al("TargetUserName") : al("SubjectUserName");
                    break;
                case "sysmon":
                    i.Program = al("Image"); i.Komut = al("CommandLine"); i.UstAd = al("ParentImage"); i.UstKomut = al("ParentCommandLine");
                    i.Pid = Sayi(al("ProcessId")); i.UstPid = Sayi(al("ParentProcessId")); i.Kullanici = al("User");
                    break;
                default:
                    var c = sis.Element(n + "Execution");
                    i.Pid = c == null || c.Attribute("ProcessID") == null ? 0 : Sayi(c.Attribute("ProcessID").Value);
                    i.Program = "powershell";
                    i.Komut = al("Path") != "" ? al("Path") : Tek(al("ScriptBlockText"));
                    break;
            }
            return i;
        }

        static string Tek(string s) { s = string.Join(" ", s.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)); return s.Length > 300 ? s.Substring(0, 299) + "…" : s; }

        static int Sayi(string s)
        {
            long v;
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return long.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) ? unchecked((int)v) : 0;
            return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? unchecked((int)v) : 0;
        }

        /// Aynı başlatmayı iki kaynak da yazmışsa tek satır olur; eksik alanlar ötekinden tamamlanır.
        public static List<Iz> Birlestir(List<Iz> l)
        {
            var sonuc = new List<Iz>();
            foreach (var g in l.GroupBy(x => x.Pid))
            {
                Iz a = null;
                foreach (var x in g.OrderBy(y => y.Zaman))
                {
                    if (a != null && x.Pid != 0 && x.Kaynak != a.Kaynak && !a.Kaynak.Split('+').Contains(x.Kaynak) && (x.Zaman - a.Zaman).TotalSeconds < 3)
                    {
                        a.Kaynak += "+" + x.Kaynak;
                        if (a.Program == "" || a.Program == "powershell") a.Program = x.Program;
                        if (a.Komut == "") a.Komut = x.Komut;
                        if (a.UstAd == "") a.UstAd = x.UstAd;
                        if (a.UstKomut == "") a.UstKomut = x.UstKomut;
                        if (a.Gorev == "") a.Gorev = x.Gorev;
                        if (a.Kullanici == "") a.Kullanici = x.Kullanici;
                        if (a.UstPid == 0) a.UstPid = x.UstPid;
                        if (a.Kod == null) a.Kod = x.Kod;
                    }
                    else sonuc.Add(a = x);
                }
            }
            return sonuc.OrderByDescending(x => x.Zaman).ToList();
        }
    }
}
