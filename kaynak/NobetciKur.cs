using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;

namespace Wymcmd
{
    /// Nöbetçiyi kurar, günceller, kaldırır. C: diskinde durur ki wymcmd'nin diski takılı olmasa da kaydetsin.
    static class NobetciKur
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Onay = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string Ayar = "<?xml version=\"1.0\"?><configuration><startup><supportedRuntime version=\"v4.0\"/></startup><runtime><gcConcurrent enabled=\"false\"/><gcServer enabled=\"false\"/></runtime></configuration>";

        public static string Klasor { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Program.Ad); } }
        public static string Kayitlar { get { return Path.Combine(Klasor, "kayitlar"); } }
        static string Exe { get { return Path.Combine(Klasor, "wymcmd-nobetci.exe"); } }
        static string KayitAdi { get { return Program.Ad + "Nobetci"; } }

        public static bool Acik
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Run)) if (k == null || k.GetValue(KayitAdi) == null) return false;
                return Onayli(KayitAdi);
            }
        }

        /// Görev Yöneticisi'nin "Devre dışı bırak" işareti yoksa true.
        public static bool Onayli(string ad)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Onay)) { var b = k == null ? null : k.GetValue(ad) as byte[]; return b == null || b.Length == 0 || (b[0] & 1) == 0; }
        }
        public static void OnayiSil(string ad) { using (var k = Registry.CurrentUser.OpenSubKey(Onay, true)) if (k != null) k.DeleteValue(ad, false); }

        static bool Calisiyor { get { Mutex m; if (!Mutex.TryOpenExisting(Program.Ad + ".Nobetci", out m)) return false; m.Dispose(); return true; } }

        static byte[] Gomulu()
        {
            using (var s = Program.Kaynak("nobetci.exe")) using (var b = new MemoryStream()) { s.CopyTo(b); return b.ToArray(); }
        }

        public static bool Ac()
        {
            try
            {
                Durdur();
                Directory.CreateDirectory(Klasor);
                File.WriteAllBytes(Exe, Gomulu());
                File.WriteAllText(Exe + ".config", Ayar);
                OnayiSil(KayitAdi);
                using (var k = Registry.CurrentUser.CreateSubKey(Run)) k.SetValue(KayitAdi, "\"" + Exe + "\"");
                Baslat();
                return true;
            }
            catch (Exception e) { Kayit.Hata("nöbetçi kurma", e); return false; }
        }

        static void Baslat() { Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = true, WorkingDirectory = Klasor }).Dispose(); }

        /// Birikmiş kayıtlar durur; onları wymcmd alır.
        public static bool Kapat()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Run, true)) if (k != null) k.DeleteValue(KayitAdi, false);
                OnayiSil(KayitAdi);
                Durdur();
                // nöbetçi hiç açılmadıysa klasörü de yoktur; File.Delete olmayan klasörde hata verir
                if (Directory.Exists(Klasor)) { File.Delete(Exe); File.Delete(Exe + ".config"); }
                return true;
            }
            catch (Exception e) { Kayit.Hata("nöbetçi kaldırma", e); return false; }
        }

        static void Durdur()
        {
            if (!Calisiyor) return;
            using (var d = new EventWaitHandle(false, EventResetMode.AutoReset, Program.Ad + ".NobetciDur")) d.Set();
            for (int i = 0; i < 50 && Calisiyor; i++) Thread.Sleep(100);
            Thread.Sleep(150); // dosya kilidi bırakılsın
        }

        /// Açılışta: eski sürümse yeniler, durmuşsa başlatır.
        public static void Denetle()
        {
            try
            {
                if (!Acik) return;
                if (!File.Exists(Exe) || !File.ReadAllBytes(Exe).SequenceEqual(Gomulu())) Ac();
                else if (!Calisiyor) Baslat();
            }
            catch (Exception e) { Kayit.Hata("nöbetçi", e); }
        }

        /// Nöbetçinin izlediği dakikalar; okununca sıfırlanır.
        public static double SureAl()
        {
            string f = Path.Combine(Kayitlar, "sure.txt");
            try
            {
                if (!File.Exists(f)) return 0;
                double t = 0, x;
                foreach (var s in File.ReadAllLines(f)) if (double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x)) t += x;
                File.Delete(f);
                return t;
            }
            catch (IOException) { return 0; }
        }
    }

    /// wymcmd'nin bilgisayarda bıraktığı her şeyi siler. Yalnız kendi dosyalarını adıyla siler; klasörde başka dosya varsa ona ve klasöre dokunmaz.
    static class Kaldirma
    {
        static readonly string[] Bilinen = { "pencereler.jsonl", "pencereler.jsonl.yeni", "alinan.jsonl", "ayarlar.json", "ayarlar.json.yeni", "sure.txt", "hata.txt" };

        /// Silinemeyenleri döndürür; boşsa her şey gitmiştir.
        public static List<string> Yap()
        {
            var kalan = new List<string>();
            string kayit = Kayit.Klasor;
            if (!NobetciKur.Kapat()) kalan.Add(NobetciKur.Klasor);
            Kayit.Yazma = false; // bundan sonra hiçbir şey yeniden yazılmasın
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) if (k != null) k.DeleteValue(Program.Ad, false);
                NobetciKur.OnayiSil(Program.Ad);
            }
            catch (Exception) { kalan.Add(@"HKCU\...\Run\" + Program.Ad); }
            foreach (var y in new[] { kayit, NobetciKur.Kayitlar, Path.Combine(NobetciKur.Klasor, "ana-kayitlar") }) Temizle(y, kalan);
            BosSil(NobetciKur.Klasor);
            return kalan;
        }

        public static void Temizle(string yer, List<string> kalan)
        {
            if (!Directory.Exists(yer)) return;
            var l = Bilinen.Select(x => Path.Combine(yer, x)).Where(File.Exists).ToList();
            string yedek = Path.Combine(yer, "yedek");
            if (Directory.Exists(yedek)) l.AddRange(Directory.GetFiles(yedek, "*.xml"));
            foreach (var f in l) try { File.Delete(f); } catch (Exception) { kalan.Add(f); }
            BosSil(yedek);
            BosSil(yer);
        }

        static void BosSil(string yer) { try { if (Directory.Exists(yer) && !Directory.EnumerateFileSystemEntries(yer).Any()) Directory.Delete(yer); } catch (Exception) { } }
    }

    partial class Ana
    {
        void Kaldir()
        {
            izleyici.Durdur();
            var is1 = new Thread(() =>
            {
                var kalan = Kaldirma.Yap();
                Ekranda(() =>
                {
                    Action son = () => { Calistir("explorer.exe", "/select,\"" + Assembly.GetExecutingAssembly().Location + "\""); Cik(); };
                    if (kalan.Count == 0 && Kayit.Winget) Sor(T("Son adım"), T("Program winget ile kurulmuş. Dosyalarını silmek için bir komut penceresine şunu yaz:") + "\n\nwinget uninstall Talkdedsec.WhyMyCmdOpened", T("Çıkış"), Cik);
                    else if (kalan.Count == 0) son(); else Sor(T("Bazı dosyalar silinemedi"), string.Join("\n", kalan), T("Çıkış"), son);
                });
            }) { IsBackground = true };
            is1.Start();
        }

        Mutex anaMutex;

        /// Nöbetçiye "ben buradayım" der; o uyur. Program kapanınca ya da çökünce kilit kendiliğinden bırakılır.
        void NobetiDevral()
        {
            anaMutex = new Mutex(false, Program.Ad + ".Ana");
            try { anaMutex.WaitOne(3000); } catch (AbandonedMutexException) { }
            using (var e = new EventWaitHandle(false, EventResetMode.AutoReset, Program.Ad + ".Izliyor")) e.Set();
        }

        /// Kapalıyken kaydedilenleri listeye katar.
        void NobetcidenAl(bool haberVer)
        {
            string alinan = Path.Combine(NobetciKur.Kayitlar, "alinan.jsonl");
            var gelen = Kayit.NobetcidenAl(NobetciKur.Kayitlar);
            double dk = NobetciKur.SureAl();
            foreach (var t in ayar.Takipler) t.IzlenenDk = Math.Min((DateTime.Now - t.Zaman).TotalMinutes, t.IzlenenDk + dk);
            if (dk > 0 && ayar.Takipler.Count > 0) ayar.Yaz();
            var tekler = Kayit.Birlestir(gelen, olaylar);
            foreach (var o in tekler) { o.Yazildi = false; Kayit.Yaz(o); }
            olaylar.AddRange(tekler);
            olaylar.Sort((a, b) => a.Zaman.CompareTo(b.Zaman));
            // hepsi diske yazılmadan nöbetçinin kopyası silinmez
            if (File.Exists(alinan) && olaylar.All(o => o.Yazildi || !o.Nobetci) && (gelen.Count > 0 || new FileInfo(alinan).Length == 0)) try { File.Delete(alinan); } catch (IOException e) { Kayit.Hata("nöbetçi kaydı", e); }
            if (tekler.Count == 0) return;
            Yenile();
            int yeni = tekler.Count(o => !ayar.Susturulan.Contains(o.Anahtar));
            if (haberVer && ayar.Bildirim && yeni > 0)
                bildirim.Haber(T("Kapalıyken {0} siyah pencere geldi", yeni), T("Nöbetçi kaydetti, listede görebilirsin."));
        }

        void NobetciAyarla(bool ac)
        {
            var is1 = new Thread(() =>
            {
                bool oldu = ac ? NobetciKur.Ac() : NobetciKur.Kapat();
                Ekranda(() =>
                {
                    AyarlariGoster();
                    if (denetimler != null) KontrolEt();
                    if (secili != null && secili.Denetleme == null) CozumYaz();
                    if (!oldu) Sor(ac ? T("Nöbetçi açılamadı") : T("Nöbetçi kapatılamadı"), T("Ayrıntı kayıt klasöründeki hata.txt dosyasında. Virüs programı engellemiş olabilir."), T("Tamam"), null);
                });
            }) { IsBackground = true };
            is1.Start();
        }
    }
}
