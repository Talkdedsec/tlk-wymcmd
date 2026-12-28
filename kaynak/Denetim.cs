using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Wymcmd
{
    /// Bakmaya değer işaretler. Virüs taraması değildir.
    static class Denetim
    {
        public const string Yok = "Yok";
        static readonly Dictionary<string, string> onbellek = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static List<string> Komut(string k)
        {
            var l = new List<string>();
            string acik = Acilmis(k);
            if (acik != "") { l.Add("Komutun içeriği okunmasın diye şifrelenmiş gibi yazılmış."); k += " " + acik; } // gizlenen kısım da denetlenir
            if (Var(k, @"downloadstring|downloadfile|invoke-webrequest|\biwr\b|start-bitstransfer|certutil.*-urlcache|mshta(\.exe)?""?\s+""?https?:|\bcurl(\.exe)?\b.*https?:")) l.Add("Komut internetten bir şey indiriyor.");
            if (Var(k, @"\\(AppData\\Local\\Temp|Windows\\Temp|Users\\Public)\\|%temp%")) l.Add("Geçici ya da herkese açık klasördeki bir dosyayı kullanıyor.");
            return l;
        }

        /// "-EncodedCommand" ile gizlenmiş PowerShell komutunun okunur hâli; gizlenmemişse boş.
        public static string Acilmis(string k)
        {
            var m = Regex.Match(k, @"(?:powershell|pwsh).*?\s[-/]e(?:c|n[a-z]*)?\s+[""']?([A-Za-z0-9+/=]{16,})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
            if (!m.Success) return "";
            try { return System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(m.Groups[1].Value)).Trim('\0', ' ', '\r', '\n'); }
            catch (FormatException) { return ""; }
        }

        public static bool SupheliYer(string yol) { return Var(yol, @"\\(Temp|Downloads|Users\\Public)\\"); }

        static bool Var(string k, string desen) { return Regex.IsMatch(k, desen, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }

        public static string Imza(string yol)
        {
            if (string.IsNullOrEmpty(yol) || !File.Exists(yol)) return "";
            string s, no = yol + "|" + File.GetLastWriteTimeUtc(yol).Ticks + "|" + new FileInfo(yol).Length; // dosya değişirse yeniden bakılır
            lock (onbellek) if (onbellek.TryGetValue(no, out s)) return s;
            uint sonuc = Dogrula(yol);
            if (sonuc == 0) { s = "Geçerli"; try { s = Yayinci(X509Certificate.CreateFromSignedFile(yol).Subject) + " (geçerli)"; } catch { } }
            else if (sonuc == 0x800B0100)
            {
                // Windows'un kendi dosyalarının imzası dosyada değil, ayrı bir katalogda durur
                string kat = Katalog(yol);
                if (kat == null || Dogrula(kat) != 0) s = Yok;
                else { s = "Geçerli"; try { s = Yayinci(X509Certificate.CreateFromSignedFile(kat).Subject) + " (geçerli)"; } catch { } }
            }
            else s = "Doğrulanamadı";
            lock (onbellek) onbellek[no] = s;
            return s;
        }

        /// Dosyanın SHA-256 özeti; okunamıyorsa boş.
        public static string Ozet(string yol)
        {
            if (string.IsNullOrEmpty(yol)) return "";
            try { using (var s = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); }
            catch (Exception) { return ""; }
        }

        static string Yayinci(string konu)
        {
            var m = Regex.Match(konu, "CN=(\"([^\"]+)\"|[^,]+)");
            return m.Success ? m.Groups[1].Value.Trim('"') : konu;
        }

        static uint Dogrula(string yol)
        {
            var d = new WTFile { boy = (uint)Marshal.SizeOf(typeof(WTFile)), yol = yol };
            IntPtr pd = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WTFile)));
            Marshal.StructureToPtr(d, pd, false);
            try
            {
                var v = new WTData { boy = (uint)Marshal.SizeOf(typeof(WTData)), ekran = 2, secim = 1, dosya = pd, durum = 1, bayrak = 0x1000 };
                var eylem = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                uint r = WinVerifyTrust(new IntPtr(-1), ref eylem, ref v);
                v.durum = 2;
                WinVerifyTrust(new IntPtr(-1), ref eylem, ref v);
                return r;
            }
            finally { Marshal.DestroyStructure(pd, typeof(WTFile)); Marshal.FreeHGlobal(pd); }
        }

        /// Dosyanın özetini taşıyan Windows kataloğu; yoksa null.
        static string Katalog(string yol)
        {
            IntPtr y;
            if (!CryptCATAdminAcquireContext2(out y, IntPtr.Zero, "SHA256", IntPtr.Zero, 0)) return null;
            try
            {
                using (var f = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    uint n = 0;
                    CryptCATAdminCalcHashFromFileHandle2(y, f.SafeFileHandle, ref n, null, 0);
                    if (n == 0) return null;
                    var ozet = new byte[n];
                    if (!CryptCATAdminCalcHashFromFileHandle2(y, f.SafeFileHandle, ref n, ozet, 0)) return null;
                    IntPtr k = CryptCATAdminEnumCatalogFromHash(y, ozet, n, 0, IntPtr.Zero);
                    if (k == IntPtr.Zero) return null;
                    try
                    {
                        var b = new KatalogBilgi { boy = (uint)Marshal.SizeOf(typeof(KatalogBilgi)) };
                        return CryptCATCatalogInfoFromContext(k, ref b, 0) ? b.dosya : null;
                    }
                    finally { CryptCATAdminReleaseCatalogContext(y, k, 0); }
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            finally { CryptCATAdminReleaseContext(y, 0); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct KatalogBilgi { public uint boy; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string dosya; }
        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)] static extern bool CryptCATAdminAcquireContext2(out IntPtr y, IntPtr alt, string ozet, IntPtr ilke, uint b);
        [DllImport("wintrust.dll")] static extern bool CryptCATAdminCalcHashFromFileHandle2(IntPtr y, Microsoft.Win32.SafeHandles.SafeFileHandle f, ref uint n, byte[] ozet, uint b);
        [DllImport("wintrust.dll")] static extern IntPtr CryptCATAdminEnumCatalogFromHash(IntPtr y, byte[] ozet, uint n, uint b, IntPtr onceki);
        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)] static extern bool CryptCATCatalogInfoFromContext(IntPtr k, ref KatalogBilgi b, uint x);
        [DllImport("wintrust.dll")] static extern bool CryptCATAdminReleaseCatalogContext(IntPtr y, IntPtr k, uint b);
        [DllImport("wintrust.dll")] static extern bool CryptCATAdminReleaseContext(IntPtr y, uint b);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WTFile { public uint boy; [MarshalAs(UnmanagedType.LPWStr)] public string yol; public IntPtr h, tur; }
        [StructLayout(LayoutKind.Sequential)]
        struct WTData
        {
            public uint boy; public IntPtr a, b; public uint ekran, iptal, secim; public IntPtr dosya; public uint durum;
            public IntPtr h, url; public uint bayrak, baglam; public IntPtr imza;
        }
        [DllImport("wintrust.dll")] static extern uint WinVerifyTrust(IntPtr h, ref Guid g, ref WTData d);
    }

    class GorevHali { public bool Acik, Penceresiz, Uygun; }

    /// Zamanlanmış görevi açar, kapatır, penceresiz çalışacak hâle getirir.
    static class Gorev
    {
        /// Zamanlayıcı nesneleri aynı anda iki koldan okununca hata veriyor; bütün erişim bu kilitten geçer.
        public static readonly object Kilit = new object();

        static dynamic Klasor(string yol)
        {
            dynamic z = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            z.Connect();
            int i = yol.LastIndexOf('\\');
            return z.GetFolder(i <= 0 ? "\\" : yol.Substring(0, i));
        }

        static dynamic Al(string yol) { return Klasor(yol).GetTask(yol.Substring(yol.LastIndexOf('\\') + 1)); }

        public static bool PenceresizMi(string yol, string arg)
        {
            return (yol ?? "").Trim('"', ' ').EndsWith("conhost.exe", StringComparison.OrdinalIgnoreCase) && (arg ?? "").TrimStart().StartsWith("--headless", StringComparison.OrdinalIgnoreCase);
        }

        /// Programı penceresiz çalıştıran hâle getirir.
        public static void Sar(ref string yol, ref string arg)
        {
            arg = "--headless \"" + yol.Trim('"', ' ') + "\"" + (string.IsNullOrEmpty(arg) ? "" : " " + arg);
            yol = @"%SystemRoot%\System32\conhost.exe";
        }

        /// Sar'ın tersi. Eski hâl yedek dosyasından değil görevin kendisinden çıkarılır: yedeği başka bir program değiştirmiş olabilir.
        public static bool Soy(ref string yol, ref string arg)
        {
            if (!PenceresizMi(yol, arg)) return false;
            var m = Regex.Match(arg, "^\\s*--headless\\s+(?:\"([^\"]+)\"|([^\\s\"-][^\\s\"]*))(?:\\s+(.*))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
            if (!m.Success) return false;
            yol = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            arg = m.Groups[3].Value;
            return true;
        }

        /// null: görev yok ya da okunamıyor
        public static GorevHali Hal(string yol) { lock (Kilit) return Oku(yol); }

        static GorevHali Oku(string yol)
        {
            try
            {
                dynamic g = Al(yol), d = g.Definition;
                var h = new GorevHali { Acik = (bool)g.Enabled };
                int giris = (int)d.Principal.LogonType;
                foreach (dynamic e in d.Actions)
                {
                    if ((int)e.Type != 0) continue;
                    if (PenceresizMi((string)e.Path, (string)e.Arguments)) h.Penceresiz = true;
                    else if ((giris == 3 || giris == 4) && Adaylar.KonsolMu(Adaylar.Coz((string)e.Path ?? ""))) h.Uygun = true;
                }
                return h;
            }
            catch (FileNotFoundException) { return null; }
            catch (Exception e) { Kayit.Hata("görev okuma " + yol, e); return null; }
        }

        static bool Oldu(string is1, string yol)
        {
            var h = Hal(yol);
            if (h == null) return false;
            switch (is1)
            {
                case "ac": return h.Acik;
                case "kapat": return !h.Acik;
                case "gizle": return h.Penceresiz && !h.Uygun;
                default: return !h.Penceresiz;
            }
        }

        /// is1: ac, kapat, gizle, goster. Yetki yetmezse Windows'un yönetici onayı çıkar.
        public static bool Uygula(string is1, string yol)
        {
            try { Yap(is1, yol); }
            catch (Exception)
            {
                if (Hal(yol) == null || yol.IndexOf('"') >= 0) return false;
                bool acKapat = is1 == "ac" || is1 == "kapat";
                try
                {
                    var b = new ProcessStartInfo(
                        acKapat ? Path.Combine(Environment.SystemDirectory, "schtasks.exe") : System.Reflection.Assembly.GetExecutingAssembly().Location,
                        acKapat ? "/change /tn \"" + yol + "\" " + (is1 == "ac" ? "/enable" : "/disable") : "--gorev " + is1 + " \"" + yol + "\"")
                    { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                    using (var s = Process.Start(b)) s.WaitForExit(60000);
                }
                catch (Win32Exception) { return false; } // onay verilmedi
            }
            return Oldu(is1, yol);
        }

        /// Yalnız kullanıcının elinde bir kopya bulunsun diye; program bu dosyayı geri okumaz.
        static void Yedekle(string yol, string xml)
        {
            if (!Kayit.Yazma) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Yedek(yol)));
                if (!File.Exists(Yedek(yol))) File.WriteAllText(Yedek(yol), xml, System.Text.Encoding.Unicode);
            }
            catch (Exception e) { Kayit.Hata("yedek", e); }
        }

        static string Yedek(string yol) { return Path.Combine(Kayit.Klasor, "yedek", yol.Trim('\\').Replace('\\', '~') + ".xml"); }

        const string Isaret = "[wymcmd-asil-yol]";

        public static void Yap(string is1, string yol) { lock (Kilit) Degistir(is1, yol); }

        static void Degistir(string is1, string yol)
        {
            dynamic g = Al(yol);
            if (is1 == "ac" || is1 == "kapat") { g.Enabled = is1 == "ac"; return; }
            dynamic d = g.Definition;
            if (is1 == "gizle")
            {
                Yedekle(yol, (string)g.Xml);
                string asillar = "";
                int i = 0;
                foreach (dynamic e in d.Actions)
                {
                    i++;
                    if ((int)e.Type != 0 || PenceresizMi((string)e.Path, (string)e.Arguments)) continue;
                    string asil = Adaylar.Coz((string)e.Path ?? ""), arg = (string)e.Arguments ?? "";
                    if (!Adaylar.KonsolMu(asil)) continue;
                    if (asil != (string)e.Path) asillar += "\n" + i + "|" + (string)e.Path;
                    Sar(ref asil, ref arg);
                    e.Path = asil;
                    e.Arguments = arg;
                }
                // "%SystemRoot%\\x.exe" gibi kısa yazım geri alınca aynen dönsün diye görevin kendi içinde saklanır
                if (asillar != "") d.Data = (string)d.Data + Isaret + asillar;
            }
            else
            {
                string veri = (string)d.Data ?? "";
                var asil = new Dictionary<int, string>();
                int yer = veri.LastIndexOf(Isaret, StringComparison.Ordinal);
                if (yer >= 0)
                {
                    foreach (var x in veri.Substring(yer).Split('\n'))
                    {
                        int no, b = x.IndexOf('|');
                        if (b > 0 && int.TryParse(x.Substring(0, b), out no)) asil[no] = x.Substring(b + 1).TrimEnd('\r');
                    }
                    d.Data = veri.Substring(0, yer); // görevin kendi verisi kalır
                }
                int i = 0;
                foreach (dynamic e in d.Actions)
                {
                    i++;
                    if ((int)e.Type != 0) continue;
                    string p = (string)e.Path ?? "", arg = (string)e.Arguments ?? "";
                    if (!Soy(ref p, ref arg)) continue;
                    string a;
                    // saklanan yazım yalnız aynı dosyayı gösteriyorsa kullanılır
                    e.Path = asil.TryGetValue(i, out a) && Izleyici.Es(Adaylar.Coz(a), p) ? a : p;
                    e.Arguments = arg;
                }
            }
            Klasor(yol).RegisterTaskDefinition(yol.Substring(yol.LastIndexOf('\\') + 1), d, 4, null, null, (int)d.Principal.LogonType);
        }
    }

    /// Uygulanan bir çözümün işe yarayıp yaramadığını izler. Yalnız wymcmd açıkken geçen süre sayılır.
    class Takip
    {
        public string Anahtar { get; set; }
        public string Ne { get; set; }
        public DateTime Zaman { get; set; }
        public double IzlenenDk { get; set; }
        /// Çözümden önce kaç dakikada bir geliyordu (0: düzensiz)
        public double Duzen { get; set; }
        public bool Bildirildi { get; set; }

        public double GerekenDk { get { return Duzen > 0 ? Math.Max(10, Duzen * 3) : 3 * 24 * 60; } }
        public bool Yetti { get { return IzlenenDk >= GerekenDk; } }
    }
    class Ayar
    {
        public bool Bildirim { get; set; }
        /// "tr", "en" ya da boş (Windows'un dili)
        public string Dil { get; set; }
        public int Surum { get; set; }
        public bool TamEkrandaSus { get; set; }
        public bool ArkaPlanSoylendi { get; set; }
        public List<string> Susturulan { get; set; }
        public List<string> Kucultulen { get; set; }
        /// Teknik ayrıntılar ve düğmeler
        public bool Uzman { get; set; }
        /// Gelince sonlandırılacaklar; yalnız uzman modu açıkken uygulanır
        public List<string> Sonlanan { get; set; }
        public List<Takip> Takipler { get; set; }
        public Ayar() { Dil = ""; Bildirim = TamEkrandaSus = true; Susturulan = new List<string>(); Kucultulen = new List<string>(); Sonlanan = new List<string>(); Takipler = new List<Takip>(); }

        static string Dosya { get { return Path.Combine(Kayit.Klasor, "ayarlar.json"); } }

        public static Ayar Oku()
        {
            try
            {
                if (!File.Exists(Dosya)) return new Ayar { Surum = 2 };
                var a = new JavaScriptSerializer().Deserialize<Ayar>(File.ReadAllText(Dosya)) ?? new Ayar();
                foreach (var t in a.Takipler) t.Zaman = t.Zaman.ToLocalTime();
                return a;
            }
            catch (Exception e) { Kayit.Hata("ayar", e); }
            return new Ayar();
        }

        /// Eski sürüm açanı ekrandaki adıyla tanıyordu; susturma, küçültme ve takipler yeni kimliğe taşınır.
        public void Tasi(List<Olay> olaylar)
        {
            if (Surum >= 2) return;
            Func<string, List<string>> yeni = k =>
            {
                var l = new List<string>();
                foreach (var o in olaylar) if (o.Tur + "|" + o.Baslik == k && !l.Contains(o.Anahtar)) l.Add(o.Anahtar);
                return l;
            };
            Susturulan = Cevir(Susturulan, yeni);
            Kucultulen = Cevir(Kucultulen, yeni);
            var t = new List<Takip>();
            foreach (var x in Takipler)
                foreach (var a in yeni(x.Anahtar))
                    t.Add(new Takip { Anahtar = a, Ne = x.Ne, Zaman = x.Zaman, IzlenenDk = x.IzlenenDk, Duzen = x.Duzen, Bildirildi = x.Bildirildi });
            Takipler = t;
            Surum = 2;
        }

        static List<string> Cevir(List<string> l, Func<string, List<string>> f)
        {
            var s = new List<string>();
            foreach (var k in l) s.AddRange(f(k));
            return s;
        }

        public void Yaz()
        {
            if (!Kayit.Yazma) return;
            try { Directory.CreateDirectory(Kayit.Klasor); Kayit.Yerine(Dosya, new JavaScriptSerializer().Serialize(this)); }
            catch (Exception e) { Kayit.Hata("ayar", e); }
        }
    }
}
