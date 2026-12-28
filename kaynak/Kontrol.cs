using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Wymcmd
{
    /// "Bilgisayarı kontrol et" listesindeki bir satır.
    class Denetleme
    {
        public bool Sorun;
        public string Sonuc = "", Cozum = "", Dugme = "", Is = "";
    }

    static class Kontrol
    {
        static string T(string s, params object[] a) { return Dil.T(s, a); }
        public const string AutoRunYolu = @"Software\Microsoft\Command Processor";

        public static List<Olay> Bak(bool baslangicta, bool nobetci)
        {
            var l = new List<Olay>();
            Dene(l, KomutAcilisi);
            Dene(l, YerineGecen);
            Dene(l, KomutYeri);
            Dene(l, () => Calisiyor(T("Komut İstemi çalışıyor mu"), "cmd.exe", "/d /c exit 0"));
            Dene(l, () => Calisiyor(T("PowerShell çalışıyor mu"), @"WindowsPowerShell\v1.0\powershell.exe", "-NoProfile -NonInteractive -Command exit 0"));
            l.Add(Yap(T("wymcmd kapalıyken kayıt"), !baslangicta && !nobetci,
                nobetci ? T("Nöbetçi açık. wymcmd kapalıyken gelen pencereler de kaydedilir.") : baslangicta ? T("wymcmd Windows ile açılıyor. Elle çıkarsan kayıt durur, istersen ayarlardan nöbetçiyi aç.") : T("Yok. wymcmd kapalıyken gelen pencereler yakalanmaz, sebebi de bulunamaz."),
                T("Küçük bir nöbetçi Windows ile başlar, arkada sessizce kaydeder. wymcmd açılınca uyur."), T("Nöbetçiyi aç"), "nobetci"));
            l.Add(Yap(T("Windows'un görev geçmişi"), false,
                Gunluk.Acik ? T("Açık. Zamanlanmış görevler işlem numarasından kesin bulunur, son 7 güne ayarlardan bakabilirsin.") : T("Kapalı. Görev çalışırken yakalanırsa yine kesin bulunur; çok hızlı bitenlerde yalnız tahmin edilebilir."),
                T("Açılırsa hızlı biten görevler de kesin bulunur, program kapalıyken çalışanlara sonradan bakılabilir. Bir kez yönetici onayı ister."), Gunluk.Acik ? "" : T("Geçmişi aç"), "gunluk"));
            return l.OrderByDescending(o => o.Denetleme.Sorun).ToList();
        }

        static void Dene(List<Olay> l, Func<Olay> f) { try { l.Add(f()); } catch (Exception e) { Kayit.Hata("kontrol", e); } }

        static Olay Yap(string ad, bool sorun, string sonuc, string cozum, string dugme, string is1)
        {
            return new Olay { Tur = "kontrol", Baslik = ad, Denetleme = new Denetleme { Sorun = sorun, Sonuc = sonuc, Cozum = cozum, Dugme = sorun || is1 == "gunluk" ? dugme : "", Is = is1 } };
        }

        /// AutoRun: her cmd açılışında gizlice çalışan komut. Bozuksa cmd açılır açılmaz kapanır.
        static Olay KomutAcilisi()
        {
            string ben = Oku(Registry.CurrentUser), herkes = Oku(Registry.LocalMachine);
            string ad = T("Komut İstemi açılışına eklenen komut");
            if (ben != "") return Yap(ad, true, T("Her Komut İstemi açılışında şu komut da çalışıyor:\n{0}\nBu komut bozuksa Komut İstemi açılır açılmaz kapanabilir. Bazı programlar bunu bilerek ekler.", ben), T("Sen eklemediysen kaldır. Eski değer kayıt klasöründe saklanır."), T("Bu komutu kaldır"), "autorun");
            if (herkes != "") return Yap(ad, true, T("Bütün kullanıcılar için her açılışta şu komut da çalışıyor:\n{0}\nBu komut bozuksa Komut İstemi açılır açılmaz kapanabilir.", herkes), T("Kaldırmak yönetici izni ister. Kayıt Defteri'nde {0} altındaki AutoRun değerine bak.", "HKEY_LOCAL_MACHINE\\" + AutoRunYolu), T("Kayıt Defteri'ni aç"), "regedit");
            return Yap(ad, false, T("Yok. Komut İstemi temiz açılıyor."), "", "", "");
        }

        static string Oku(RegistryKey kok) { using (var k = kok.OpenSubKey(AutoRunYolu)) return k == null ? "" : (k.GetValue("AutoRun") as string ?? "").Trim(); }

        /// Image File Execution Options\Debugger: program yerine başkasını açtırır.
        static Olay YerineGecen()
        {
            var bulunan = new List<string>();
            foreach (var ad in new[] { "cmd.exe", "powershell.exe", "pwsh.exe", "conhost.exe", "explorer.exe", "taskmgr.exe" })
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + ad))
                {
                    var d = k == null ? null : k.GetValue("Debugger") as string;
                    if (!string.IsNullOrWhiteSpace(d)) bulunan.Add(T("{0} yerine: {1}", ad, d));
                }
            return Yap(T("Windows araçlarının yerine geçen program"), bulunan.Count > 0,
                bulunan.Count == 0 ? T("Yok. Windows araçları kendileri açılıyor.") : T("Şu araçlar açılınca başka program çalışıyor:") + "\n" + string.Join("\n", bulunan),
                T("Görev Yöneticisi yerine kurduğun bir araç varsa (Process Explorer gibi) normaldir. Tanımıyorsan virüs taraması yap."), T("Virüs taramasını aç"), "tarama");
        }

        static Olay KomutYeri()
        {
            string olan = Environment.GetEnvironmentVariable("ComSpec") ?? "", olmasi = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            bool sorun = !Izleyici.Es(olan, olmasi);
            return Yap(T("Komut İstemi'nin yeri"), sorun, sorun ? T("ComSpec ayarı \"{0}\" gösteriyor, olması gereken \"{1}\".", olan, olmasi) : T("Doğru yerde: {0}", olmasi),
                T("Sistem ayarlarından ortam değişkenlerinde ComSpec değerini düzelt."), T("Ortam değişkenlerini aç"), "ortam");
        }

        static Olay Calisiyor(string ad, string dosya, string arg)
        {
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, dosya), arg) { UseShellExecute = false, CreateNoWindow = true }))
            {
                bool bitti = p.WaitForExit(15000);
                if (!bitti) try { p.Kill(); } catch { }
                bool sorun = !bitti || p.ExitCode != 0;
                return Yap(ad, sorun, !sorun ? T("Çalışıyor, hatasız açılıp kapandı.") : bitti ? T("Açılıyor ama hata koduyla kapanıyor: {0}", Sonuclar.Kod(p.ExitCode)) : T("15 saniyede yanıt vermedi."),
                    T("Windows dosyaları bozulmuş olabilir. Yönetici olarak açılan Komut İstemi'nde \"sfc /scannow\" yazıp çalıştır, bitince bilgisayarı yeniden başlat."), "", "");
            }
        }
    }

    /// Bitiş kodunun sade anlatımı.
    static class Sonuclar
    {
        static string T(string s, params object[] a) { return Dil.T(s, a); }
        public static string Kod(int k)
        {
            switch (unchecked((uint)k))
            {
                case 0: return T("hatasız bitti");
                case 1: return T("genel hata (kod 1)");
                case 2: return T("dosya bulunamadı ya da yanlış kullanım (kod 2)");
                case 3: return T("klasör bulunamadı (kod 3)");
                case 5: return T("izin verilmedi (kod 5)");
                case 9009: return T("yazılan komut bulunamadı (kod 9009)");
                case 0xC000013A: return T("pencere elle kapatıldı");
                case 0xC0000005: return T("program çöktü (bellek hatası)");
                case 0xC0000135: return T("gereken bir dosya eksik (DLL ya da .NET)");
                case 0xC0000142: return T("program başlatılamadı (0xC0000142)");
                case 0xC0000409: return T("program çöktü (0xC0000409)");
                case 0xFFFFFFFF: return T("genel hata ya da zorla kapatma (kod -1)");
            }
            return T("hata kodu {0}", k < -1000 ? "0x" + k.ToString("X8") : k.ToString());
        }

        public static bool Hata(Olay o) { return o.CikisKodu != null && o.CikisKodu != 0 && unchecked((uint)o.CikisKodu.Value) != 0xC000013A; }
    }
}
