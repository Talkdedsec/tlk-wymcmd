using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;

[assembly: AssemblyTitle("wymcmd nöbetçisi")]
[assembly: AssemblyProduct("wymcmd")]
[assembly: AssemblyCompany("Talkdedsec")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace Wymcmd
{
    /// Ekransız kaydedici. wymcmd açıkken uyur, kapanınca (çökse bile) devralır.
    /// Adını bulunduğu klasörden alır; wymcmd ile aynı ada sahip mutex ve olaylarla haberleşir.
    static class Nobetci
    {
        static readonly object kilit = new object();
        static readonly List<Olay> acik = new List<Olay>();
        static Timer toparla;

        static void Main()
        {
            string ad = Path.GetFileName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
            bool yeni;
            using (var tek = new Mutex(true, ad + ".Nobetci", out yeni))
            using (var dur = new EventWaitHandle(false, EventResetMode.AutoReset, ad + ".NobetciDur"))
            using (var geldi = new EventWaitHandle(false, EventResetMode.AutoReset, ad + ".Izliyor"))
            using (var ana = new Mutex(false, ad + ".Ana"))
            {
                if (!yeni) return;
                AppDomain.CurrentDomain.UnhandledException += (g, e) => Kayit.Hata("nöbetçi", e.ExceptionObject as Exception);
                Izleyici.Aralik = 100;
                toparla = new Timer(_ => Toparla());
                try { Kayit.Kirp(); } catch (Exception e) { Kayit.Hata("kırpma", e); }

                while (true)
                {
                    // wymcmd açık olduğu sürece burada uyur, işlemci harcamaz
                    int i;
                    try { i = WaitHandle.WaitAny(new WaitHandle[] { dur, ana }); }
                    catch (AbandonedMutexException) { i = 1; }
                    if (i == 0) return;
                    ana.ReleaseMutex();

                    var z = new Izleyici();
                    z.Acildi += Acildi;
                    z.Kapandi += o => { lock (kilit) if (acik.Remove(o)) Yaz(o, z); };
                    z.Baslat();
                    toparla.Change(3000, Timeout.Infinite);
                    var saat = Stopwatch.StartNew();
                    do
                    {
                        i = WaitHandle.WaitAny(new WaitHandle[] { dur, geldi }, 30 * 60 * 1000);
                        SureYaz(saat.Elapsed.TotalMinutes);
                        saat.Restart();
                    } while (i == WaitHandle.WaitTimeout);
                    z.Durdur();
                    lock (kilit) acik.Clear();
                    toparla.Change(500, Timeout.Infinite);
                    if (i == 0) return;
                }
            }
        }

        static void Acildi(Olay o)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { Cozucu.Coz(o); }
                catch (Exception e) { Kayit.Hata("çözme", e); o.Ne = o.Surec.Ad; o.Kim = "Bilinmiyor"; o.Tur = "bilinmiyor"; o.Baslik = "Bilinmiyor: " + o.Ne; }
                o.Nobetci = true;
                lock (kilit)
                {
                    if (o.Bitis == null) acik.Add(o);
                    Yaz(o, null);
                }
                toparla.Change(5000, Timeout.Infinite);
            });
        }

        static void Yaz(Olay o, Izleyici z)
        {
            if (o.Bitis != null) o.Sure = Math.Max(0, (o.Bitis.Value - o.Zaman).TotalSeconds);
            if (z != null) o.Icinde = z.Icindekiler(o.Surec);
            Kayit.Satir(o);
        }

        /// Çözüm takibi, nöbetçinin izlediği süreyi de saysın diye.
        static void SureYaz(double dk)
        {
            try { Directory.CreateDirectory(Kayit.Klasor); File.AppendAllText(Path.Combine(Kayit.Klasor, "sure.txt"), dk.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "\n"); }
            catch (IOException) { }
        }

        /// İş bitince belleği Windows'a geri verir.
        static void Toparla()
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            SetProcessWorkingSetSize(new IntPtr(-1), new IntPtr(-1), new IntPtr(-1));
        }

        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr h, IntPtr en, IntPtr cok);
    }
}
