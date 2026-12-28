using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Wymcmd
{
    /// Çalıştır: .\test.ps1   (gerçek pencere ve görevle de denemek için: .\test.ps1 -Gercek)
    static class Testler
    {
        static int gecen;
        static readonly List<string> kalan = new List<string>();
        static string kaynak, gecici;

        [STAThread]
        static int Main(string[] arg)
        {
            Console.OutputEncoding = Encoding.UTF8;
            kaynak = arg[0];
            gecici = Path.Combine(Path.GetTempPath(), "wymcmd-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(gecici);
            Kayit.Klasor = Path.Combine(gecici, "kayitlar");
            try
            {
                foreach (var m in typeof(Testler).GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).OrderBy(x => x.Name))
                {
                    bool gercek = m.Name.StartsWith("Gercek_");
                    if (!gercek && !m.Name.StartsWith("Test_") || gercek && !arg.Contains("--gercek")) continue;
                    // Türkçe ve İngilizce Windows ayarında aynı sonuç çıkmalı
                    foreach (var dil in gercek ? new[] { "tr" } : new[] { "tr", "en" })
                    {
                        Dil.Sec(dil);
                        try { m.Invoke(null, null); gecen++; }
                        catch (Exception e) { kalan.Add(m.Name + " (" + dil + "): " + (e.InnerException ?? e).Message); }
                    }
                }
            }
            finally { try { Directory.Delete(gecici, true); } catch (IOException) { } }
            foreach (var k in kalan) Console.WriteLine("KALDI  " + k);
            Console.WriteLine(gecen + " geçti, " + kalan.Count + " kaldı");
            return kalan.Count == 0 ? 0 : 1;
        }

        static void Esit(object beklenen, object olan) { if (!Equals(beklenen, olan)) throw new Exception("beklenen <" + beklenen + ">, olan <" + olan + ">"); }
        static void Dogru(bool b, string ne) { if (!b) throw new Exception(ne); }

        // ---- görevi doğru bulma ----

        static Cozucu.GorevAdayi A(string yol, double fark, bool tam, bool program) { return new Cozucu.GorevAdayi { Yol = yol, Fark = fark, Tam = tam, Program = program }; }

        static void Test_GorevSec_TekTamEslesmeKesin()
        {
            bool kesin;
            Esit(@"\B", Cozucu.GorevSec(new List<Cozucu.GorevAdayi> { A(@"\A", 0.1, false, true), A(@"\B", 4, true, true) }, out kesin));
            Esit(true, kesin);
        }
        static void Test_GorevSec_YalnizProgramAdiKesinDegil()
        {
            bool kesin;
            Esit(@"\A", Cozucu.GorevSec(new List<Cozucu.GorevAdayi> { A(@"\A", 0, false, true) }, out kesin));
            Esit(false, kesin);
        }
        static void Test_GorevSec_IkiEsGorevKesinDegil()
        {
            bool kesin;
            Cozucu.GorevSec(new List<Cozucu.GorevAdayi> { A(@"\A", 0, true, true), A(@"\B", 2, true, true) }, out kesin);
            Esit(false, kesin);
        }
        static void Test_GorevSec_IlgisizGorevSoylenmez()
        {
            bool kesin;
            Esit("", Cozucu.GorevSec(new List<Cozucu.GorevAdayi> { A(@"\A", 0, false, false) }, out kesin));
            Esit(false, kesin);
        }
        static void Test_KomutAyni()
        {
            Dogru(Cozucu.KomutAyni("\"C:\\Windows\\system32\\cmd.exe\" /c echo a", "cmd.exe", "/c echo a"), "kısa ad");
            Dogru(Cozucu.KomutAyni("C:\\Windows\\SYSTEM32\\cmd.exe /c \"\"C:\\İş\\yedek.bat\" gece\"", "C:\\İş\\yedek.bat", "gece"), "toplu iş dosyası");
            Dogru(Cozucu.KomutAyni("cmd.exe  /C  ECHO A", "%ComSpec%\\..\\cmd.exe", "x") == false, "başka parametre");
            Dogru(!Cozucu.KomutAyni("cmd.exe /c echo b", "cmd.exe", "/c echo a"), "parametre farklı");
            Dogru(!Cozucu.KomutAyni("cmd.exe /c echo a", "cmd.exe", ""), "görev parametresiz");
            Dogru(!Cozucu.KomutAyni("C:\\x\\mycmd.exe", "cmd.exe", ""), "ad sonu tutuyor diye eşit sayılmaz");
            Dogru(!Cozucu.KomutAyni("cmd.exe", "", ""), "boş kayıt");
        }
        static void Test_Gunluk_KodBaglama()
        {
            var t = new DateTime(2026, 1, 1);
            var l = new List<Gunluk.Baslama> { new Gunluk.Baslama { Pid = 5, Zaman = t }, new Gunluk.Baslama { Pid = 6, Zaman = t.AddSeconds(1) }, new Gunluk.Baslama { Pid = 5, Zaman = t.AddSeconds(9) } };
            Func<int, int, int, KeyValuePair<int, KeyValuePair<DateTime, int>>> k = (p, sn, kod) => new KeyValuePair<int, KeyValuePair<DateTime, int>>(p, new KeyValuePair<DateTime, int>(t.AddSeconds(sn), kod));
            Gunluk.KodlariBagla(l, new List<KeyValuePair<int, KeyValuePair<DateTime, int>>> { k(5, 2, 1), k(5, 3, 7), k(5, 10, 3) });
            Esit(1, l[0].Kod); Esit(null, l[1].Kod); Esit(3, l[2].Kod);
        }
        static void Test_KomutTam_HarfiHarfine()
        {
            string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            Dogru(Cozucu.KomutTam("\"" + cmd + "\" /c echo a", "%SystemRoot%\\system32\\cmd.exe", "/c echo a"), "kısa yazım");
            Dogru(Cozucu.KomutTam("cmd.exe /c \"\"C:\\İş Yeri\\yedek.bat\" gece\"", "C:\\İş Yeri\\yedek.bat", "gece"), "toplu iş dosyası");
            Dogru(Cozucu.KomutTam("cmd.exe /c \"C:\\İş\\yedek.bat\"", "\"C:\\İş\\yedek.bat\"", ""), "parametresiz toplu iş");
            Dogru(!Cozucu.KomutTam("cmd.exe /c echo a", "cmd.exe", "/c \"echo a\""), "tırnak farkı");
            Dogru(!Cozucu.KomutTam("cmd.exe /c echo a", "cmd.exe", "/c echo A"), "büyük harf farkı");
            Dogru(!Cozucu.KomutTam("cmd.exe /c x.exe -a", "x.exe", "-a"), "başka programın içindeki komut");
            Dogru(!Cozucu.KomutTam("cmd.exe /c echo a", "cmd.exe", "echo a"), "son ek");
            Dogru(!Cozucu.KomutTam("C:\\Baska\\cmd.exe /c C:\\x.bat", "C:\\x.bat", ""), "başka bir cmd.exe");
            Dogru(!Cozucu.KomutTam("C:\\a\\x.exe -a", "C:\\b\\x.exe", "-a"), "başka klasör");
        }

        // ---- açanı bulma ----

        static List<KeyValuePair<string, string>> L(params string[] x) { var l = new List<KeyValuePair<string, string>>(); for (int i = 0; i < x.Length; i += 2) l.Add(new KeyValuePair<string, string>(x[i], x[i + 1])); return l; }
        /// Üstten alta zincir kurup çözer: "ad", "komut", ... Hizmet, başlangıç ve WMI bilgisi örnektir.
        static Olay Zincir(List<KeyValuePair<string, string>> hizmet, List<KeyValuePair<string, string>> abone, List<Olay> baslangic, params string[] x)
        {
            var h = Cozucu.Hizmetler; var b = Cozucu.Baslangic; var a = Cozucu.Abonelikler;
            Cozucu.Hizmetler = p => p == 102 ? new List<KeyValuePair<string, string>>(hizmet) : L(); Cozucu.Baslangic = () => baslangic; Cozucu.Abonelikler = () => abone;
            try
            {
                Surec s = null;
                for (int i = 0; i < x.Length; i += 2) s = new Surec { Pid = 101 + i / 2, Ad = x[i], Komut = x[i + 1], Ust = s, Basla = DateTime.Now };
                var o = new Olay { Surec = s };
                Cozucu.Coz(o);
                return o;
            }
            finally { Cozucu.Hizmetler = h; Cozucu.Baslangic = b; Cozucu.Abonelikler = a; }
        }
        static void Test_Coz_BaslangictakiBetik()
        {
            var b = new List<Olay> { new Olay { Tur = "baslangic", Baslik = "Betik", BaslangicYer = "HKCU\\Run", Dosya = "C:\\Windows\\System32\\wscript.exe", Komut = "wscript.exe C:\\x\\a.vbs" } };
            var o = Zincir(L(), L(), b, "explorer.exe", "explorer.exe", "wscript.exe", "\"C:\\Windows\\System32\\wscript.exe\" C:\\x\\a.vbs", "cmd.exe", "cmd.exe /c dir");
            Esit("baslangic", o.Tur); Esit("Betik", o.Baslik);
        }
        static void Test_Coz_MasaustundenBetik()
        {
            var o = Zincir(L(), L(), new List<Olay>(), "explorer.exe", "explorer.exe", "wscript.exe", "wscript.exe C:\\x\\a.vbs", "cmd.exe", "cmd.exe /c dir");
            Esit("kullanici", o.Tur); Esit("wscript.exe C:\\x\\a.vbs", o.Betik);
            Dogru(Yazim.Baslik(o).Contains("a.vbs"), Yazim.Baslik(o));
            Esit("", Zincir(L(), L(), new List<Olay>(), "explorer.exe", "", "cmd.exe", "cmd.exe /c C:\\x\\a.bat").Betik);
        }
        static void Test_Coz_Wmi()
        {
            var o = Zincir(L(), L("Kalici", "cmd.exe /c dir"), null, "svchost.exe", "", "WmiPrvSE.exe", "", "cmd.exe", "cmd.exe /c dir");
            Esit("wmi", o.Tur); Esit("Kalici", o.Baslik); Esit(1, o.Uyari.Count);
            Esit(0, Zincir(L(), L("Kalici", "cmd.exe /c dir"), null, "WmiPrvSE.exe", "", "cmd.exe", "cmd.exe /c echo cmd.exe /c dir").Uyari.Count);
            o = Zincir(L(), L(), null, "svchost.exe", "", "WmiPrvSE.exe", "", "cmd.exe", "cmd.exe /c C:\\x\\b.bat");
            Esit("wmi", o.Tur); Dogru(Yazim.Baslik(o).Contains("b.bat"), Yazim.Baslik(o)); Esit(0, o.Uyari.Count);
        }
        static void Test_Coz_KendiHizmeti()
        {
            var o = Zincir(L("Yazici", "Yazıcı Yardımcısı"), L(), null, "services.exe", "", "yazici.exe", "C:\\p\\yazici.exe", "cmd.exe", "cmd.exe /c dir");
            Esit("hizmet", o.Tur); Esit("Yazici", o.HizmetAd);
            Esit("program", Zincir(L(), L(), null, "winlogon.exe", "", "yazici.exe", "C:\\p\\yazici.exe", "cmd.exe", "cmd.exe /c dir").Tur);
        }
        static void Test_Coz_OrtakHizmet()
        {
            var o = Zincir(L("B", "İkinci", "A", "Birinci"), L(), null, "services.exe", "", "svchost.exe", "", "cmd.exe", "cmd.exe /c dir");
            Esit("hizmet", o.Tur); Esit("Birinci, İkinci", o.Baslik); Esit("A,B", o.HizmetAd);
        }

        static Olay GorevZinciri(double dakika, string kanit)
        {
            var eski = Cozucu.GorevAra; string sorulan = "";
            Cozucu.GorevAra = delegate(Surec s, out string k) { sorulan = s.Ad; k = kanit; return "\\Firma\\Guncelle"; };
            var h = Cozucu.Hizmetler; Cozucu.Hizmetler = p => p == 2 ? L("Schedule", "Görev Zamanlayıcı") : L();
            try
            {
                var t = DateTime.Now;
                var svc = new Surec { Pid = 2, Ad = "svchost.exe", Ust = new Surec { Pid = 1, Ad = "services.exe" } };
                var p1 = new Surec { Pid = 3, Ad = "guncelle.exe", Yol = "C:\\f\\guncelle.exe", Basla = t.AddMinutes(-dakika), Ust = svc };
                var p2 = new Surec { Pid = 4, Ad = "yardimci.exe", Yol = "C:\\f\\yardimci.exe", Basla = t, Ust = p1 };
                var o = new Olay { Surec = new Surec { Pid = 5, Ad = "cmd.exe", Komut = "cmd.exe /c dir", Basla = t, Ust = p2 } };
                Cozucu.Coz(o);
                Esit("guncelle.exe", sorulan);
                return o;
            }
            finally { Cozucu.GorevAra = eski; Cozucu.Hizmetler = h; }
        }
        static void Test_Coz_GorevinActigiProgram()
        {
            var o = GorevZinciri(0.1, "numara");
            Esit("gorev", o.Tur); Esit("\\Firma\\Guncelle", o.GorevYol); Esit("Guncelle", o.Baslik); Esit("C:\\f\\yardimci.exe", o.Dosya); Dogru(o.Zincir[o.SebepNo].StartsWith("svchost"), "asıl açan yanlış");
            o = GorevZinciri(90, "numara"); // saatler önce başlamış program
            Esit("program", o.Tur); Esit("", o.GorevYol); Esit("\\Firma\\Guncelle", o.BaslatanGorev);
            o = GorevZinciri(0.1, ""); // yalnız tahmin
            Esit("program", o.Tur); Esit("", o.BaslatanGorev);
        }
        static void Test_KomutAnahtari()
        {
            Func<string, string> k = x => new Olay { Tur = "program", Dosya = "C:\\a.exe", Komut = x }.KomutAnahtari;
            Esit(k("cmd /c x.bat 1234567"), k("CMD /c x.bat 7654321"));
            Esit(k("cmd /c 3f2504e0-4f89-11d3-9a0c-0305e82c3301.cmd"), k("cmd /c aa2504e0-4f89-11d3-9a0c-0305e82c3302.cmd"));
            Dogru(k("cmd /c yedek1.bat") != k("cmd /c yedek2.bat"), "ayrı dosyalar karıştı");
            Dogru(k("cmd /c deadbeefdeadbeef") != k("cmd /c facadefacade"), "sayısız sözcükler karıştı");
        }
        static void Test_Kalacaklar_SeyrekGelenKalir()
        {
            var l = new List<string> { "seyrek", "seyrek" }; for (int i = 0; i < 9000; i++) l.Add("sik");
            var k = Kayit.Kalacaklar(l, 4500);
            Esit(4500, k.Count(x => x)); Dogru(k[0] && k[1] && k[9001] && !k[2], "yanlış kayıt silindi");
            Esit(10, Kayit.Kalacaklar(Enumerable.Range(0, 50).Select(i => "a" + i).ToList(), 10).Count(x => x));
        }
        static void Test_Kirp_SeyrekGeleniSaklar()
        {
            Kayit.Klasor = Yer();
            string d = Path.Combine(Kayit.Klasor, "pencereler.jsonl");
            File.WriteAllLines(d, new[] { Kayit.Metin(new Olay { Tur = "program", Baslik = "Seyrek", Komut = "s" }), "yarım {" }.Concat(Enumerable.Range(0, 5100).Select(i => Kayit.Metin(new Olay { Tur = "program", Baslik = "Sık", Komut = "k" + i }))));
            var l = Kayit.Oku();
            Esit(4500, l.Count); Esit("Seyrek", l[0].Baslik); Esit("k5099", l[4499].Komut); Esit(4500, Kayit.Oku().Count);
        }
        static void Test_Gunluk_TaraSuredeBirakir()
        {
            int n = 0;
            var s = Stopwatch.StartNew();
            Dogru(!Gunluk.Tara("System", "*", 0.5, e => { n++; Thread.Sleep(200); return true; }), "süre dolmadı");
            int o = n; Dogru(s.Elapsed.TotalSeconds < 2 && n > 0, "geç bıraktı");
            Thread.Sleep(500); Esit(o, n);
            n = 0; Dogru(Gunluk.Tara("System", "*", 10, e => ++n < 3), "erken bitti"); Esit(3, n);
            bool hata = false; try { Gunluk.Tara("Boyle-Bir-Gunluk-Yok", "*", 5, e => true); } catch (Exception) { hata = true; } Dogru(hata, "olmayan günlük");
        }
        static void Test_Izler_PowerShellParcalari()
        {
            var t = new DateTime(2026, 1, 1);
            var l = Izler.Parcala(new List<Iz> { new Iz { Pid = 5, Zaman = t.AddSeconds(9), Parca = "B", Komut = "ikinci" }, new Iz { Pid = 5, Zaman = t.AddSeconds(1), Parca = "A", Komut = "son" }, new Iz { Pid = 5, Zaman = t, Parca = "A", Komut = "ilk" } });
            Esit("ikinci,ilk", string.Join(",", l.Select(x => x.Komut)));
        }
        static void Test_Kaldirma_NobetciHicAcilmamis()
        {
            string ad = Program.Ad;
            Program.Ad = "wymcmd2.test" + Process.GetCurrentProcess().Id;
            try { Dogru(!Directory.Exists(NobetciKur.Klasor), "klasör var"); Dogru(NobetciKur.Kapat(), "olmayan nöbetçiyi kaldırma hata sayıldı"); }
            finally { Program.Ad = ad; }
        }
        static void Test_Kaldirma_BaskasininDosyasiKalir()
        {
            string y = Yer(), kendi = Path.Combine(y, "a"), karisik = Path.Combine(y, "b");
            foreach (var k in new[] { kendi, karisik }) { Directory.CreateDirectory(Path.Combine(k, "yedek")); File.WriteAllText(Path.Combine(k, "pencereler.jsonl"), "x"); File.WriteAllText(Path.Combine(k, "yedek", "g.xml"), "x"); }
            File.WriteAllText(Path.Combine(karisik, "benim.txt"), "x");
            var kalan = new List<string>();
            Kaldirma.Temizle(kendi, kalan); Kaldirma.Temizle(karisik, kalan); Kaldirma.Temizle(Path.Combine(y, "yok"), kalan);
            Esit(0, kalan.Count); Dogru(!Directory.Exists(kendi), "klasör kaldı"); Esit("benim.txt", string.Join(",", Directory.GetFileSystemEntries(karisik).Select(Path.GetFileName)));
        }

        static void Test_GunlukSec_NumaraVeSaat()
        {
            var t = new DateTime(2026, 12, 1, 10, 0, 0);
            var l = new List<Gunluk.Baslama> { new Gunluk.Baslama { Gorev = @"\Eski", Pid = 7, Zaman = t.AddMinutes(-5) }, new Gunluk.Baslama { Gorev = @"\Dogru", Pid = 7, Zaman = t }, new Gunluk.Baslama { Gorev = @"\Baska", Pid = 8, Zaman = t } };
            Esit(@"\Dogru", Gunluk.Sec(l, 7, t.AddSeconds(1)));
            Esit(null, Gunluk.Sec(l, 7, t.AddMinutes(5)));
            Esit(null, Gunluk.Sec(l, 9, t));
        }

        // ---- görevi penceresiz yapma ve geri alma ----

        static void Test_SarSoy_GeriDoner()
        {
            foreach (var x in new[] { new[] { @"C:\Program Files\a b\x.exe", "/a \"b c\" --headless" }, new[] { @"C:\x.bat", "" }, new[] { @"C:\Windows\System32\cmd.exe", "/c echo \"a\"" } })
            {
                string yol = x[0], arg = x[1];
                Gorev.Sar(ref yol, ref arg);
                Dogru(Gorev.PenceresizMi(yol, arg), "sarılmadı");
                Dogru(Gorev.Soy(ref yol, ref arg), "açılamadı");
                Esit(x[0], yol); Esit(x[1], arg);
            }
        }
        static void Test_Soy_BaskaGoreveDokunmaz()
        {
            foreach (var x in new[] { new[] { "cmd.exe", "/c conhost.exe --headless x" }, new[] { "conhost.exe", "--headless --width 80 cmd.exe" }, new[] { "conhost.exe", "cmd.exe" } })
            {
                string yol = x[0], arg = x[1];
                Dogru(!Gorev.Soy(ref yol, ref arg), "açılmamalıydı: " + x[1]);
                Esit(x[0], yol); Esit(x[1], arg);
            }
        }
        /// Yönetici izniyle çalışan kopya, kullanıcının yazabildiği klasörden görev tanımı okumamalı.
        static void Test_Yedek_GeriOkunmaz()
        {
            string s = File.ReadAllText(Path.Combine(kaynak, "Denetim.cs"));
            Dogru(!s.Contains("XmlText") && !Regex.IsMatch(s, @"Read\w*\(Yedek"), "yedek dosyası geri okunuyor");
        }
        static void Test_YoneticiKopyasi_DosyayaYazmaz()
        {
            Kayit.Yazma = false;
            try { Dogru(!Kayit.Satir("x"), "yazdı"); } finally { Kayit.Yazma = true; }
        }

        // ---- komut okuma ----

        static void Test_IsAdi()
        {
            Esit(@"C:\Is Yeri\yedek.bat", Cozucu.IsAdi("C:\\Windows\\system32\\cmd.exe /c \"\"C:\\Is Yeri\\yedek.bat\" gece\""));
            Esit(@"D:\a\b.ps1", Cozucu.IsAdi("powershell.exe -NoProfile -File D:\\a\\b.ps1 -x"));
            Esit("cmd.exe", Cozucu.IsAdi("cmd.exe /c echo selam"));
            Esit("", Cozucu.IsAdi(""));
            Dogru(Cozucu.IsAdi("curl https://ornek.com -o a").StartsWith("curl"), "adres dosya sanıldı");
        }
        static void Test_AcikKomut()
        {
            Esit("/k echo a", Ana.AcikKomut(new Olay { Komut = "cmd.exe /c echo a" }));
            Esit("/k \"C:\\x y\\z.exe -a\"", Ana.AcikKomut(new Olay { Komut = "C:\\x y\\z.exe -a" }));
            Esit(null, Ana.AcikKomut(new Olay { Komut = "" }));
            Esit(null, Ana.AcikKomut(new Olay { Komut = "x.exe a & b" }));
            Esit(null, Ana.AcikKomut(new Olay { Komut = "cmd.exe /k echo /c test" }));
            Esit("/d /s /k \"echo /c a\"", Ana.AcikKomut(new Olay { Komut = "cmd.exe /d /s /c \"echo /c a\"" }));
            Esit(null, Ana.AcikKomut(new Olay { Komut = "cmd /c " + new string('a', 2000) }));
        }
        static string Sifrele(string s) { return Convert.ToBase64String(Encoding.Unicode.GetBytes(s)); }
        static void Test_GizliKomutAcilir()
        {
            foreach (var p in new[] { "-e", "-ec", "-enc", "-EncodedCommand", "-ENCODEDCOMMAND" })
                Esit("Write-Host merhaba", Denetim.Acilmis("powershell.exe -NoP " + p + " " + Sifrele("Write-Host merhaba")));
            Esit("", Denetim.Acilmis("powershell -ExecutionPolicy Bypass -File C:\\aaaaaaaaaaaaaaaaaaaaaaaa.ps1"));
            Esit(2, Denetim.Komut("powershell -enc " + Sifrele("Invoke-WebRequest http://x")).Count);
        }
        static void Test_IndirmeBuyukHarfle()
        {
            Esit(1, Denetim.Komut("POWERSHELL INVOKE-WEBREQUEST HTTP://X").Count); // Türkçe ayarda I ile i eşleşmiyordu
            Esit(1, Denetim.Komut("powershell invoke-webrequest http://x").Count);
            Esit(0, Denetim.Komut("cmd /c dir").Count);
        }
        static void Test_GeciciKlasor()
        {
            Dogru(Denetim.SupheliYer(@"C:\WINDOWS\TEMP\x.exe"), "Windows\\Temp");
            Dogru(Denetim.SupheliYer(@"C:\Users\a\Downloads\x.exe"), "Downloads");
            Dogru(!Denetim.SupheliYer(@"C:\Program Files\x.exe"), "Program Files");
        }

        // ---- imza ----

        static void Test_Imza_WindowsDosyasi()
        {
            Dogru(Denetim.Imza(Path.Combine(Environment.SystemDirectory, "cmd.exe")).EndsWith("(geçerli)"), Denetim.Imza(Path.Combine(Environment.SystemDirectory, "cmd.exe")));
        }
        static void Test_Imza_ImzasizDosya()
        {
            Esit(Denetim.Yok, Denetim.Imza(System.Reflection.Assembly.GetExecutingAssembly().Location));
            Esit("", Denetim.Imza(@"C:\yok\yok.exe"));
        }

        // ---- aynı açanı tanıma ----

        static void Test_Anahtar_AyriGorevlerKarismaz()
        {
            Dogru(new Olay { Tur = "gorev", Baslik = "Update", GorevYol = @"\A\Update" }.Anahtar != new Olay { Tur = "gorev", Baslik = "Update", GorevYol = @"\B\Update" }.Anahtar, "aynı adlı görevler karıştı");
        }
        static void Test_Anahtar_KesinVeTahminKarismaz()
        {
            Dogru(new Olay { Tur = "gorev", GorevYol = @"\A" }.Anahtar != new Olay { Tur = "gorev", GorevTahmin = @"\A" }.Anahtar, "tahmin kesinle karıştı");
        }
        static void Test_Anahtar_MasaustuDosyayaGore()
        {
            var a = new Olay { Tur = "kullanici", Komut = "cmd /c \"C:\\a.bat\"" }; var b = new Olay { Tur = "kullanici", Komut = "cmd /c \"C:\\b.bat\"" };
            Dogru(a.Anahtar != b.Anahtar, "farklı dosyalar karıştı");
            Esit(a.Anahtar, new Olay { Tur = "kullanici", Komut = "cmd /c \"C:\\A.bat\" 5" }.Anahtar);
        }
        static void Test_Anahtar_SurumKlasoru()
        {
            Esit(new Olay { Tur = "program", Dosya = @"C:\d\app-1.0.9\D.exe" }.Anahtar, new Olay { Tur = "program", Dosya = @"C:\d\app-1.0.10\d.exe" }.Anahtar);
        }
        static void Test_AyarTasima()
        {
            var o = new Olay { Tur = "gorev", Baslik = "Yedek", GorevYol = @"\X\Yedek" };
            var a = new Ayar();
            a.Susturulan.Add("gorev|Yedek"); a.Susturulan.Add("gorev|Silinmis");
            a.Takipler.Add(new Takip { Anahtar = "gorev|Yedek", Ne = "n", IzlenenDk = 5 });
            a.Tasi(new List<Olay> { o });
            Esit(1, a.Susturulan.Count); Esit(o.Anahtar, a.Susturulan[0]); Esit(o.Anahtar, a.Takipler[0].Anahtar); Esit(5.0, a.Takipler[0].IzlenenDk);
            a.Tasi(new List<Olay>());
            Esit(1, a.Susturulan.Count);
        }

        // ---- kayıt ----

        static string Yer() { string y = Path.Combine(gecici, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(y); return y; }

        static void Test_Kayit_YazOku()
        {
            Kayit.Klasor = Yer();
            var o = new Olay { Tur = "gorev", Baslik = "Ş", Komut = "a\nb \"c\"", Zaman = DateTime.Now, Pid = 5, CikisKodu = 3, Sure = 1.5 };
            Dogru(Kayit.Yaz(o) && o.Yazildi, "yazılamadı");
            var l = Kayit.Oku();
            Esit(1, l.Count); Esit("a\nb \"c\"", l[0].Komut); Esit(3, l[0].CikisKodu); Esit(1.5, l[0].Sure);
            Dogru(Math.Abs((l[0].Zaman - o.Zaman).TotalMilliseconds) < 2, "saat kaydı");
        }
        static void Test_Kayit_YazilamazsaBekler()
        {
            string d = Path.Combine(Yer(), "dosya"); File.WriteAllText(d, "x");
            Kayit.Klasor = Path.Combine(d, "olmaz"); // klasör yerine dosya var: yazılamaz
            var o = new Olay { Komut = "a", Zaman = DateTime.Now };
            Dogru(!Kayit.Yaz(o) && !o.Yazildi && Kayit.Sorun, "yazılmış sayıldı");
            Kayit.Klasor = Yer();
            Dogru(Kayit.Yaz(o) && !Kayit.Sorun, "sonra da yazılamadı");
            Esit(1, Kayit.Oku().Count);
        }
        static void Test_Kayit_YedekYer()
        {
            string y = Yer(), engel = Path.Combine(y, "engel"), yedek = Path.Combine(y, "yedek"); File.WriteAllText(engel, "x");
            Esit(yedek, Kayit.YerSec(Path.Combine(engel, "k"), yedek));
            Esit(Path.Combine(y, "k"), Kayit.YerSec(Path.Combine(y, "k"), yedek));
            Esit(0, Directory.GetFiles(Path.Combine(y, "k")).Length);
        }
        static void Test_Kayit_WingetKurulumu()
        {
            Dogru(Kayit.WingetMi(@"C:\Users\a\AppData\Local\Microsoft\WinGet\Links\wymcmd.exe"), "bağlantı");
            Dogru(Kayit.WingetMi(@"C:\Program Files\winget\packages\Talkdedsec.WhyMyCmdOpened_x\wymcmd.exe"), "paket");
            string d = Path.Combine(Yer(), "wymcmd.exe"); File.WriteAllText(d, "x");
            Dogru(!Kayit.WingetMi(d) && !Kayit.WingetMi(@"C:\winget\wymcmd.exe"), "elle indirilen");
        }
        static void Test_Kayit_BozukSatirGerisiniBozmaz()
        {
            Esit(2, Kayit.Coz(new[] { Kayit.Metin(new Olay { Komut = "a" }), "{\"Komut\":\"yar", "", Kayit.Metin(new Olay { Komut = "b" }) }).Count);
        }
        static void Test_Kayit_KirpEnYenileriBirakir()
        {
            Kayit.Klasor = Yer();
            File.WriteAllLines(Path.Combine(Kayit.Klasor, "pencereler.jsonl"), Enumerable.Range(0, 5100).Select(i => Kayit.Metin(new Olay { Komut = "k" + i })));
            var l = Kayit.Oku();
            Esit(4500, l.Count); Esit("k600", l[0].Komut); Esit(4500, Kayit.Oku().Count);
            Esit(1, Directory.GetFiles(Kayit.Klasor).Length);
        }
        static void Test_Nobetci_AcilisKapanisBirlesir()
        {
            var t = DateTime.Now;
            var gelen = new List<Olay> { new Olay { Pid = 1, Zaman = t, Komut = "a" }, new Olay { Pid = 2, Zaman = t, Komut = "a" }, new Olay { Pid = 1, Zaman = t, Komut = "a", CikisKodu = 3 } };
            var l = Kayit.Birlestir(gelen, new List<Olay>());
            Esit(2, l.Count); Esit(3, l[0].CikisKodu); // aynı anda açılan iki pencere ayrı kalır
            Esit(1, Kayit.Birlestir(gelen, new List<Olay> { l[0] }).Count);
        }
        static void Test_Nobetci_AlinanSilinmezse_YenidenOkunur()
        {
            string y = Yer(); File.WriteAllText(Path.Combine(y, "pencereler.jsonl"), Kayit.Metin(new Olay { Komut = "a" }) + "\n");
            Esit(1, Kayit.NobetcidenAl(y).Count); Esit(1, Kayit.NobetcidenAl(y).Count);
            Dogru(File.Exists(Path.Combine(y, "alinan.jsonl")), "kayıt yazılmadan silindi");
        }

        // ---- dışa aktarma, düzen, dil ----

        static void Test_Csv()
        {
            string s = Disa.Csv(new[] { new Olay { Tur = "program", Baslik = "=1+1", Komut = "a,\"b\"", Zaman = new DateTime(2026, 1, 2, 3, 4, 5), Sure = 1.5 } });
            Dogru(s.Contains("2026-01-02 03:04:05,program,\"'=1+1\",\"a,\"\"b\"\"\",1.5,"), s);
            Dogru(!Disa.Uygun("a.xml"), "xml");
        }
        static void Test_Duzen()
        {
            var t = new DateTime(2026, 1, 1);
            Esit(30.0, Yazim.DuzenDk(Enumerable.Range(0, 6).Select(i => new Olay { Zaman = t.AddMinutes(30 * i) })));
            Esit(0.0, Yazim.DuzenDk(new[] { 0, 5, 90, 100, 400 }.Select(i => new Olay { Zaman = t.AddMinutes(i) })));
        }
        static void Test_Takip()
        {
            Dogru(!new Takip { Duzen = 30, IzlenenDk = 80 }.Yetti && new Takip { Duzen = 30, IzlenenDk = 90 }.Yetti, "düzenli");
            Dogru(!new Takip { IzlenenDk = 1000 }.Yetti, "düzensiz");
        }

        static readonly Regex TurkceHarf = new Regex("[ğüşıöçİĞÜŞÖÇ]");

        static void Test_Dil_HerMetninIngilizcesiVar()
        {
            var eksik = new List<string>();
            Action<string> bak = s => { s = Regex.Unescape(s); if (!Sozluk.En.ContainsKey(s)) eksik.Add(s); };
            foreach (var f in Directory.GetFiles(kaynak, "*.cs", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), "\\bT\\((?:Gruplu \\? )?\"((?:[^\"\\\\]|\\\\.)*)\"(?: : \"((?:[^\"\\\\]|\\\\.)*)\")?"))
                { bak(m.Groups[1].Value); if (m.Groups[2].Success) bak(m.Groups[2].Value); }
            foreach (var f in new[] { "Ana.xaml", "Bildirim.xaml" })
                foreach (Match m in Dil.YaziDeseni.Matches(File.ReadAllText(Path.Combine(kaynak, f)))) if (TurkceHarf.IsMatch(m.Groups[2].Value)) bak(m.Groups[2].Value);
            foreach (var s in Denetim.Komut("powershell -enc " + Sifrele(@"curl https://x -o C:\Users\Public\a"))) bak(s);
            Esit("", string.Join(" | ", eksik));
        }
        static void Test_Dil_IngilizcedeTurkceKalmaz()
        {
            foreach (var p in Sozluk.En)
            {
                if (p.Key == "Türkçe") continue;
                Dogru(!TurkceHarf.IsMatch(p.Value), p.Value);
                Esit(string.Join("", Regex.Matches(p.Key, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x)), string.Join("", Regex.Matches(p.Value, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x)));
            }
        }
        /// Türkçe harf taşıyan düz metin T(...) dışında kalmamalı.
        static void Test_Dil_SarilmamisMetinYok()
        {
            foreach (var f in new[] { "Ana.cs", "Yazim.cs", "Cozum.cs", "NobetciKur.cs", "Kontrol.cs" })
                foreach (var s in File.ReadAllLines(Path.Combine(kaynak, f)))
                {
                    if (Regex.IsMatch(s, @"^\s*//|Kayit\.Hata|TakipBaslat\(|GorevUygula\(|o\.Baslik ==|StartsWith|s == """)) continue;
                    foreach (Match m in Regex.Matches(Regex.Replace(s, @"; //.*$", ""), "\"(?:[^\"\\\\]|\\\\.)*\""))
                        if (TurkceHarf.IsMatch(m.Value) && !Regex.IsMatch(s.Substring(0, m.Index), "T\\((Gruplu \\? |[^()]*\" : )?$") && !Regex.IsMatch(m.Value, "geçerli")) throw new Exception(f + ": " + m.Value);
                }
        }
        static void Test_Dil_Tekil()
        {
            Esit(Dil.Tr ? "1 kez" : "1 time", Dil.T("{0} kez", 1));
            Esit(Dil.Tr ? "11 kez" : "11 times", Dil.T("{0} kez", 11));
            Esit(Dil.Tr ? "0.1 saat" : "0.1 hours", Dil.T("{0} saat", "0.1"));
        }
        static void Test_Ekranlar_Acilir()
        {
            foreach (var f in new[] { "Stil.xaml", "Ana.xaml", "Bildirim.xaml" }) System.Xml.Linq.XDocument.Parse(Dil.Ekran(File.ReadAllText(Path.Combine(kaynak, f))));
        }

        // ---- uzman modu ve komut satırı ----

        const string OlayBas = "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><TimeCreated SystemTime='2026-01-02T03:04:05.1234567Z'/><Execution ProcessID='77'/></System><EventData>";
        static void Test_Izler_Coz()
        {
            var a = Izler.Coz("security", OlayBas + "<Data Name='SubjectUserName'>PC$</Data><Data Name='NewProcessId'>0x1a4</Data><Data Name='NewProcessName'>C:\\a.exe</Data><Data Name='ProcessId'>0x10</Data><Data Name='CommandLine'>a.exe -x</Data><Data Name='TargetUserName'>-</Data><Data Name='ParentProcessName'>C:\\b.exe</Data></EventData></Event>");
            Esit(420, a.Pid); Esit(16, a.UstPid); Esit("a.exe -x", a.Komut); Esit("C:\\b.exe", a.UstAd); Esit("PC$", a.Kullanici);
            Esit(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), new DateTime(a.Zaman.ToUniversalTime().Ticks / 10000000 * 10000000, DateTimeKind.Utc));
            a = Izler.Coz("sysmon", OlayBas + "<Data Name='ProcessId'>9</Data><Data Name='Image'>C:\\a.exe</Data><Data Name='CommandLine'>a</Data><Data Name='ParentProcessId'>8</Data><Data Name='ParentImage'>C:\\b.exe</Data><Data Name='ParentCommandLine'>b -y</Data></EventData></Event>");
            Esit(9, a.Pid); Esit(8, a.UstPid); Esit("b -y", a.UstKomut);
            a = Izler.Coz("powershell", OlayBas + "<Data Name='ScriptBlockText'>dir\n  c:\\</Data><Data Name='Path'></Data></EventData></Event>");
            Esit(77, a.Pid); Esit("dir c:\\", a.Komut);
        }
        static void Test_Izler_Birlestir()
        {
            var t = new DateTime(2026, 1, 1);
            var l = Izler.Birlestir(new List<Iz> {
                new Iz { Pid = 5, Zaman = t, Kaynak = "security", Program = "a", Komut = "a -x" }, new Iz { Pid = 5, Zaman = t.AddSeconds(1), Kaynak = "task", Program = "a", Gorev = "\\G", Kod = 2 },
                new Iz { Pid = 5, Zaman = t.AddSeconds(2), Kaynak = "task", Program = "a", Gorev = "\\H" }, new Iz { Pid = 5, Zaman = t.AddHours(1), Kaynak = "sysmon", Program = "b" } });
            Esit(3, l.Count); Esit("security+task", l[2].Kaynak); Esit("\\G", l[2].Gorev); Esit("a -x", l[2].Komut); Esit(2, l[2].Kod); Esit("sysmon", l[0].Kaynak);
        }
        static void Test_Kimlik_OkununcaAyni()
        {
            var o = new Olay { Pid = 5, Komut = "a", Zaman = new DateTime(2026, 1, 2, 3, 4, 5).AddTicks(1234567) };
            string id = o.Kimlik6;
            Esit(id, Kayit.Coz(new[] { Kayit.Metin(o) })[0].Kimlik6); Esit(6, id.Length);
        }
        static void Test_Sonlandirma_Kurali()
        {
            var o = new Olay { Tur = "program", Dosya = "C:\\a.exe" };
            o.Komut = "cmd /c yedek1.bat"; o.Ne = "cmd.exe";
            var a = new Ayar { Uzman = true }; a.Sonlanan.Add(o.KomutAnahtari);
            Dogru(!Ana.Sonlanir(a, new Olay { Tur = "program", Dosya = "C:\\a.exe", Komut = "cmd /c yedek2.bat", Ne = "cmd.exe" }), "açanın başka komutunu kapattı");
            Dogru(!Ana.Sonlanir(a, new Olay { Tur = "program", Dosya = "C:\\a.exe", Komut = o.Komut, Ne = "msiexec.exe" }), "korunanı kapattı");
            Dogru(Ana.Sonlanir(a, o), "kural işlemedi");
            Dogru(!Ana.Sonlanir(new Ayar { Sonlanan = a.Sonlanan }, o), "uzman modu kapalıyken işledi");
            Dogru(!Ana.Sonlanir(a, new Olay { Tur = "program", Dosya = "C:\\a.exe", Komut = o.Komut, SahipTahmin = true }), "tahminle kapattı");
            var g = new Olay { Tur = "gorev", GorevTahmin = "\\G" }; a.Sonlanan.Add(g.KomutAnahtari);
            Dogru(!Ana.Sonlanir(a, g), "görev tahminiyle kapattı");
        }
        static void Test_Konsol_Secenek()
        {
            var s = new Konsol.Secenek(new[] { "list", "--last", "5", "--find=a b", "--json" });
            Esit("list", s.Sozcuk(0)); Esit(5.0, s.Sayi("--last", 1)); Esit("a b", s.Deger("--find")); s.Bitir(1);
            foreach (var x in new[] { new[] { "list", "--lst" }, new[] { "list", "fazla" }, new[] { "list", "--last" }, new[] { "list", "--last", "-3" } })
            {
                bool hata = false;
                try { var k = new Konsol.Secenek(x); k.Sayi("--last", 1); k.Bitir(1); } catch (Exception) { hata = true; }
                Dogru(hata, string.Join(" ", x));
            }
            Esit("a·[31mb", Konsol.Temiz("a\u001b[31mb"));
        }
        static void Test_Kayit_YazmaKapaliykenKirpmaz()
        {
            Kayit.Klasor = Yer();
            string d = Path.Combine(Kayit.Klasor, "pencereler.jsonl");
            File.WriteAllLines(d, Enumerable.Range(0, 5100).Select(i => Kayit.Metin(new Olay { Komut = "k" + i })));
            long boy = new FileInfo(d).Length;
            Kayit.Yazma = false;
            try { Esit(5100, Kayit.Oku().Count); } finally { Kayit.Yazma = true; }
            Esit(boy, new FileInfo(d).Length);
        }

        // ---- gerçek pencere ve görev (yalnız --gercek) ----

        static void Gercek_Sonlandir()
        {
            var z = new Izleyici(); Olay gelen = null;
            z.Acildi += o => { if (gelen == null) gelen = o; };
            z.Baslat();
            Thread.Sleep(300);
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1 >nul") { UseShellExecute = true }).Dispose();
                for (int i = 0; i < 50 && gelen == null; i++) Thread.Sleep(100);
                Dogru(gelen != null, "pencere gelmedi");
                Thread.Sleep(500);
                Dogru(z.Icindekiler(gelen.Surec).Count > 0, "ping görülmedi");
                Esit(Izleyici.Son.Oldu, z.Sonlandir(gelen.Surec));
                for (int i = 0; i < 30 && gelen.Bitis == null; i++) Thread.Sleep(100);
                Dogru(gelen.Bitis != null && (gelen.Bitis.Value - gelen.Zaman).TotalSeconds < 10, "pencere kapanmadı");
                Esit(Izleyici.Son.Olmadi, z.Sonlandir(gelen.Surec));
            }
            finally { z.Durdur(); }
        }

        static List<Olay> Izle(int adim, int beklenen, Action a)
        {
            Izleyici.Aralik = adim;
            var l = new List<Olay>(); var kapanan = 0;
            var z = new Izleyici();
            z.Acildi += o => { Cozucu.Coz(o); lock (l) l.Add(o); };
            z.Kapandi += o => Interlocked.Increment(ref kapanan);
            z.Baslat();
            Thread.Sleep(500);
            try
            {
                a();
                for (int i = 0; i < 100 && (l.Count < beklenen || kapanan < beklenen); i++) Thread.Sleep(100);
                Thread.Sleep(500);
            }
            finally { z.Durdur(); }
            return l;
        }
        /// Korunan bir adla çalışan (aslında ping olan) program varken pencereye dokunulmaz.
        static void Gercek_KorunanSonlanmaz()
        {
            string yer = Yer(), sahte = Path.Combine(yer, "dism.exe");
            File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), sahte);
            var z = new Izleyici(); Olay gelen = null;
            z.Acildi += o => { if (gelen == null) gelen = o; };
            z.Baslat();
            Thread.Sleep(300);
            try
            {
                Process.Start(new ProcessStartInfo("conhost.exe", "cmd /c \"" + sahte + "\" -n 4 127.0.0.1 >nul") { UseShellExecute = true }).Dispose();
                for (int i = 0; i < 50 && gelen == null; i++) Thread.Sleep(100);
                Dogru(gelen != null, "pencere gelmedi");
                Thread.Sleep(500);
                Esit(Izleyici.Son.Korunuyor, z.Sonlandir(gelen.Surec));
                Dogru(gelen.Bitis == null, "korunan kapandı");
                for (int i = 0; i < 60 && gelen.Bitis == null; i++) Thread.Sleep(100);
                Esit(0, gelen.CikisKodu);
            }
            finally { z.Durdur(); }
        }
        static void Gercek_HizliPencereler()
        {
            // son tur: hafif listeyi vermeyen eski Windows'un yolu
            foreach (int adim in new[] { 20, 50, 100 })
            {
                Izleyici.TamListe = adim == 100;
                var l = Izle(adim, 20, () => { for (int i = 0; i < 20; i++) { Process.Start(new ProcessStartInfo("cmd.exe", "/c exit " + (i + 10)) { UseShellExecute = true }).Dispose(); Thread.Sleep(120); } });
                Console.WriteLine("  hızlı pencere, " + adim + " ms: " + l.Count + "/20, adı bilinmeyen " + l.Count(o => o.Surec.Ad == "?") + ", koduyla " + l.Count(o => o.CikisKodu >= 10));
                Izleyici.TamListe = false;
                Esit(20, l.Count);
            }
        }
        static dynamic zamanlayici;
        static void GorevKur(string ad, string yol, string arg)
        {
            dynamic g = zamanlayici.NewTask(0), e = g.Actions.Create(0);
            e.Path = yol; e.Arguments = arg; g.Data = "wymcmd-rapor";
            zamanlayici.GetFolder("\\").RegisterTaskDefinition(ad, g, 6, null, null, 3);
        }
        static void Gercek_EsGorevlerKarismaz()
        {
            zamanlayici = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); zamanlayici.Connect();
            string[] ad = { "WymTestA", "WymTestB" };
            try
            {
                foreach (var a in ad) GorevKur(a, "cmd.exe", "/c ping -n 3 127.0.0.1 >nul"); // komutları birebir aynı
                Thread.Sleep(300);
                foreach (var a in ad)
                {
                    zamanlayici.GetFolder("\\").GetTask("\\" + a).Run(null);
                    int pid = 0;
                    for (int i = 0; i < 40 && pid == 0; i++) { Thread.Sleep(50); foreach (dynamic r in zamanlayici.GetRunningTasks(1)) if ((string)r.Path == "\\" + a) pid = (int)r.EnginePID; }
                    Dogru(pid != 0, "görev başlamadı");
                    var svc = new Surec { Pid = Process.GetProcessesByName("svchost").Length > 0 ? SchedulePid() : 0, Ad = "svchost.exe" };
                    var o = new Olay { Surec = new Surec { Pid = pid, Ad = "cmd.exe", Komut = "cmd.exe /c ping -n 3 127.0.0.1 >nul", Basla = DateTime.Now, Ust = svc } };
                    Cozucu.Coz(o);
                    Esit("\\" + a, o.GorevYol); Esit("numara", o.Kanit);
                    // aynı görev, araya bir program girmiş gibi
                    var ara = new Surec { Pid = pid, Ad = "ara.exe", Basla = DateTime.Now, Ust = svc };
                    o = new Olay { Surec = new Surec { Pid = 1, Ad = "cmd.exe", Komut = "cmd.exe /c dir", Basla = DateTime.Now, Ust = ara } };
                    Cozucu.Coz(o);
                    Esit("gorev", o.Tur); Esit("\\" + a, o.GorevYol);
                }
                Gorev.Yap("gizle", "\\WymTestA");
                Dogru(Gorev.Hal("\\WymTestA").Penceresiz, "penceresiz olmadı");
                foreach (var f in Directory.GetFiles(Path.Combine(Kayit.Klasor, "yedek"))) File.WriteAllText(f, "bozuldu"); // yedek değiştirilse de sonuç etkilenmez
                Gorev.Yap("goster", "\\WymTestA");
                dynamic e = zamanlayici.GetFolder("\\").GetTask("\\WymTestA").Definition.Actions.Item(1);
                Esit("/c ping -n 3 127.0.0.1 >nul", (string)e.Arguments);
                Esit("cmd.exe", (string)e.Path);
                Esit("wymcmd-rapor", (string)zamanlayici.GetFolder("\\").GetTask("\\WymTestA").Definition.Data);
            }
            finally { foreach (var a in ad) try { zamanlayici.GetFolder("\\").DeleteTask(a, 0); } catch (FileNotFoundException) { } }
        }
        static int SchedulePid()
        {
            using (var a = new System.Management.ManagementObjectSearcher("SELECT ProcessId FROM Win32_Service WHERE Name='Schedule'"))
                foreach (System.Management.ManagementObject m in a.Get()) return (int)(uint)m["ProcessId"];
            return 0;
        }
    }
}
