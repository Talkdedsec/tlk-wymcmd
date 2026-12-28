using System;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;

namespace Wymcmd
{
    /// Windows'un kendi görev geçmişi: hangi görevin hangi programı hangi numarayla başlattığını yazar.
    /// Çoğu bilgisayarda kapalı gelir; açıksa program çalışmıyorken gelenler de buradan bulunur.
    static class Gunluk
    {
        public const string Ad = "Microsoft-Windows-TaskScheduler/Operational";

        public class Baslama { public string Gorev = "", Program = ""; public int Pid; public DateTime Zaman; public int? Kod; }

        static DateTime bakildi;
        static bool acik;

        public static bool Acik
        {
            get
            {
                if ((DateTime.Now - bakildi).TotalSeconds < 60) return acik;
                bakildi = DateTime.Now;
                try { using (var a = new EventLogConfiguration(Ad)) acik = a.IsEnabled; }
                catch (Exception) { acik = false; }
                return acik;
            }
        }

        public static void Unut() { bakildi = DateTime.MinValue; }

        /// Bu numarayla, bu sırada başlatılan görev; günlük kapalıysa ya da bulunamazsa null.
        public static string GorevBul(int pid, DateTime zaman)
        {
            if (!Acik) return null;
            return Sec(Oku(TimeSpan.FromMinutes(2), false), pid, zaman);
        }

        /// Numaralar yeniden kullanıldığı için saat de yakın olmalı.
        public static string Sec(List<Baslama> l, int pid, DateTime zaman)
        {
            string g = null;
            double en = 10;
            foreach (var b in l)
            {
                double f = Math.Abs((b.Zaman - zaman).TotalSeconds);
                if (b.Pid == pid && f < en) { en = f; g = b.Gorev; }
            }
            return g;
        }

        /// Günlüğü yeniden eskiye okur; süre dolunca Windows o an arıyor olsa bile bırakır. Sonuna kadar gelindiyse true.
        /// al false dönerse durur. Süre dolduktan sonra al bir daha çağrılmaz.
        public static bool Tara(string gunluk, string sorgu, double saniye, Func<EventRecord, bool> al)
        {
            var kilit = new object();
            bool dur = false;
            Exception hata = null;
            EventLogReader okur = null;
            var kol = new Thread(() =>
            {
                try
                {
                    using (var r = new EventLogReader(new EventLogQuery(gunluk, PathType.LogName, sorgu) { ReverseDirection = true }))
                    {
                        lock (kilit) okur = r;
                        for (var e = r.ReadEvent(); e != null; e = r.ReadEvent())
                            using (e) lock (kilit) if (dur || !al(e)) return;
                    }
                }
                catch (Exception e) { hata = e; }
            }) { IsBackground = true };
            kol.Start();
            if (!kol.Join(TimeSpan.FromSeconds(saniye)))
            {
                lock (kilit) dur = true;
                try { if (okur != null) okur.CancelReading(); } catch (Exception) { }
                return false;
            }
            if (hata != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(hata).Throw();
            return true;
        }

        /// 129: program başlatıldı (görev, program, numara). 201: bitti (görev, .., .., kod, numara).
        public static List<Baslama> Oku(TimeSpan sure, bool kodlar)
        {
            var l = new List<Baslama>();
            var kod = new List<KeyValuePair<int, KeyValuePair<DateTime, int>>>();
            string sorgu = "*[System[(EventID=129" + (kodlar ? " or EventID=201" : "") + ") and TimeCreated[timediff(@SystemTime) <= " + (long)sure.TotalMilliseconds + "]]]";
            try
            {
                Tara(Ad, sorgu, 15, e =>
                        {
                            var p = e.Properties;
                            if (e.TimeCreated == null) return true;
                            if (e.Id == 129 && p.Count >= 3)
                                l.Add(new Baslama { Gorev = Convert.ToString(p[0].Value), Program = Convert.ToString(p[1].Value), Pid = unchecked((int)Convert.ToInt64(p[2].Value)), Zaman = e.TimeCreated.Value });
                            else if (e.Id == 201 && p.Count >= 5)
                            {
                                kod.Add(new KeyValuePair<int, KeyValuePair<DateTime, int>>(unchecked((int)Convert.ToInt64(p[4].Value)), new KeyValuePair<DateTime, int>(e.TimeCreated.Value, unchecked((int)Convert.ToInt64(p[3].Value)))));
                            }
                            return l.Count < 20000;
                        });
            }
            catch (Exception e) { Kayit.Hata("görev geçmişi", e); }
            // yeniden eskiye okundu ki sınıra gelinirse son günler kalsın; eşleştirme eskiden yeniye yapılır
            l.Reverse();
            kod.Reverse();
            KodlariBagla(l, kod);
            return l;
        }

        public static void KodlariBagla(List<Baslama> l, List<KeyValuePair<int, KeyValuePair<DateTime, int>>> kod)
        {
            var acik = new Dictionary<int, Baslama>();
            int i = 0;
            foreach (var k in kod)
            {
                for (; i < l.Count && l[i].Zaman <= k.Value.Key; i++) acik[l[i].Pid] = l[i];
                Baslama b;
                if (acik.TryGetValue(k.Key, out b)) { b.Kod = k.Value.Value; acik.Remove(k.Key); }
            }
        }

        /// Son 7 günde görevlerin açtığı, siyah pencere gösterebilecek programlar.
        public static List<Olay> Gecmis()
        {
            var gorevler = new Dictionary<string, Olay>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in Adaylar.Bul()) if (a.GorevYol != "") gorevler[a.GorevYol] = a;
            var l = new List<Olay>();
            foreach (var b in Oku(TimeSpan.FromDays(7), true))
            {
                Olay a;
                if (!gorevler.TryGetValue(b.Gorev, out a) || !Adaylar.KonsolMu(Adaylar.Coz(b.Program))) continue;
                l.Add(new Olay
                {
                    Tur = "gorev", Baslik = a.Baslik, GorevYol = a.GorevYol,
                    Komut = Izleyici.Es(Adaylar.Coz(b.Program), a.Dosya) ? a.Komut : b.Program, // görev sonradan değişmişse yalnız günlükte yazan bilinir
                    Dosya = a.Dosya, Ne = Path.GetFileName(b.Program),
                    Zaman = b.Zaman, Pid = b.Pid, CikisKodu = b.Kod, Uyari = a.Uyari, Kanit = "gunluk", Gecmis = true
                });
            }
            return l;
        }
    }
}
