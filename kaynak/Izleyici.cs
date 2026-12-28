using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Wymcmd
{
    class Surec
    {
        public int Pid, UstPid;
        public string Ad = "", Yol = "", Komut = "";
        public long Anahtar;    // her sürece özel, sonra açılanınki daha büyük
        public DateTime Basla;
        public DateTime? Bitis;
        public int? CikisKodu;
        public Surec Ust;
        public bool Eski;       // wymcmd açılmadan önce de çalışıyordu
        public bool Klasik;     // eski tip (belki gizli) konsol penceresi var, Terminal'de değil
        public bool Terminalde; // Terminal için pencere hazırlandı
        public IntPtr Tutamak;  // bitiş kodunu okuyabilmek için açık tutulur
        public Olay Olay;       // bu sürecin açtığı pencere
    }

    /// Çalışan programları sık aralıkla izler; ekrana gelen konsol pencerelerini sahibine bağlar.
    class Izleyici
    {
        public static int Aralik = 20; // ms; nöbetçi daha seyrek bakar
        readonly object kilit = new object();
        readonly Dictionary<int, Surec> canli = new Dictionary<int, Surec>();
        readonly List<Surec> olenler = new List<Surec>();
        readonly List<Surec> bekleyenTerminal = new List<Surec>();
        readonly List<Surec> kesinler = new List<Surec>(); // sahibi pencereden kesin öğrenilen, Terminal eşi beklenenler
        public static bool TamListe = false;                       // eski Windows yolunu denemek için
        readonly Dictionary<IntPtr, int> konsollar = new Dictionary<IntPtr, int>();
        readonly Dictionary<IntPtr, DateTime> dogan = new Dictionary<IntPtr, DateTime>(); // izlerken açılan, henüz görünmemiş konsol pencereleri
        readonly HashSet<IntPtr> yeniTerminaller = new HashSet<IntPtr>(); // izlerken doğan Terminal pencereleri
        readonly AutoResetEvent uyan = new AutoResetEvent(false);
        IntPtr tampon = Marshal.AllocHGlobal(1 << 18);
        int boy = 1 << 18;
        Thread dongu, kancalar;
        volatile bool dur, durak;
        long sonIz;
        bool hafif;
        bool ilk = true;
        uint kancaThread;
        WinEventProc kanca;

        public event Action<Olay> Acildi;
        public event Action<Olay> Kapandi;

        public void Baslat()
        {
            int gerek;
            int d;
            while ((d = NtQuerySystemInformation(252, tampon, boy, out gerek)) == unchecked((int)0xC0000004))
            {
                boy *= 2;
                tampon = Marshal.ReAllocHGlobal(tampon, (IntPtr)boy);
            }
            hafif = !TamListe && d == 0;
            Tara();
            ilk = false;
            var t = dongu = new Thread(Dongu) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            t.Start();
            var k = kancalar = new Thread(KancaDongusu) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            k.Start();
        }

        public void Durdur()
        {
            dur = true;
            uyan.Set();
            if (kancaThread != 0) PostThreadMessage(kancaThread, 0x12, IntPtr.Zero, IntPtr.Zero);
            if (!dongu.Join(5000) | !kancalar.Join(5000)) return;
            lock (kilit)
            {
                foreach (var s in canli.Values) if (s.Tutamak != IntPtr.Zero) { CloseHandle(s.Tutamak); s.Tutamak = IntPtr.Zero; }
                canli.Clear();
                Marshal.FreeHGlobal(tampon);
                tampon = IntPtr.Zero;
            }
        }

        void Dongu()
        {
            while (!dur)
            {
                uyan.WaitOne(durak ? 1000 : hafif ? Aralik : 100);
                if (durak) continue;
                try { Tara(); }
                catch (Exception e) { Kayit.Hata("tarama", e); }
            }
        }

        public bool Duraklatildi
        {
            get { return durak; }
            set
            {
                if (durak == value) return;
                if (!value) lock (kilit) { ilk = true; try { Tara(); } finally { ilk = false; } } // arada açılanlar sayılmaz
                durak = value;
            }
        }

        // ---- süreç listesi ----

        void Tara()
        {
            var acilan = new List<Olay>();
            var kapanan = new List<Olay>();
            lock (kilit)
            {
                if (tampon == IntPtr.Zero) return;
                int gerek, sonuc;
                while ((sonuc = NtQuerySystemInformation(hafif ? 252 : 5, tampon, boy, out gerek)) == unchecked((int)0xC0000004))
                {
                    boy = Math.Max(gerek, boy) + (1 << 18);
                    tampon = Marshal.ReAllocHGlobal(tampon, (IntPtr)boy);
                }
                if (sonuc != 0) return;

                // Yeni Windows'ta hafif liste (0,02 ms), eskisinde tam liste (5 ms) okunur; alanların yeri farklı.
                int yPid = hafif ? 8 : 80, yUst = hafif ? 16 : 88, yAnahtar = hafif ? 24 : 32, yAd = hafif ? 32 : 56;
                long iz = 17, k = 0;
                while (true)
                {
                    IntPtr p = new IntPtr(tampon.ToInt64() + k);
                    unchecked { iz = (iz * 31 + Marshal.ReadInt64(p, yAnahtar)) * 31 + Marshal.ReadInt64(p, yPid); }
                    int n = Marshal.ReadInt32(p, 0);
                    if (n == 0) break;
                    k += n;
                }
                if (iz == sonIz && bekleyenTerminal.Count == 0 && !ilk) return; // hiçbir şey değişmedi
                sonIz = iz;

                var gorulen = new HashSet<int>();
                var yeniler = new List<Surec>();
                long konum = 0;
                while (true)
                {
                    IntPtr p = new IntPtr(tampon.ToInt64() + konum);
                    int pid = (int)Marshal.ReadInt64(p, yPid);
                    long anahtar = Marshal.ReadInt64(p, yAnahtar);
                    if (pid > 4)
                    {
                        gorulen.Add(pid);
                        Surec var;
                        if (canli.TryGetValue(pid, out var) && var.Anahtar != anahtar) { Oldu(var, kapanan); var = null; }
                        if (var == null)
                        {
                            int uz = (ushort)Marshal.ReadInt16(p, yAd);
                            IntPtr metin = Marshal.ReadIntPtr(p, yAd + 8);
                            var s = new Surec
                            {
                                Pid = pid,
                                UstPid = (int)Marshal.ReadInt64(p, yUst),
                                Anahtar = anahtar,
                                Basla = hafif ? (ilk ? DateTime.MinValue : DateTime.Now) : DateTime.FromFileTime(anahtar),
                                Eski = ilk,
                                Ad = metin == IntPtr.Zero ? "" : Marshal.PtrToStringUni(metin, uz / 2)
                            };
                            Ayrinti(s);
                            canli[pid] = s;
                            yeniler.Add(s);
                        }
                    }
                    int sonraki = Marshal.ReadInt32(p, 0);
                    if (sonraki == 0) break;
                    konum += sonraki;
                }

                foreach (var s in yeniler) UstBagla(s);

                foreach (var s in new List<Surec>(canli.Values))
                    if (!gorulen.Contains(s.Pid)) Oldu(s, kapanan);

                foreach (var s in yeniler)
                    if (!s.Eski && Es(s.Ad, "OpenConsole.exe") && s.Komut.IndexOf("-Embedding", StringComparison.OrdinalIgnoreCase) >= 0)
                        bekleyenTerminal.Add(s);
                TerminalleriEsle(acilan);

                kesinler.RemoveAll(s => (DateTime.Now - s.Basla).TotalSeconds > 30);
                olenler.RemoveAll(s => (DateTime.Now - s.Bitis.Value).TotalSeconds > 60);
            }
            foreach (var o in acilan) if (Acildi != null) Acildi(o);
            foreach (var o in kapanan) if (Kapandi != null) Kapandi(o);
        }

        void Oldu(Surec s, List<Olay> kapanan)
        {
            s.Bitis = DateTime.Now;
            canli.Remove(s.Pid);
            olenler.Add(s);
            if (s.Tutamak != IntPtr.Zero)
            {
                int kod;
                if (GetExitCodeProcess(s.Tutamak, out kod)) s.CikisKodu = kod;
                CloseHandle(s.Tutamak);
                s.Tutamak = IntPtr.Zero;
            }
            if (s.Olay != null) { s.Olay.CikisKodu = s.CikisKodu; s.Olay.Bitis = s.Bitis; kapanan.Add(s.Olay); }
        }

        void UstBagla(Surec s)
        {
            Surec u;
            if (canli.TryGetValue(s.UstPid, out u) && u != s && u.Anahtar <= s.Anahtar) { s.Ust = u; return; }
            for (int i = olenler.Count - 1; i >= 0; i--)
                if (olenler[i].Pid == s.UstPid && olenler[i].Anahtar <= s.Anahtar) { s.Ust = olenler[i]; return; }
        }

        /// Windows 11'de konsol, Windows Terminal'e devredilir: OpenConsole açılır. Sahibi normalde
        /// PseudoConsoleWindow penceresinden kesin öğrenilir (PencereOlayi). Pencere kaçırılırsa yedek yol:
        /// OpenConsole'dan hemen önce doğan conhost'un üstü.
        void TerminalleriEsle(List<Olay> acilan)
        {
            for (int i = bekleyenTerminal.Count - 1; i >= 0; i--)
            {
                var t = bekleyenTerminal[i];
                if ((DateTime.Now - t.Basla).TotalSeconds < 3) continue; // Terminal penceresi yavaş makinede geç gelir
                int e = kesinler.FindIndex(x => x.Anahtar < t.Anahtar && (t.Basla - x.Basla).TotalSeconds < 10);
                if (e >= 0) { kesinler.RemoveAt(e); bekleyenTerminal.RemoveAt(i); continue; }
                // pencere oluştu ama görünemeden kapandıysa sahibi yine bellidir
                Surec yarim = null;
                foreach (var kaynak in new IEnumerable<Surec>[] { canli.Values, olenler })
                    foreach (var c in kaynak)
                        if (c.Terminalde && c.Olay == null && !c.Eski && c.Anahtar < t.Anahtar && (t.Basla - c.Basla).TotalSeconds < 10
                            && (yarim == null || c.Anahtar > yarim.Anahtar)) yarim = c;
                if (yarim != null) { OlayAc(yarim, acilan); bekleyenTerminal.RemoveAt(i); continue; }
                Surec aday = null;
                foreach (var kaynak in new IEnumerable<Surec>[] { canli.Values, olenler })
                    foreach (var c in kaynak)
                        if (Es(c.Ad, "conhost.exe") && !c.Eski && c.Ust != null && c.Ust.Olay == null && !c.Klasik && !c.Ust.Klasik
                            && c.Anahtar <= t.Anahtar && (t.Basla - c.Basla).TotalSeconds < 5
                            && c.Komut.IndexOf("--headless", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            if (aday == null || c.Anahtar > aday.Anahtar) aday = c;
                        }
                if (aday != null)
                {
                    int once = acilan.Count;
                    OlayAc(aday.Ust, acilan);
                    if (acilan.Count > once) acilan[once].SahipTahmin = true; // pencerenin kendisi görülmedi; tek aday da olsa kesin denemez
                }
                if (aday != null || (DateTime.Now - t.Basla).TotalSeconds > 6) bekleyenTerminal.RemoveAt(i);
            }
        }

        void OlayAc(Surec s, List<Olay> acilan)
        {
            if (s == null || s.Olay != null || s.Eski) return;
            var o = new Olay { Surec = s, Zaman = s.Basla, Bitis = s.Bitis, CikisKodu = s.CikisKodu };
            s.Olay = o;
            acilan.Add(o);
        }

        /// Pencere sahibinin altında çalışan diğer programlar.
        public List<string> Icindekiler(Surec kok)
        {
            var sonuc = new List<string>();
            lock (kilit)
            {
                var hepsi = new List<Surec>(olenler);
                hepsi.AddRange(canli.Values);
                hepsi.Sort((a, b) => a.Anahtar.CompareTo(b.Anahtar));
                foreach (var s in hepsi)
                {
                    if (Es(s.Ad, "conhost.exe") || Es(s.Ad, "OpenConsole.exe")) continue;
                    for (var u = s.Ust; u != null; u = u.Ust)
                        if (u == kok) { sonuc.Add(s.Komut != "" ? s.Komut : s.Ad); break; }
                    if (sonuc.Count >= 20) break;
                }
            }
            return sonuc;
        }

        // ---- pencere olayları ----

        void KancaDongusu()
        {
            MSG m;
            PeekMessage(out m, IntPtr.Zero, 0, 0, 0); // kapanma iletisi kaybolmasın diye kuyruk önce kurulur
            kancaThread = GetCurrentThreadId();
            kanca = PencereOlayi;
            IntPtr k1 = SetWinEventHook(0x8000, 0x8002, IntPtr.Zero, kanca, 0, 0, 0); // oluştu, yok oldu, göründü
            IntPtr k2 = SetWinEventHook(0x4006, 0x4006, IntPtr.Zero, kanca, 0, 0, 0); // konsolda program başladı
            if (k1 == IntPtr.Zero) Kayit.Hata("kanca", new InvalidOperationException("Pencere olayları dinlenemiyor"));
            while (!dur && GetMessage(out m, IntPtr.Zero, 0, 0) > 0) DispatchMessage(ref m);
            if (k1 != IntPtr.Zero) UnhookWinEvent(k1);
            if (k2 != IntPtr.Zero) UnhookWinEvent(k2);
        }

        void PencereOlayi(IntPtr h, uint olay, IntPtr pencere, int nesne, int cocuk, uint thread, uint zaman)
        {
            try
            {
                if (olay == 0x4006) { uyan.Set(); return; }
                if (nesne != 0 || pencere == IntPtr.Zero) return;
                if (olay == 0x8001) { konsollar.Remove(pencere); dogan.Remove(pencere); yeniTerminaller.Remove(pencere); return; }

                var sinif = new StringBuilder(64);
                GetClassName(pencere, sinif, 64);
                if (sinif.ToString() == "CASCADIA_HOSTING_WINDOW_CLASS") { if (olay == 0x8000) yeniTerminaller.Add(pencere); return; }
                bool terminal = sinif.ToString() == "PseudoConsoleWindow";
                bool konsol = terminal || sinif.ToString() == "ConsoleWindowClass";
                if (!konsol && !konsollar.ContainsKey(pencere)) return;
                uint pid;
                GetWindowThreadProcessId(pencere, out pid);
                if (pid != 0) konsollar[pencere] = (int)pid;
                if (olay == 0x8000) { if (!durak) dogan[pencere] = DateTime.Now; Isaretle((int)pid, terminal); return; }

                int sahip;
                if (konsollar.TryGetValue(pencere, out sahip)) 
                {
                    DateTime dogdu;
                    bool taze = dogan.TryGetValue(pencere, out dogdu) && (DateTime.Now - dogdu).TotalSeconds < 5;
                    dogan.Remove(pencere);
                    IntPtr dis = terminal ? GetAncestor(pencere, 3) : pencere;
                    // önceden açık bir Terminal'e sekme olarak geldiyse pencereye dokunulmaz
                    KonsolGorundu(sahip, terminal, terminal && !yeniTerminaller.Contains(dis) ? IntPtr.Zero : dis, taze ? pencere : IntPtr.Zero);
                }
            }
            catch (Exception e) { Kayit.Hata("pencere", e); }
        }

        void Isaretle(int pid, bool terminal)
        {
            if (durak) return;
            Tara();
            lock (kilit)
            {
                Surec s;
                if (!canli.TryGetValue(pid, out s)) return;
                if (Es(s.Ad, "OpenConsole.exe")) return; // sahibi henüz yazılmamış
                if (terminal) s.Terminalde = true; else s.Klasik = true;
            }
        }

        /// yeniPencere: izlerken açıldıysa pencerenin kendisi. Sahibi listeye giremeden kapandıysa pencere yine de "bilinmiyor" diye yazılır.
        void KonsolGorundu(int pid, bool terminal, IntPtr dis, IntPtr yeniPencere)
        {
            if (durak) return;
            Tara();
            var acilan = new List<Olay>();
            lock (kilit)
            {
                Surec s;
                if (!canli.TryGetValue(pid, out s))
                    s = olenler.FindLast(x => x.Pid == pid);
                if (s == null && yeniPencere != IntPtr.Zero)
                {
                    var b = new StringBuilder(512);
                    GetWindowText(yeniPencere, b, 512);
                    var an = DateTime.Now;
                    s = new Surec { Pid = pid, Ad = "?", Komut = b.ToString(), Basla = an, Bitis = an, Anahtar = long.MaxValue };
                }
                if (s != null && Es(s.Ad, "conhost.exe")) s = s.Ust;
                if (s != null && Es(s.Ad, "OpenConsole.exe")) s = null;
                OlayAc(s, acilan);
                if (acilan.Count > 0) acilan[0].Pencere = dis;
                if (terminal && acilan.Count > 0) kesinler.Add(s);
            }
            foreach (var o in acilan)
            {
                if (Acildi != null) Acildi(o);
                if (o.Bitis != null && Kapandi != null) Kapandi(o);
            }
        }

        public enum Son { Oldu, Korunuyor, Olmadi }

        /// Kapanınca Windows'u düşüren ya da yarıda kalırsa bilgisayarı bozabilecek programlar; içinde bunlardan biri çalışan pencere sonlandırılmaz.
        static readonly HashSet<string> Korunanlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "smss.exe", "csrss.exe", "wininit.exe", "winlogon.exe", "services.exe", "lsass.exe", "lsaiso.exe", "svchost.exe", "dwm.exe", "explorer.exe", "fontdrvhost.exe", "sihost.exe", "taskhostw.exe", "ctfmon.exe", "WindowsTerminal.exe",
            "msiexec.exe", "TrustedInstaller.exe", "TiWorker.exe", "dism.exe", "DismHost.exe", "sfc.exe", "chkdsk.exe", "autochk.exe", "format.com", "diskpart.exe", "defrag.exe", "wusa.exe", "wuauclt.exe", "setuphost.exe", "bcdedit.exe", "bcdboot.exe", "bootrec.exe", "reagentc.exe", "manage-bde.exe", "vssadmin.exe", "wbadmin.exe", "convert.exe" };
        public static bool Korunan(string ad) { return Korunanlar.Contains(ad) || ad.StartsWith("wymcmd", StringComparison.OrdinalIgnoreCase); }

        static bool Korunur(Surec s)
        {
            bool kritik;
            return Korunan(s.Ad) || s.Pid == System.Diagnostics.Process.GetCurrentProcess().Id || (s.Tutamak != IntPtr.Zero && IsProcessCritical(s.Tutamak, out kritik) && kritik);
        }

        List<Surec> Altlari(Surec kok)
        {
            var l = new List<Surec>();
            foreach (var s in canli.Values)
                for (var u = s.Ust; u != null; u = u.Ust) if (u == kok) { l.Add(s); break; }
            return l;
        }

        /// Pencerenin programını ve onun açtıklarını sonlandırır. Numara tutulduğu için başka bir programa denk gelmez.
        public Son Sonlandir(Surec kok)
        {
            Tara();
            lock (kilit)
            {
                if (kok == null || kok.Bitis != null || kok.Tutamak == IntPtr.Zero) return Son.Olmadi;
                if (Korunur(kok) || Altlari(kok).Exists(Korunur)) return Son.Korunuyor;
                if (!Bitir(kok)) return Son.Olmadi;
            }
            // önce kök kapandı, yenisini açamaz; bu sırada doğmuş olanlar için yeniden bakılır
            for (int i = 0; i < 5; i++)
            {
                Tara();
                lock (kilit)
                {
                    var l = Altlari(kok).FindAll(s => !Korunur(s));
                    if (l.Count == 0) break;
                    foreach (var s in l) Bitir(s);
                }
                Thread.Sleep(20);
            }
            return Son.Oldu;
        }

        static bool Bitir(Surec s)
        {
            if (s.Tutamak == IntPtr.Zero) return false;
            IntPtr h = OpenProcess(1, false, s.Pid);
            if (h == IntPtr.Zero) return false;
            try { return TerminateProcess(h, 1); } finally { CloseHandle(h); }
        }

        /// Pencereyi küçültür; öndeyse Windows önceki programa döner.
        public static void Kucult(IntPtr pencere)
        {
            if (pencere != IntPtr.Zero && IsWindow(pencere)) ShowWindowAsync(pencere, GetForegroundWindow() == pencere ? 6 : 7);
        }

        // ---- yardımcılar ----

        public static bool Es(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        static void Ayrinti(Surec s)
        {
            IntPtr h = OpenProcess(0x1000, false, s.Pid);
            if (h == IntPtr.Zero) return;
            try
            {
                var yol = new StringBuilder(2048);
                int n = yol.Capacity;
                if (QueryFullProcessImageName(h, 0, yol, ref n)) s.Yol = yol.ToString();
                long basla, x, y, z;
                if (GetProcessTimes(h, out basla, out x, out y, out z)) s.Basla = DateTime.FromFileTime(basla);
                int gerek;
                NtQueryInformationProcess(h, 60, IntPtr.Zero, 0, out gerek);
                if (gerek <= 0) return;
                IntPtr b = Marshal.AllocHGlobal(gerek);
                try
                {
                    if (NtQueryInformationProcess(h, 60, b, gerek, out gerek) == 0)
                    {
                        IntPtr m = Marshal.ReadIntPtr(b, 8);
                        if (m != IntPtr.Zero)
                            s.Komut = Marshal.PtrToStringUni(m, (ushort)Marshal.ReadInt16(b) / 2).Trim('\0', ' ');
                    }
                }
                finally { Marshal.FreeHGlobal(b); }
            }
            finally { if (s.Eski) CloseHandle(h); else s.Tutamak = h; }
        }

        delegate void WinEventProc(IntPtr h, uint olay, IntPtr pencere, int nesne, int cocuk, uint thread, uint zaman);
        [StructLayout(LayoutKind.Sequential)]
        struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; public uint o; }

        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int sinif, IntPtr b, int boy, out int gerek);
        [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr h, int sinif, IntPtr b, int boy, out int gerek);
        [DllImport("kernel32.dll")] static extern bool IsProcessCritical(IntPtr h, out bool kritik);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, int kod);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int erisim, bool miras, int pid);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h, out long basla, out long bitis, out long cekirdek, out long kullanici);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int kod);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int b, StringBuilder s, ref int n);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint ilk, uint son, IntPtr mod, WinEventProc p, uint pid, uint tid, uint b);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, IntPtr h, uint a, uint b, uint al);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint tur);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int komut);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    }
}
