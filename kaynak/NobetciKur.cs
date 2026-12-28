using System;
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
                using (var k = Registry.CurrentUser.OpenSubKey(Onay)) { var b = k == null ? null : k.GetValue(KayitAdi) as byte[]; return b == null || b.Length == 0 || (b[0] & 1) == 0; }
            }
        }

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
                using (var k = Registry.CurrentUser.OpenSubKey(Onay, true)) if (k != null) k.DeleteValue(KayitAdi, false);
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
                using (var k = Registry.CurrentUser.OpenSubKey(Onay, true)) if (k != null) k.DeleteValue(KayitAdi, false);
                Durdur();
                File.Delete(Exe);
                File.Delete(Exe + ".config");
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

    partial class Ana
    {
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
            if (gelen.Count == 0) { if (File.Exists(alinan)) try { File.Delete(alinan); } catch (IOException) { } return; }

            // aynı pencerenin açılış ve kapanış satırı varsa sonuncusu geçerli
            var tekler = gelen.GroupBy(o => o.Zaman.Ticks + o.Komut).Select(g => g.Last())
                .Where(o => !olaylar.Any(x => x.Komut == o.Komut && Math.Abs((x.Zaman - o.Zaman).TotalMilliseconds) < 50)).ToList();
            foreach (var o in tekler) { o.Yazildi = false; Kayit.Yaz(o); }
            olaylar.AddRange(tekler);
            olaylar.Sort((a, b) => a.Zaman.CompareTo(b.Zaman));
            try { File.Delete(alinan); } catch (IOException e) { Kayit.Hata("nöbetçi kaydı", e); }
            if (tekler.Count == 0) return;
            Yenile();
            int yeni = tekler.Count(o => !ayar.Susturulan.Contains(o.Anahtar));
            if (haberVer && ayar.Bildirim && yeni > 0)
                bildirim.Haber("Kapalıyken " + yeni + " siyah pencere geldi", "Nöbetçi kaydetti, listede görebilirsin.");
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
                    if (!oldu) Sor(ac ? "Nöbetçi açılamadı" : "Nöbetçi kapatılamadı", "Ayrıntı kayıt klasöründeki hata.txt dosyasında. Virüs programı engellemiş olabilir.", "Tamam", null);
                });
            }) { IsBackground = true };
            is1.Start();
        }
    }
}
