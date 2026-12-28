using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Wymcmd
{
    /// Henüz pencere açmamış olsa da çalışınca siyah pencere açabilecek görev ya da başlangıç programı.
    class Aday
    {
        public bool Acik = true, Baslangic;
        public string Zaman = "", Yer = "";
        public DateTime Sonraki = DateTime.MaxValue;
        public DateTime? Son;
    }

    static class Adaylar
    {
        public static List<Olay> Bul()
        {
            var l = new List<Olay>();
            try { Gorevler(l); } catch (Exception e) { Kayit.Hata("aday görev", e); }
            l.AddRange(Baslangiclar(false));
            return l.OrderByDescending(o => o.Aday.Acik).ThenBy(o => o.Aday.Sonraki).ThenBy(o => o.Baslik).ToList();
        }

        /// hepsi: kendisi pencere göstermeyen programlar ve betikler de (bunlar sonradan siyah pencere açabilir)
        public static List<Olay> Baslangiclar(bool hepsi)
        {
            var l = new List<Olay>();
            try { BaslangicKayitlari(l, hepsi); } catch (Exception e) { Kayit.Hata("başlangıç kaydı", e); }
            try { BaslangicKlasorleri(l, hepsi); } catch (Exception e) { Kayit.Hata("başlangıç klasörü", e); }
            foreach (var o in l) o.BaslangicYer = o.Aday.Yer;
            return l;
        }

        /// Görev Yöneticisi'ndeki "Devre dışı bırak" ile aynı işareti yazar. Yalnız bu kullanıcının kayıtlarında; diğerlerinde false.
        public static bool BaslangicAyarla(Olay o, bool acik)
        {
            string tur, ad;
            if (o.BaslangicYer.StartsWith("HKCU\\")) { tur = "Run"; ad = o.Baslik; }
            else if (o.BaslangicYer.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Startup) + "\\", StringComparison.OrdinalIgnoreCase)) { tur = "StartupFolder"; ad = Path.GetFileName(o.BaslangicYer); }
            else return false;
            var b = new byte[12];
            b[0] = (byte)(acik ? 2 : 3);
            if (!acik) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(b, 4);
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\" + tur)) k.SetValue(ad, b, RegistryValueKind.Binary);
                return BaslangicAcikMi(o) == acik;
            }
            catch (Exception e) { Kayit.Hata("başlangıç ayarı", e); return false; }
        }

        /// null: kayıt artık yok
        public static bool? BaslangicAcikMi(Olay o)
        {
            var b = Baslangiclar(true).Find(x => x.BaslangicYer == o.BaslangicYer && x.Baslik == o.Baslik);
            return b == null ? (bool?)null : b.Aday.Acik;
        }

        static void Gorevler(List<Olay> l) { lock (Gorev.Kilit) GorevleriOku(l); }

        static void GorevleriOku(List<Olay> l)
        {
            dynamic z = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            z.Connect();
            var sira = new Stack<object>();
            sira.Push(z.GetFolder("\\"));
            while (sira.Count > 0)
            {
                dynamic k = sira.Pop();
                try { foreach (dynamic a in k.GetFolders(0)) sira.Push(a); } catch { }
                dynamic gorevler;
                try { gorevler = k.GetTasks(1); } catch { continue; }
                foreach (dynamic g in gorevler)
                    try { GorevEkle(l, g); } catch { } // okunamayan görev atlanır
            }
        }

        static void GorevEkle(List<Olay> l, dynamic g)
        {
            dynamic d = g.Definition;
            int giris = (int)d.Principal.LogonType;
            if (giris != 3 && giris != 4 && giris != 6) return; // ekranı olmayan oturumda çalışır, pencere görünmez
            if ((int)d.Triggers.Count == 0) return;
            foreach (dynamic e in d.Actions)
            {
                if ((int)e.Type != 0) continue;
                string yol = Coz((string)e.Path ?? ""), hamArg = (string)e.Arguments ?? "";
                if (Gorev.PenceresizMi((string)e.Path, hamArg)) continue;
                if (!KonsolMu(yol)) continue;
                string arg = (string)e.Arguments ?? "";
                var o = Yeni((string)g.Name, "gorev", ((string)e.Path).Trim() + (arg == "" ? "" : " " + arg), yol);
                o.GorevYol = (string)g.Path;
                o.Arguman = arg;
                o.Aday.Yer = o.GorevYol;
                o.Aday.Acik = (bool)g.Enabled;
                DateTime n = g.NextRunTime, s = g.LastRunTime;
                if (s.Year > 2000) o.Aday.Son = s;
                if (o.Aday.Acik && n.Year > 2000) { o.Aday.Sonraki = n; o.Aday.Zaman = Ileri(n); }
                else o.Aday.Zaman = Tetik(d);
                l.Add(o);
                return;
            }
        }

        static string Tetik(dynamic d)
        {
            foreach (dynamic t in d.Triggers)
                switch ((int)t.Type)
                {
                    case 9: return Dil.T("oturum açılınca");
                    case 8: return Dil.T("bilgisayar açılınca");
                    case 6: return Dil.T("bilgisayar boştayken");
                    case 0: return Dil.T("bir olay olunca");
                    case 11: return Dil.T("oturum kilitlenip açılınca");
                }
            return Dil.T("zamanı belli değil");
        }

        static string Ileri(DateTime t)
        {
            var f = t - DateTime.Now;
            if (f.TotalMinutes < 60) return Dil.T("{0} dk sonra", Math.Max(1, (int)f.TotalMinutes));
            if (t.Date == DateTime.Today) return Dil.T("bugün {0}", t.ToString("HH:mm"));
            if (t.Date == DateTime.Today.AddDays(1)) return Dil.T("yarın {0}", t.ToString("HH:mm"));
            return t.ToString(Dil.Tr ? "dd.MM HH:mm" : "MMM d, HH:mm");
        }

        static void BaslangicKayitlari(List<Olay> l, bool hepsi)
        {
            var gorulen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kok in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
                foreach (var gorunum in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    using (var h = RegistryKey.OpenBaseKey(kok, gorunum))
                    using (var k = h.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    {
                        if (k == null) continue;
                        foreach (var ad in k.GetValueNames())
                        {
                            string komut = k.GetValue(ad) as string;
                            if (string.IsNullOrEmpty(komut) || !gorulen.Add(kok + ad + komut)) continue;
                            string yol = Coz(Program1(komut));
                            if (!hepsi && !KonsolMu(yol)) continue;
                            var o = Yeni(ad, "baslangic", komut, yol);
                            o.Aday.Acik = Onayli(kok, gorunum == RegistryView.Registry32 ? "Run32" : "Run", ad) && Onayli(kok, "Run", ad);
                            o.Aday.Yer = (kok == RegistryHive.CurrentUser ? "HKCU" : "HKLM") + @"\Software\Microsoft\Windows\CurrentVersion\Run";
                            l.Add(o);
                        }
                    }
        }

        static void BaslangicKlasorleri(List<Olay> l, bool hepsi)
        {
            foreach (var yer in new[] { Environment.SpecialFolder.Startup, Environment.SpecialFolder.CommonStartup })
            {
                string klasor = Environment.GetFolderPath(yer);
                if (klasor == "" || !Directory.Exists(klasor)) continue;
                foreach (var f in Directory.GetFiles(klasor))
                {
                    string yol = f, arg = "";
                    if (f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    {
                        dynamic kisayol = ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"))).CreateShortcut(f);
                        yol = (string)kisayol.TargetPath;
                        arg = (string)kisayol.Arguments;
                    }
                    if (yol == "" || f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase) || !hepsi && !KonsolMu(yol)) continue;
                    var o = Yeni(Path.GetFileNameWithoutExtension(f), "baslangic", "\"" + yol + "\"" + (arg == "" ? "" : " " + arg), yol);
                    o.Arguman = arg;
                    o.Aday.Acik = Onayli(yer == Environment.SpecialFolder.Startup ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, "StartupFolder", Path.GetFileName(f));
                    o.Aday.Yer = f;
                    l.Add(o);
                }
            }
        }

        static Olay Yeni(string ad, string tur, string komut, string yol)
        {
            return new Olay { Tur = tur, Baslik = ad, Komut = komut, Ne = Path.GetFileName(yol), Dosya = yol, Uyari = Denetim.Komut(komut), Aday = new Aday { Baslangic = tur == "baslangic", Zaman = tur == "baslangic" ? Dil.T("oturum açılınca") : "" } };
        }

        /// Görev Yöneticisi'nde kapatılan başlangıç programının ilk baytı tek sayıdır.
        static bool Onayli(RegistryHive kok, string tur, string ad)
        {
            using (var h = RegistryKey.OpenBaseKey(kok, RegistryView.Registry64))
            using (var k = h.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\" + tur))
            {
                var b = k == null ? null : k.GetValue(ad) as byte[];
                return b == null || b.Length == 0 || (b[0] & 1) == 0;
            }
        }

        static string Program1(string komut)
        {
            var m = Regex.Match(komut, "^\\s*(\"([^\"]+)\"|(.+?\\.(exe|bat|cmd|com))(?=\\s|$)|(\\S+))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return m.Groups[2].Success ? m.Groups[2].Value : m.Groups[1].Value;
        }

        public static string Coz(string yol)
        {
            yol = Environment.ExpandEnvironmentVariables(yol).Trim('"', ' ');
            if (yol == "" || File.Exists(yol)) return yol;
            var b = new StringBuilder(1024);
            IntPtr x;
            return SearchPath(null, yol, ".exe", b.Capacity, b, out x) > 0 ? b.ToString() : yol;
        }

        /// Toplu iş dosyası mı, ya da başlığında "konsol programı" yazan bir exe mi?
        public static bool KonsolMu(string yol)
        {
            if (yol.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) || yol.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)) return true;
            if (!yol.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                using (var r = new BinaryReader(new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                {
                    if (r.ReadUInt16() != 0x5A4D) return false;
                    r.BaseStream.Position = 0x3C;
                    r.BaseStream.Position = r.ReadInt32() + 24 + 68;
                    return r.ReadUInt16() == 3;
                }
            }
            catch (Exception) { return false; }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int SearchPath(string yol, string dosya, string uzanti, int n, StringBuilder b, out IntPtr ad);
    }
}
