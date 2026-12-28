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
        public string Parca = ""; // PowerShell betiğinin kimliği; uzun betik birkaç parça yazılır
    }

    /// Geriye dönük arama: hiçbir şey izlemiyorken açılanlar, Windows'ta açık olan kayıtlardan bulunur.
    /// Hiçbir kaydı açmaz ya da değiştirmez, yalnız okur.
    static class Izler
    {
        public const string Acik = "open", Kapali = "off", Yonetici = "admin", Yok = "missing", Yavas = "slow";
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
                bool var1 = false;
                if (!Gunluk.Tara(Gunluk1(kaynak), "*[System[" + Olaylar(kaynak) + "]]", 5, e => { var1 = true; return false; })) return Yavas;
                if (var1) return Acik;
                if (kaynak != "task") return Kapali;
                using (var a = new EventLogConfiguration(Gunluk.Ad)) return a.IsEnabled ? Acik : Kapali;
            }
            catch (EventLogNotFoundException) { return Yok; }
            catch (UnauthorizedAccessException) { return Yonetici; }
            catch (EventLogException) { return Yok; }
        }

        /// Yeniden eskiye. Yalnız konsol programları; hepsi istenirse ötekiler de. Süresi yetmeyen kaynağın adı yarim listesine yazılır.
        public static List<Iz> Bul(IEnumerable<string> kaynaklar, TimeSpan sure, bool hepsi, List<string> yarim)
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
                string sorgu = "*[System[" + Olaylar(k) + " and TimeCreated[timediff(@SystemTime) <= " + (long)sure.TotalMilliseconds + "]]]";
                if (!Gunluk.Tara(Gunluk1(k), sorgu, 30, e => { var i = Coz(k, e.ToXml()); if (i != null) gelen.Add(i); return gelen.Count < EnCok; }) || gelen.Count >= EnCok) yarim.Add(k);
                if (k == "powershell") gelen = Parcala(gelen);
                l.AddRange(gelen);
            }
            var bak = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            Func<string, bool> konsol = y => { bool v; if (!bak.TryGetValue(y, out v)) bak[y] = v = Adaylar.KonsolMu(y); return v; };
            return Birlestir(l.Where(x => x.Kaynak == "powershell" || hepsi || (!x.Program.EndsWith("\\conhost.exe", StringComparison.OrdinalIgnoreCase) && konsol(x.Program))).ToList());
        }

        /// Bir betiğin parçalarından ilki kalır; aynı pencerede çalışan ayrı betikler ayrı satırdır.
        public static List<Iz> Parcala(List<Iz> gelen) { return gelen.GroupBy(x => x.Pid + "|" + (x.Parca != "" ? x.Parca : x.Komut)).Select(g => g.OrderBy(x => x.Zaman).First()).OrderByDescending(x => x.Zaman).ToList(); }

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
                    i.Parca = al("ScriptBlockId");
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
