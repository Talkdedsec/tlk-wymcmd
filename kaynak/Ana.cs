using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Image = System.Windows.Controls.Image;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("wymcmd")]
[assembly: AssemblyProduct("wymcmd")]
[assembly: AssemblyCompany("Talkdedsec")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace Wymcmd
{
    static class Program
    {
        public static string Ad;

        [STAThread]
        static void Main(string[] arg)
        {
            if (arg.Length == 3 && arg[0] == "--gorev") // yönetici onayıyla açılan yardımcı kopya
            {
                Kayit.Yazma = false; // sonuca açık olan kopya görevin kendisinden bakar
                try { if (arg[1] == "gizle" || arg[1] == "goster") Gorev.Yap(arg[1], arg[2]); }
                catch (Exception) { Environment.ExitCode = 1; }
                return;
            }
            int d = Array.IndexOf(arg, "--export");
            if (d >= 0) // ekran açmadan: wymcmd --export pencereler.csv
            {
                Dil.Sec(Ayar.Oku().Dil);
                try { Disa.Yaz(Kayit.Oku(), Path.GetFullPath(arg[d + 1])); }
                catch (Exception e) { Kayit.Hata("dışa aktarma", e); Environment.ExitCode = 1; }
                return;
            }
            // --ad: aynı anda ikinci bir deneme kopyası çalıştırabilmek için
            int i = Array.IndexOf(arg, "--ad");
            string ad = "wymcmd2" + (i >= 0 && i + 1 < arg.Length ? "." + arg[i + 1] : "");
            Ad = ad;
            Izleyici.TamListe = arg.Contains("--tam-liste");
            bool kapat = arg.Contains("--kapat"), yeni;
            using (var tek = new Mutex(true, ad + ".Tek", out yeni))
            using (var goster = new EventWaitHandle(false, EventResetMode.AutoReset, ad + ".Goster"))
            using (var cik = new EventWaitHandle(false, EventResetMode.AutoReset, ad + ".Kapat"))
            {
                if (!yeni && arg.Contains("--bekle")) // dil değişince eski kopyanın kapanması beklenir
                    try { yeni = tek.WaitOne(10000); } catch (AbandonedMutexException) { yeni = true; }
                if (!yeni) { (kapat ? cik : goster).Set(); return; }
                if (kapat) return;
                AppDomain.CurrentDomain.UnhandledException += (g, e) => Kayit.Hata("çökme", e.ExceptionObject as Exception);
                var u = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                u.DispatcherUnhandledException += (g, e) => { Kayit.Hata("ekran", e.Exception); e.Handled = true; };
                Dil.Sec(Ayar.Oku().Dil);
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; // hareketsiz ekran; ekran kartı belleği boşa gitmesin
                u.Resources.MergedDictionaries.Add((ResourceDictionary)Yukle("Stil.xaml"));
                var a = new Ana(!arg.Contains("--gizli"));
                u.SessionEnding += (g, e) => a.Cik();
                Bekle(goster, a.Ac);
                Bekle(cik, a.Cik);
                u.Run();
                GC.KeepAlive(tek);
            }
        }

        static void Bekle(EventWaitHandle h, Action a)
        {
            var d = Dispatcher.CurrentDispatcher;
            new Thread(() => { try { while (h.WaitOne()) d.BeginInvoke(a); } catch (ObjectDisposedException) { } }) { IsBackground = true }.Start();
        }

        public static Stream Kaynak(string ad) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(ad); }
        public static object Yukle(string ad)
        {
            using (var s = new StreamReader(Kaynak(ad), Encoding.UTF8)) return XamlReader.Parse(Dil.Ekran(s.ReadToEnd()));
        }
    }

    // ---- ekrana bağlanan küçük kutular ----

    class Satir
    {
        public string Anahtar { get; set; }
        public string Baslik { get; set; }
        public string Alt { get; set; }
        public string Sag { get; set; }
        public string SagAlt { get; set; }
        public string Simge { get; set; }
        public ImageSource Resim { get; set; }
        public Visibility UyariVar { get; set; }
        public Brush AltRenk { get; set; }
        public Visibility Sessiz { get; set; }
        public Visibility Kucuk { get; set; }
        public Olay Olay;
    }
    class Kalem { public string Yazi { get; set; } public string Sag { get; set; } }
    class Saat { public double Boy { get; set; } public Brush Renk { get; set; } public string Ipucu { get; set; } }
    class Halka
    {
        public string Ad { get; set; }
        public string Rol { get; set; }
        public string Komut { get; set; }
        public Brush Renk { get; set; }
        public Visibility Cizgi { get; set; }
        public Visibility KomutVar { get; set; }
    }

    static class Simge
    {
        static readonly Dictionary<string, ImageSource> onbellek = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        /// Programsa kendi simgesi; değilse tür işareti.
        public static ImageSource Resim(Olay o)
        {
            if (o.Tur != "program" || string.IsNullOrEmpty(o.Dosya)) return null;
            ImageSource r;
            if (onbellek.TryGetValue(o.Dosya, out r)) return r;
            try
            {
                if (File.Exists(o.Dosya))
                    using (var i = Icon.ExtractAssociatedIcon(o.Dosya))
                    {
                        r = Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        r.Freeze();
                    }
            }
            catch (Exception e) { Kayit.Hata("simge", e); }
            return onbellek[o.Dosya] = r;
        }

        public static string Isaret(Olay o)
        {
            if (Resim(o) != null) return "";
            switch (o.Tur)
            {
                case "gorev": return "\uE823";
                case "baslangic": return "\uE7E8";
                case "kontrol": return "\uE9D9";
                case "hizmet": return "\uE912";
                case "kullanici": return "\uE77B";
                case "wmi": return "\uE912";
                case "bilinmiyor": return "\uE9CE";
                default: return "\uE756";
            }
        }
    }

    static class Yazim
    {
        static string T(string s, params object[] a) { return Dil.T(s, a); }

        /// Ekrandaki ad. Program, görev ve hizmet adları olduğu gibi kalır; bizim verdiğimiz adlar seçili dilde yazılır.
        public static string Baslik(Olay o)
        {
            string ad = Cozucu.IsAdi(o.Betik != "" ? o.Betik : o.Komut);
            ad = ad.Substring(ad.LastIndexOf('\\') + 1);
            if (o.Tur == "wmi" && o.Baslik == "Windows yönetim altyapısı") return T("Windows'a çalıştırtılan: {0}", ad);
            if (o.Tur == "kullanici") return T("Masaüstünden açılan: {0}", ad);
            if (o.Tur == "bilinmiyor") return ad == "" || ad == "?" ? T("Çok hızlı kapanan pencere") : T("Bilinmiyor: {0}", ad);
            if (o.Tur == "gorev" && o.GorevYol == "" && o.Baslik.StartsWith("Adı okunamayan görev")) return T("Adı okunamayan görev: {0}", o.Ne);
            return o.Baslik == "Deneme penceresi" || o.Baslik == "Windows yönetim altyapısı" ? T(o.Baslik) : o.Baslik;
        }

        public static string Kim(Olay o)
        {
            if (o.Tur == "kullanici") return T("Sen ya da başlangıç programı (Windows masaüstü)");
            string ad = o.GorevYol != "" ? o.GorevYol : o.GorevTahmin != "" ? T("{0} (tahmin)", o.GorevTahmin) : Baslik(o);
            return TurAdi(o) + ": " + ad;
        }

        public static string Imza(string s)
        {
            if (s == "" || s == Denetim.Yok || s == "Doğrulanamadı" || s == "Geçerli") return s == "" ? "" : T(s);
            return s.Replace("(geçerli)", T("(geçerli)"));
        }

        public static string Uzun(DateTime t) { return t.ToString(Dil.Tr ? "dd.MM.yyyy HH:mm:ss" : "yyyy-MM-dd HH:mm:ss"); }
        public static string Kisa(DateTime t) { return t.ToString(Dil.Tr ? "dd.MM HH:mm" : "MMM d, HH:mm"); }
        public static string Gun(DateTime t) { return t.ToString(Dil.Tr ? "dd.MM" : "MMM d"); }

        public static string Sure(Olay o)
        {
            if (o.Sure == null) return o.Surec != null ? T("açık") : "?";
            double s = o.Sure.Value;
            return s < 60 ? T("{0} sn", s.ToString("0.0")) : s < 3600 ? T("{0} dk", (int)(s / 60)) : T("{0} sa {1} dk", (int)(s / 3600), (int)(s / 60 % 60));
        }

        public static string TurAdi(Olay o)
        {
            switch (o.Tur)
            {
                case "gorev": return T("Zamanlanmış görev");
                case "baslangic": return T("Başlangıç programı");
                case "hizmet": return T("Windows hizmeti");
                case "kullanici": return T("Windows masaüstü");
                case "wmi": return T("Windows yönetim altyapısı");
                case "bilinmiyor": return T("Açan bulunamadı");
                default: return T("Program");
            }
        }

        public static string Once(DateTime t)
        {
            var f = DateTime.Now - t;
            if (f.TotalMinutes < 1) return T("az önce");
            if (f.TotalMinutes < 60) return T("{0} dk önce", (int)f.TotalMinutes);
            if (t.Date == DateTime.Today) return t.ToString("HH:mm");
            if (t.Date == DateTime.Today.AddDays(-1)) return T("dün {0}", t.ToString("HH:mm"));
            return Kisa(t);
        }

        public static string Kisalt(string s, int n) { return s.Length <= n ? s : s.Substring(0, n - 1) + "…"; }

        /// Yalnız adı aratır; komutun kendisi (içinde özel bilgi olabilir) internete gitmez.
        public static string AramaSozu(Olay o)
        {
            if (o.Tur == "kullanici" || o.Tur == "wmi" || o.Tur == "bilinmiyor") return null;
            string dosya = o.Tur == "program" && o.Dosya != "" ? Path.GetFileName(o.Dosya) : "";
            return T("{0} neden siyah pencere açıyor", (o.Baslik + (Izleyici.Es(dosya, o.Baslik) ? "" : " " + dosya)).Trim());
        }

        /// Bakılacak asıl dosya: komutta geçen betik ya da program; Windows'un kendi dosyalarını saymaz.
        public static string Hedef(Olay o)
        {
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            var l = new List<string>();
            if (o.Tur == "program") l.Add(o.Dosya);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(o.Komut, "[A-Za-z]:\\\\[^\"<>|*?]+?\\.\\w{2,4}(?=[\"\\s]|$)")) l.Add(m.Value);
            l.Add(o.Dosya);
            return l.FirstOrDefault(d => d != "" && !d.StartsWith(win, StringComparison.OrdinalIgnoreCase) && File.Exists(d));
        }

        /// Düzenli geliyorsa "yaklaşık 30 dakikada bir" gibi yazar, yoksa null.
        public static string Duzen(IEnumerable<Olay> olaylar)
        {
            double orta = DuzenDk(olaylar);
            if (orta <= 0) return null;
            if (orta < 55) return T("yaklaşık {0} dakikada bir", Math.Max(1, Math.Round(orta)));
            if (orta < 23 * 60) return T("yaklaşık {0} saatte bir", Math.Round(orta / 60, 1).ToString("0.#"));
            return orta < 25 * 60 ? T("yaklaşık günde bir") : T("yaklaşık {0} günde bir", Math.Round(orta / 1440, 1).ToString("0.#"));
        }

        /// Gelişler arası olağan süre (dakika); düzensizse 0.
        public static double DuzenDk(IEnumerable<Olay> olaylar)
        {
            var z = new List<DateTime>();
            foreach (var o in olaylar.OrderBy(x => x.Zaman))
                if (z.Count == 0 || (o.Zaman - z[z.Count - 1]).TotalSeconds > 50) z.Add(o.Zaman);
            if (z.Count < 4) return 0;
            z = z.Skip(Math.Max(0, z.Count - 30)).ToList();
            var ara = z.Skip(1).Select((t, i) => (t - z[i]).TotalMinutes).OrderBy(x => x).ToList();
            double orta = ara[ara.Count / 2];
            if (ara.Count(x => Math.Abs(x - orta) <= Math.Max(0.5, orta * 0.12)) < ara.Count * 0.7) return 0;
            return orta;
        }
    }

    // ---- ana ekran ----

    partial class Ana
    {
        const string RunYolu = @"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly Window w;
        readonly Izleyici izleyici = new Izleyici();
        readonly List<Olay> olaylar = new List<Olay>();
        readonly Ayar ayar = Ayar.Oku();
        readonly WF.NotifyIcon tepsi = new WF.NotifyIcon();
        readonly WF.MenuItem duraklaMenu;
        readonly Bildirim bildirim;
        readonly ListBox liste;
        readonly TextBox ara;
        bool cikiyor, doluyor, oncesi, araniyor, ayarDoluyor;
        List<Olay> adaylar;
        Olay secili;
        Action soruEvet;
        DateTime ayarKapandi;

        static string T(string s, params object[] a) { return Dil.T(s, a); }
        X Bul<X>(string ad) where X : class { return (X)w.FindName(ad); }
        Brush Renk(string ad) { return (Brush)Application.Current.Resources[ad]; }

        public Ana(bool ac)
        {
            w = (Window)Program.Yukle("Ana.xaml");
            foreach (var x in new[] { "tr", "en" })
            {
                string dil = x;
                var r = Bul<RadioButton>("Dil" + dil);
                r.IsChecked = Dil.Tr == (dil == "tr");
                r.Checked += (g, e) => DilDegis(dil);
            }
            var logo = new BitmapImage();
            using (var s = Program.Kaynak("logo.png"))
            {
                logo.BeginInit(); logo.CacheOption = BitmapCacheOption.OnLoad; logo.StreamSource = s; logo.EndInit(); logo.Freeze();
            }
            Bul<Image>("Logo").Source = logo;
            w.Icon = logo;
            liste = Bul<ListBox>("Liste");
            ara = Bul<TextBox>("Ara");
            bildirim = new Bildirim(o => { Ac(); Goster(o); }, o => { Sustur(o, true); });

            w.SourceInitialized += (g, e) => { int koyu = 1; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref koyu, 4); };
            w.Closing += Kapaniyor;
            w.PreviewKeyDown += Tus;
            w.IsVisibleChanged += (g, e) => { if (w.IsVisible) Yenile(); };
            w.Activated += (g, e) => { if (secili != null && secili.Denetleme == null) CozumYaz(); };

            liste.SelectionChanged += (g, e) => { if (!doluyor && liste.SelectedItem != null) { secili = ((Satir)liste.SelectedItem).Olay; oncesi = false; Bul<ScrollViewer>("Detay").ScrollToTop(); DetayYaz(); } };
            ara.TextChanged += (g, e) =>
            {
                Bul<TextBlock>("AraIpucu").Visibility = ara.Text == "" ? Visibility.Visible : Visibility.Collapsed;
                Bul<Button>("AraSil").Visibility = ara.Text == "" ? Visibility.Collapsed : Visibility.Visible;
                Yenile();
            };
            Tikla("AraSil", () => { ara.Text = ""; ara.Focus(); });
            foreach (var ad in new[] { "Grupla", "Sirala", "Bugun", "Hafta", "Tumu" }) Bul<RadioButton>(ad).Checked += (g, e) => Yenile();
            Bul<RadioButton>("Olasi").Checked += (g, e) => { Yenile(); AdaylariBul(); };
            Tikla("OlasiGit", () => Bul<RadioButton>("Olasi").IsChecked = true);
            Bul<RadioButton>("Kontrol").Checked += (g, e) => { Yenile(); KontrolEt(); };
            Tikla("KontrolGit", () => Bul<RadioButton>("Kontrol").IsChecked = true);

            Tikla("Durakla", DuraklaDegis);
            Tikla("Dene", DenemeAc);
            Tikla("YerDugme", () => Calistir("explorer.exe", "/select,\"" + Yazim.Hedef(secili) + "\""));
            Tikla("WebDugme", () => Calistir("https://www.google.com/search?q=" + Uri.EscapeDataString(Yazim.AramaSozu(secili)), ""));
            Anahtar("SBildir", v => Sustur(secili, !v));
            Anahtar("SKucult", v => { ayar.Kucultulen.Remove(secili.Anahtar); if (v) ayar.Kucultulen.Add(secili.Anahtar); ayar.Yaz(); Yenile(); });
            Tikla("KopyaDugme", Kopyala);
            Tikla("OnceDugme", () => { oncesi = !oncesi; ZincirYaz(); });
            Tikla("SoruHayir", SoruKapat);
            Tikla("SoruEvet", () => { var a = soruEvet; SoruKapat(); if (a != null) a(); });

            var pop = Bul<System.Windows.Controls.Primitives.Popup>("Ayarlar");
            pop.Closed += (g, e) => ayarKapandi = DateTime.Now;
            // açıkken düğmeye basınca Popup zaten kapanır; hemen yeniden açılmasın
            Tikla("AyarDugme", () => { if ((DateTime.Now - ayarKapandi).TotalMilliseconds > 250) { AyarlariGoster(); pop.IsOpen = true; } });
            Anahtar("ABildirim", v => { ayar.Bildirim = v; ayar.Yaz(); });
            Anahtar("ATamEkran", v => { ayar.TamEkrandaSus = v; ayar.Yaz(); });
            Anahtar("ABaslangic", v => { if (!BaslangicYaz(v)) AyarlariGoster(); });
            Anahtar("ANobetci", NobetciAyarla);
            Tikla("ADene", () => { pop.IsOpen = false; DenemeAc(); });
            Tikla("AZamanlayici", () => { pop.IsOpen = false; Calistir("taskschd.msc", ""); });
            Tikla("AKlasor", () => { pop.IsOpen = false; Directory.CreateDirectory(Kayit.Klasor); Calistir(Kayit.Klasor, ""); });
            Tikla("ADisa", () => { pop.IsOpen = false; DisaAktar(); });
            Tikla("AGecmis", () => { pop.IsOpen = false; GecmiseBak(); });
            Tikla("GecmisGit", GecmiseBak);
            Tikla("ASil", () => { pop.IsOpen = false; Sor(T("Bütün kayıtlar silinsin mi?"), T("{0} kayıt kalıcı olarak silinir, geri alınamaz. Ayarların durur.", olaylar.Count), T("Kayıtları sil"), KayitlariSil); });
            Tikla("ASite", () => { pop.IsOpen = false; Calistir("https://talkdedsec.com", ""); });
            Tikla("AGithub", () => { pop.IsOpen = false; Calistir("https://github.com/Talkdedsec", ""); });
            Tikla("ACikis", Cik);

            tepsi.Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tepsi.MouseClick += (g, e) => { if (e.Button == WF.MouseButtons.Left) Ac(); };
            duraklaMenu = new WF.MenuItem("", (g, e) => DuraklaDegis());
            tepsi.ContextMenu = new WF.ContextMenu(new[] { new WF.MenuItem(T("Aç"), (g, e) => Ac()) { DefaultItem = true }, duraklaMenu, new WF.MenuItem("-"), new WF.MenuItem(T("Çıkış"), (g, e) => Cik()) });
            tepsi.Visible = true;

            olaylar.AddRange(Kayit.Oku().OrderBy(o => o.Zaman));
            ayar.Tasi(olaylar);
            Yenile();
            if (ac) w.Show();

            izleyici.Acildi += Acildi;
            izleyici.Kapandi += o => Ekranda(() => { if (olaylar.Contains(o)) { Bitir(o); Yenile(); } });
            izleyici.Baslat();
            NobetiDevral();
            NobetcidenAl(true);
            ThreadPool.QueueUserWorkItem(_ => NobetciKur.Denetle());
            var saat = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            saat.Tick += (g, e) => { NobetcidenAl(false); foreach (var o in olaylar) if (!o.Yazildi && o.Surec == null) Kayit.Yaz(o); TakipIsle(); ListeYaz(); }; // "5 dk önce" yazıları tazelensin
            saat.Start();
        }

        void Tikla(string ad, Action a) { Bul<Button>(ad).Click += (g, e) => a(); }
        void Anahtar(string ad, Action<bool> a) { var c = Bul<CheckBox>(ad); RoutedEventHandler h = (g, e) => { if (!ayarDoluyor) a(c.IsChecked == true); }; c.Checked += h; c.Unchecked += h; }
        void Ekranda(Action a) { w.Dispatcher.BeginInvoke(a); }

        // ---- yakalanan pencereler (arka planda gelir) ----

        void Acildi(Olay o)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { Cozucu.Coz(o); }
                catch (Exception e) { Kayit.Hata("çözme", e); o.Ne = o.Surec.Ad; o.Tur = "bilinmiyor"; o.Baslik = "Bilinmiyor: " + o.Ne; }
                Ekranda(() =>
                {
                    if (ayar.Kucultulen.Contains(o.Anahtar)) Izleyici.Kucult(o.Pencere);
                    olaylar.Add(o);
                    if (olaylar.Count > 2000 && olaylar[0].Yazildi) olaylar.RemoveAt(0);
                    if (o.Bitis != null) Bitir(o);
                    Yenile();
                    if (ayar.Bildirim && !ayar.Susturulan.Contains(o.Anahtar) && !(ayar.TamEkrandaSus && TamEkran()))
                        {
                        var t = TakipBul(o);
                        bildirim.Goster(o, olaylar.Count(x => x.Anahtar == o.Anahtar), t != null);
                    }
                });
            });
        }

        void Bitir(Olay o)
        {
            if (o.Yazildi || o.Bitis == null) return;
            o.Sure = Math.Max(0, (o.Bitis.Value - o.Zaman).TotalSeconds);
            o.Icinde = izleyici.Icindekiler(o.Surec);
            Kayit.Yaz(o);
            o.Surec = null; // artık gerekmiyor, bellekte birikmesin
        }

        static bool TamEkran()
        {
            int d; // 2: tam ekran program, 3: tam ekran oyun, 4: sunum
            return SHQueryUserNotificationState(out d) == 0 && d >= 2 && d <= 4;
        }

        // ---- liste ----

        void Yenile()
        {
            if (!w.IsVisible && w.IsLoaded) { DurumYaz(); return; }
            ListeYaz();
            DetayYaz();
        }

        List<Olay> Suzulen()
        {
            DateTime bas = Bul<RadioButton>("Bugun").IsChecked == true ? DateTime.Today : Bul<RadioButton>("Hafta").IsChecked == true ? DateTime.Today.AddDays(-6) : DateTime.MinValue;
            string q = ara.Text.Trim();
            return olaylar.Where(o => o.Zaman >= bas && Uyar(o, q)).OrderByDescending(o => o.Zaman).ToList();
        }

        static bool Gecer(string s, string q)
        {
            return System.Globalization.CultureInfo.GetCultureInfo("tr-TR").CompareInfo.IndexOf(s, q, System.Globalization.CompareOptions.IgnoreCase) >= 0
                || s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        bool Gruplu { get { return Bul<RadioButton>("Grupla").IsChecked == true; } }
        bool AdayKipi { get { return Bul<RadioButton>("Olasi").IsChecked == true; } }

        void AdaylariBul()
        {
            if (araniyor) return;
            araniyor = true;
            ListeYaz();
            var is1 = new Thread(() =>
            {
                var l = Adaylar.Bul();
                Ekranda(() => { araniyor = false; adaylar = l; if (AdayKipi) Yenile(); });
            }) { IsBackground = true };
            is1.SetApartmentState(ApartmentState.STA);
            is1.Start();
        }

        bool Uyar(Olay o, string q) { return q == "" || Gecer(Yazim.Baslik(o), q) || Gecer(o.Komut, q) || Gecer(Yazim.Kim(o), q); }

        void ListeYaz()
        {
            DurumYaz();
            bool aday = AdayKipi, kontrol = KontrolKipi;
            Bul<DockPanel>("SureSatiri").Visibility = aday || kontrol ? Visibility.Collapsed : Visibility.Visible;
            Bul<TextBlock>("OlasiYazi").Visibility = aday || kontrol ? Visibility.Visible : Visibility.Collapsed;
            Bul<TextBlock>("OlasiYazi").Text = aday ? T("Çalışınca siyah pencere açabilecek görevler ve başlangıç programları. Hepsi gerçekten açar demek değil.") : T("Komut İstemi'nin açılıp kapanmasına yol açabilecek ayarlar.");
            var l = aday || kontrol ? new List<Olay>() : Suzulen();
            var satirlar = new List<Satir>();
            if (aday)
            {
                if (adaylar != null) foreach (var o in adaylar.Where(x => Uyar(x, ara.Text.Trim())))
                    satirlar.Add(Yap(o, Yazim.Kisalt(o.Komut, 200), o.Aday.Acik ? o.Aday.Zaman : T("kapalı"), "", o.Uyari.Count > 0));
            }
            else if (kontrol)
            {
                if (denetimler != null) foreach (var o in denetimler.Where(x => Uyar(x, ara.Text.Trim())))
                    satirlar.Add(Yap(o, o.Denetleme.Sorun ? T("Bakmaya değer") : o.Denetleme.Dugme != "" ? T("İsteğe bağlı") : T("Sorun yok"), "", "", false));
            }
            else if (Gruplu)
                foreach (var g in l.GroupBy(o => o.Anahtar))
                {
                    var son = g.First();
                    satirlar.Add(Yap(son, TakipYazi(son) ?? Yazim.Duzen(g) ?? Yazim.TurAdi(son), T("{0} kez", g.Count()), Yazim.Once(son.Zaman), g.Any(x => x.Uyari.Count > 0)));
                }
            else
                foreach (var o in l) satirlar.Add(Yap(o, Yazim.Kisalt(o.Komut, 200), Yazim.Once(o.Zaman), Yazim.Sure(o), o.Uyari.Count > 0));

            Bul<TextBlock>("ListeSayi").Text = satirlar.Count == 0 ? "" : T(Gruplu ? "{0} farklı açan" : "{0} pencere", satirlar.Count);
            doluyor = true;
            liste.ItemsSource = satirlar;
            var sec = secili == null ? null : satirlar.FirstOrDefault(x => aday || kontrol ? x.Olay == secili || (aday && secili.Aday != null && x.Olay.Aday.Yer == secili.Aday.Yer && x.Baslik == secili.Baslik) || (secili.GorevYol != "" && x.Olay.GorevYol == secili.GorevYol) : Gruplu ? x.Anahtar == secili.Anahtar : x.Olay == secili);
            if (sec == null && satirlar.Count > 0) { sec = satirlar[0]; }
            if (sec != null && (secili == null || !Gruplu || sec.Anahtar != secili.Anahtar || secili != sec.Olay)) secili = sec.Olay;
            if (sec == null) secili = null;
            liste.SelectedItem = sec;
            doluyor = false;

            var bos = Bul<TextBlock>("ListeBos");
            bos.Visibility = satirlar.Count == 0 && (aday || kontrol || olaylar.Count > 0) ? Visibility.Visible : Visibility.Collapsed;
            bos.Text = kontrol && denetimler == null ? T("Bilgisayara bakıyorum…") : aday && adaylar == null ? T("Görevlere ve başlangıç programlarına bakıyorum…") : ara.Text.Trim() != "" ? T("\"{0}\" ile eşleşen kayıt yok.", ara.Text.Trim()) : aday ? T("Siyah pencere açabilecek görev ya da başlangıç programı bulunamadı.") : T("Bu süre içinde pencere gelmedi.");
        }

        string TakipYazi(Olay o)
        {
            var t = TakipBul(o);
            return t == null ? null : SonrakiSayi(t) > 0 ? T("Çözüm yetmedi") : t.Yetti ? T("Çözüldü") : T("Takip ediliyor");
        }

        Satir Yap(Olay o, string alt, string sag, string sagAlt, bool uyari)
        {
            return new Satir
            {
                Olay = o, Anahtar = o.Anahtar, Baslik = Yazim.Baslik(o), Alt = Buyut(alt), AltRenk = Renk(alt == T("Çözüldü") ? "Yesil" : alt == T("Çözüm yetmedi") || alt == T("Bakmaya değer") ? "Uyari" : "Soluk"), Sag = sag, SagAlt = sagAlt, Resim = Simge.Resim(o), Simge = Simge.Isaret(o),
                UyariVar = uyari ? Visibility.Visible : Visibility.Collapsed,
                Sessiz = o.Aday == null && ayar.Susturulan.Contains(o.Anahtar) ? Visibility.Visible : Visibility.Collapsed,
                Kucuk = o.Aday == null && ayar.Kucultulen.Contains(o.Anahtar) ? Visibility.Visible : Visibility.Collapsed
            };
        }

        static string Buyut(string s) { return s == "" ? s : char.ToUpper(s[0]) + s.Substring(1); }

        void DurumYaz()
        {
            bool d = izleyici.Duraklatildi;
            Bul<TextBlock>("Durum").Text = d ? T("Duraklatıldı") : T("İzliyor");
            var b = olaylar.Where(o => o.Zaman >= DateTime.Today).ToList();
            int acan = b.Select(o => o.Anahtar).Distinct().Count();
            Bul<TextBlock>("Ozet").Text = Kayit.Sorun ? T("Kayıtlar diske yazılamıyor. Kapatma; yer açılınca kendiliğinden yazılacak.") : d ? T("Şu an gelen pencereler kaydedilmiyor.") : b.Count == 0 ? T("Bugün siyah pencere gelmedi.") : acan > 1 ? T("Bugün {0} pencere geldi, {1} farklı açan var.", b.Count, acan) : T("Bugün {0} pencere geldi.", b.Count);
            Bul<TextBlock>("Ozet").Foreground = Renk(Kayit.Sorun ? "Uyari" : "Soluk");
            var dg = Bul<Button>("Durakla");
            dg.Content = d ? T("Devam et") : T("Duraklat");
            dg.Style = (Style)Application.Current.Resources[d ? (object)"Ana" : typeof(Button)];
            Bul<Image>("Logo").Opacity = d ? 0.35 : 1;
            duraklaMenu.Text = d ? T("Devam et") : T("Duraklat");
            tepsi.Text = d ? T("wymcmd: duraklatıldı") : T("wymcmd: izliyor");
        }

        void Goster(Olay o)
        {
            if (!olaylar.Contains(o)) return;
            ara.Text = "";
            Bul<RadioButton>("Tumu").IsChecked = true;
            if (AdayKipi || KontrolKipi) Bul<RadioButton>("Grupla").IsChecked = true;
            secili = o;
            Yenile();
            if (liste.SelectedItem != null) liste.ScrollIntoView(liste.SelectedItem);
        }

        // ---- ayrıntı ----

        void DetayYaz()
        {
            Bul<StackPanel>("Bos").Visibility = olaylar.Count == 0 && secili == null ? Visibility.Visible : Visibility.Collapsed;
            Bul<ScrollViewer>("Detay").Visibility = secili == null ? Visibility.Collapsed : Visibility.Visible;
            var o = secili;
            if (o == null) return;
            bool aday = o.Aday != null, denetleme = o.Denetleme != null;
            foreach (var ad in new[] { "Secenekler", "KopyaDugme", "ZincirBaslik", "Zincir" }) Bul<FrameworkElement>(ad).Visibility = aday || denetleme ? Visibility.Collapsed : Visibility.Visible;
            foreach (var ad in new[] { "DCumle", "Dugmeler", "KomutBaslik", "Komutlar", "BilgiBaslik", "Bilgiler" }) Bul<FrameworkElement>(ad).Visibility = denetleme ? Visibility.Collapsed : Visibility.Visible;
            if (denetleme)
            {
                foreach (var ad in new[] { "DNedir", "DUyari", "SaatBolum", "OnceDugme" }) Bul<FrameworkElement>(ad).Visibility = Visibility.Collapsed;
                DenetlemeYaz(o);
                return;
            }
            string nedir = Bilinen.Anlat(o);
            Bul<TextBlock>("DNedir").Text = nedir;
            Bul<TextBlock>("DNedir").Visibility = nedir == "" ? Visibility.Collapsed : Visibility.Visible;
            Bul<Button>("WebDugme").Visibility = Yazim.AramaSozu(o) == null ? Visibility.Collapsed : Visibility.Visible;
            if (aday) { AdayYaz(o); return; }
            var grup = olaylar.Where(x => x.Anahtar == o.Anahtar).OrderByDescending(x => x.Zaman).ToList();

            Bul<TextBlock>("DTur").Text = Yazim.TurAdi(o);
            Bul<TextBox>("DBaslik").Text = Yazim.Baslik(o);
            string duzen = Yazim.Duzen(grup);
            string cumle, once = Yazim.Once(o.Zaman);
            if (Gruplu)
                cumle = grup.Count == 1 ? T("Bir kez siyah pencere açtı: {0}.", once) : duzen != null ? T("{0} kez siyah pencere açtı, {1} geliyor. En son {2}.", grup.Count, duzen, once) : T("{0} kez siyah pencere açtı. En son {1}.", grup.Count, once);
            else
                cumle = (o.Sure != null ? T("Açılış {0}, {1} açık kaldı.", Yazim.Uzun(o.Zaman), Yazim.Sure(o)) : T("Açılış {0}.", Yazim.Uzun(o.Zaman))) + (grup.Count > 1 ? " " + T("Aynı açandan toplam {0} kez geldi.", grup.Count) : "");
            if (o.Gecmis) cumle += " " + T("Bu kayıt Windows'un görev geçmişinden; pencerenin ekranda göründüğü kesin değil.");
            Bul<TextBlock>("DCumle").Text = cumle;

            var uyarilar = (Gruplu ? grup : new List<Olay> { o }).SelectMany(x => x.Uyari).Distinct().ToList();
            Bul<Border>("DUyari").Visibility = uyarilar.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Bul<TextBlock>("DUyariYazi").Text = string.Join("\n", uyarilar.Select(x => T(x)));

            Bul<Button>("YerDugme").Visibility = Yazim.Hedef(o) != null ? Visibility.Visible : Visibility.Collapsed;
            ayarDoluyor = true;
            Bul<CheckBox>("SBildir").IsChecked = !ayar.Susturulan.Contains(o.Anahtar);
            Bul<CheckBox>("SKucult").IsChecked = ayar.Kucultulen.Contains(o.Anahtar);
            ayarDoluyor = false;
            CozumYaz();

            var komutlar = Gruplu
                ? grup.GroupBy(x => x.Komut).OrderByDescending(g => g.Count()).Take(4).Select(g => new Kalem { Yazi = Yazim.Kisalt(g.Key, 1500), Sag = T("{0} kez", g.Count()) }).ToList()
                : new List<Kalem> { new Kalem { Yazi = Yazim.Kisalt(o.Komut, 1500), Sag = "" } };
            if (Gruplu && komutlar.Count == 1) komutlar[0].Sag = "";
            if (!Gruplu) komutlar.AddRange(o.Icinde.Select(x => new Kalem { Yazi = Yazim.Kisalt(x, 1500), Sag = T("içinde") }));
            string gizli = Denetim.Acilmis(o.Komut);
            if (gizli != "") komutlar.Add(new Kalem { Yazi = Yazim.Kisalt(gizli, 1500), Sag = T("çözülmüş hâli") });
            Bul<TextBlock>("KomutBaslik").Text = Gruplu && grup.Select(x => x.Komut).Distinct().Count() > 4 ? T("Ne çalıştı (en sık 4 komut)") : T("Ne çalıştı");
            Bul<ItemsControl>("Komutlar").ItemsSource = komutlar;

            SaatleriYaz(grup);
            ZincirYaz();

            var b = new List<Kalem>();
            if (Gruplu && grup.Count > 1) b.Add(new Kalem { Sag = T("İlk görülme"), Yazi = Yazim.Uzun(grup[grup.Count - 1].Zaman) });
            b.Add(new Kalem { Sag = Gruplu ? T("Son açılış") : T("Açılış"), Yazi = Yazim.Uzun(o.Zaman) });
            b.Add(new Kalem { Sag = T("Açık kaldı"), Yazi = Yazim.Sure(o) == "?" ? T("Bilinmiyor") : Yazim.Sure(o) });
            if (o.GorevYol != "") b.Add(new Kalem { Sag = T("Görevin yeri"), Yazi = o.GorevYol });
            if (o.Kanit != "") b.Add(new Kalem { Sag = T("Nasıl bilindi"), Yazi = o.Kanit == "komut" ? T("Komutu bu görevle birebir aynı, o sırada çalışan başka eş görev yok") : T("Windows'un verdiği işlem numarasından, kesin") });
            if (o.GorevTahmin != "") b.Add(new Kalem { Sag = T("Tahmin"), Yazi = o.GorevTahmin });
            if (o.Dosya != "") b.Add(new Kalem { Sag = T("Dosya"), Yazi = o.Dosya });
            if (o.CikisKodu != null) b.Add(new Kalem { Sag = T("Bitiş"), Yazi = Sonuclar.Kod(o.CikisKodu.Value) });
            if (o.Nobetci) b.Add(new Kalem { Sag = T("Kaydeden"), Yazi = T("Nöbetçi (wymcmd kapalıyken)") });
            if (o.Imza != "") b.Add(new Kalem { Sag = T("Dijital imza"), Yazi = Yazim.Imza(o.Imza) });
            Bul<ItemsControl>("Bilgiler").ItemsSource = b;
        }

        void AdayYaz(Olay o)
        {
            var a = o.Aday;
            int yakalanan = olaylar.Count(x => o.GorevYol != "" && x.GorevYol == o.GorevYol);
            Bul<TextBlock>("DTur").Text = Yazim.TurAdi(o);
            Bul<TextBox>("DBaslik").Text = Yazim.Baslik(o);
            Bul<TextBlock>("DCumle").Text = (a.Baslangic ? T("Windows açılırken çalışır.") : a.Sonraki != DateTime.MaxValue ? T("Sıradaki çalışma: {0}.", a.Zaman) : T("Ne zaman çalışır: {0}.", a.Zaman))
                + (yakalanan > 0 ? " " + T("Şimdiye kadar {0} kez yakalandı.", yakalanan) : "");
            Bul<Border>("DUyari").Visibility = o.Uyari.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Bul<TextBlock>("DUyariYazi").Text = string.Join("\n", o.Uyari.Select(x => T(x)));
            Bul<Button>("YerDugme").Visibility = Yazim.Hedef(o) != null ? Visibility.Visible : Visibility.Collapsed;
            CozumYaz();
            Bul<TextBlock>("KomutBaslik").Text = T("Ne çalıştırıyor");
            Bul<ItemsControl>("Komutlar").ItemsSource = new[] { new Kalem { Yazi = Yazim.Kisalt(o.Komut, 1500), Sag = "" } };
            Bul<StackPanel>("SaatBolum").Visibility = Visibility.Collapsed;
            Bul<Button>("OnceDugme").Visibility = Visibility.Collapsed;
            var b = new List<Kalem>();
            if (a.Son != null) b.Add(new Kalem { Sag = T("Son çalışma"), Yazi = Yazim.Uzun(a.Son.Value) });
            if (a.Sonraki != DateTime.MaxValue) b.Add(new Kalem { Sag = T("Sıradaki"), Yazi = Yazim.Uzun(a.Sonraki) });
            b.Add(new Kalem { Sag = o.GorevYol != "" ? T("Görevin yeri") : T("Kayıtlı olduğu yer"), Yazi = a.Yer });
            if (o.Dosya != "") b.Add(new Kalem { Sag = T("Dosya"), Yazi = o.Dosya });
            Bul<ItemsControl>("Bilgiler").ItemsSource = b;
        }

        /// Son 24 saatte yeterince geldiyse saat saat, yoksa son 14 gün gün gün.
        void SaatleriYaz(List<Olay> grup)
        {
            var simdi = DateTime.Now;
            bool saatlik = grup.Count(o => o.Zaman > simdi.AddHours(-23)) >= 2;
            int adet = saatlik ? 24 : 14;
            var bas = saatlik ? simdi.Date.AddHours(simdi.Hour - 23) : simdi.Date.AddDays(-13);
            var say = new int[adet];
            foreach (var o in grup)
            {
                int i = (int)Math.Floor(saatlik ? (o.Zaman - bas).TotalHours : (o.Zaman.Date - bas).TotalDays);
                if (i >= 0 && i < adet) say[i]++;
            }
            int en = say.Max();
            Bul<StackPanel>("SaatBolum").Visibility = say.Sum() < 2 ? Visibility.Collapsed : Visibility.Visible;
            Bul<TextBlock>("SaatBaslik").Text = saatlik ? T("Son 24 saat") : T("Son 14 gün");
            Bul<TextBlock>("SaatSol").Text = saatlik ? bas.ToString("HH:mm") : Yazim.Gun(bas);
            Bul<TextBlock>("SaatSag").Text = saatlik ? T("şimdi") : T("bugün");
            Bul<ItemsControl>("Saatler").ItemsSource = say.Select((n, i) => new Saat
            {
                Boy = n == 0 ? 3 : 10 + 44.0 * n / en,
                Renk = Renk(n == 0 ? "Cizgi" : "Yesil"),
                Ipucu = (saatlik ? bas.AddHours(i).ToString("HH:00") + " - " + bas.AddHours(i + 1).ToString("HH:00") : Yazim.Gun(bas.AddDays(i))) + ": " + (n == 0 ? T("gelmedi") : T("{0} kez", n))
            }).ToList();
        }

        void ZincirYaz()
        {
            var o = secili;
            var l = new List<Halka>();
            int son = !oncesi && o.SebepNo >= 0 ? Math.Min(o.SebepNo, o.Zincir.Count - 1) : o.Zincir.Count - 1;
            for (int i = son; i >= 0; i--)
            {
                // satır biçimi: "ad  (no)  komut"
                string s = o.Zincir[i], ad = s, komut = "";
                int a = s.IndexOf("  ("), k = a < 0 ? -1 : s.IndexOf(')', a);
                if (k > 0) { ad = s.Substring(0, a); komut = s.Substring(k + 1).Trim(); }
                if (i == o.SebepNo && o.Tur == "gorev") ad = T("Görev Zamanlayıcı ({0})", ad);
                if (ad.StartsWith("(önceden kapanmış")) ad = T("(önceden kapanmış program, no {0})", new string(ad.Where(char.IsDigit).ToArray()));
                l.Add(new Halka
                {
                    Ad = ad, Komut = komut, KomutVar = komut == "" ? Visibility.Collapsed : Visibility.Visible,
                    Rol = i == o.SebepNo ? "   " + T("asıl açan") : i == 0 ? "   " + T("ekrana gelen pencere") : "",
                    Renk = Renk(i == o.SebepNo ? "Yesil" : i == 0 ? "Yazi" : "Soluk"),
                    Cizgi = i == 0 ? Visibility.Collapsed : Visibility.Visible
                });
            }
            Bul<ItemsControl>("Zincir").ItemsSource = l;
            int gizli = o.SebepNo >= 0 ? o.Zincir.Count - 1 - o.SebepNo : 0;
            var d = Bul<Button>("OnceDugme");
            d.Visibility = gizli > 0 ? Visibility.Visible : Visibility.Collapsed;
            d.Content = oncesi ? T("Öncesini gizle") : T("Öncesini de göster ({0})", gizli);
        }

        // ---- düğmeler ----

        void Sustur(Olay o, bool sus)
        {
            ayar.Susturulan.Remove(o.Anahtar);
            if (sus) ayar.Susturulan.Add(o.Anahtar);
            ayar.Yaz();
            Yenile();
        }

        void Kopyala()
        {
            var o = secili;
            var b = new StringBuilder();
            b.AppendLine(T("Açan: {0}", Yazim.Kim(o))).AppendLine(T("Çalışan: {0}", o.Komut)).AppendLine(T("Zaman: {0}, süre: {1}", Yazim.Uzun(o.Zaman), Yazim.Sure(o)));
            if (o.CikisKodu != null) b.AppendLine(T("Bitiş: {0}", Sonuclar.Kod(o.CikisKodu.Value)));
            if (o.Dosya != "") b.AppendLine(T("Dosya: {0}", o.Dosya));
            foreach (var x in o.Uyari) b.AppendLine(T("Dikkat: {0}", T(x)));
            b.AppendLine(T("Kim kimi açtı (ilk satır pencerenin kendisi):"));
            foreach (var x in o.Zincir) b.AppendLine("  " + x);
            var d = Bul<Button>("KopyaDugme");
            try { Clipboard.SetDataObject(b.ToString(), true); d.Content = T("Kopyalandı"); }
            catch (ExternalException) { d.Content = T("Kopyalanamadı"); }
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
            t.Tick += (g, e) => { t.Stop(); d.Content = T("Kopyala"); };
            t.Start();
        }

        void DuraklaDegis() { izleyici.Duraklatildi = !izleyici.Duraklatildi; DurumYaz(); }

        void DenemeAc()
        {
            if (izleyici.Duraklatildi) DuraklaDegis();
            Calistir("cmd.exe", "/c echo wymcmd test & ping -n 2 127.0.0.1 >nul");
        }

        void DisaAktar()
        {
            var d = new SaveFileDialog { FileName = "wymcmd-" + DateTime.Now.ToString("yyyy-MM-dd"), DefaultExt = ".csv", Filter = "CSV (*.csv)|*.csv|JSON (*.json)|*.json" };
            if (d.ShowDialog(w) != true) return;
            try
            {
                Disa.Yaz(olaylar, d.FileName);
                Sor(T("Kayıtlar dışa aktarıldı"), T("{0} kayıt yazıldı: {1}\n\nKomutların içinde parola geçebilir, paylaşmadan önce bak.", olaylar.Count, d.FileName), T("Tamam"), null);
            }
            catch (Exception e) { Sor(T("Dışa aktarılamadı"), e.Message, T("Tamam"), null); }
        }

        /// Program çalışmıyorken gelenler: Windows'un görev geçmişinden, yalnız istenince okunur.
        void GecmiseBak()
        {
            if (!Gunluk.Acik) { GunluguAc(); return; }
            Arkada(() =>
            {
                var gelen = Gunluk.Gecmis();
                Ekranda(() =>
                {
                    var l = gelen.Where(o => !olaylar.Any(x => x.GorevYol == o.GorevYol && Math.Abs((x.Zaman - o.Zaman).TotalSeconds) < 5)).ToList();
                    foreach (var o in l) Kayit.Yaz(o);
                    olaylar.AddRange(l);
                    olaylar.Sort((a, b) => a.Zaman.CompareTo(b.Zaman));
                    if (l.Count > 0) Goster(l[l.Count - 1]);
                    Sor(l.Count > 0 ? T("Geçmişte {0} kayıt bulundu", l.Count) : T("Geçmişte yeni kayıt yok"), T("Son 7 günde zamanlanmış görevlerin başlattığı, siyah pencere açabilecek programlara bakıldı. Görev dışındaki açanlar Windows'un bu geçmişinde yer almaz."), T("Tamam"), null);
                });
            });
        }

        void GunluguAc()
        {
            Sor(T("Windows görev geçmişi tutulsun mu?"), T("Windows'un kendi görev geçmişi şu an kapalı. Açarsan bundan sonra çok hızlı kapanan görevler de kesin bulunur ve program kapalıyken çalışan görevlere sonradan bakabilirsin. Bir kez yönetici onayı ister. Kapatmak için: Görev Zamanlayıcı > Tüm Görevlerin Geçmişini Devre Dışı Bırak."), T("Geçmişi aç"), () => Arkada(() =>
            {
                try
                {
                    using (var s = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "wevtutil.exe"), "sl " + Gunluk.Ad + " /e:true") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })) s.WaitForExit(60000);
                }
                catch (System.ComponentModel.Win32Exception) { } // onay verilmedi
                Gunluk.Unut();
                bool acik = Gunluk.Acik;
                Ekranda(() => { if (denetimler != null) KontrolEt(); Sor(acik ? T("Görev geçmişi açıldı") : T("Görev geçmişi açılamadı"), acik ? T("Bundan sonra çalışan görevler buradan bulunabilir. Eski görevler için kayıt yok.") : T("Yönetici onayı verilmedi ya da Windows izin vermedi."), T("Tamam"), null); });
            }));
        }

        static void Arkada(Action a)
        {
            var t = new Thread(() => { try { a(); } catch (Exception e) { Kayit.Hata("arka plan", e); } }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        void DilDegis(string dil)
        {
            ayar.Dil = dil;
            string ad = Program.Ad.StartsWith("wymcmd2.") ? " --ad " + Program.Ad.Substring(8) : "";
            Cik();
            Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--bekle" + ad) { UseShellExecute = false });
        }

        void KayitlariSil()
        {
            if (!Kayit.Sil()) { Sor(T("Kayıtlar silinemedi"), T("Dosya başka bir program tarafından kullanılıyor olabilir."), T("Tamam"), null); return; }
            olaylar.Clear();
            secili = null;
            Yenile();
        }

        static void Calistir(string dosya, string arg)
        {
            try { Process.Start(new ProcessStartInfo(dosya, arg) { UseShellExecute = true }); }
            catch (Exception e) { Kayit.Hata("açma", e); }
        }

        // ---- soru kutusu ----

        void Sor(string baslik, string yazi, string evet, Action a)
        {
            soruEvet = a;
            Bul<TextBlock>("SoruBaslik").Text = baslik;
            Bul<TextBlock>("SoruYazi").Text = yazi;
            Bul<Button>("SoruEvet").Content = evet;
            Bul<Button>("SoruHayir").Visibility = a == null ? Visibility.Collapsed : Visibility.Visible;
            Bul<Grid>("Soru").Visibility = Visibility.Visible;
            Bul<Button>(a == null ? "SoruEvet" : "SoruHayir").Focus();
        }

        void SoruKapat() { soruEvet = null; Bul<Grid>("Soru").Visibility = Visibility.Collapsed; liste.Focus(); }

        void Tus(object g, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (Bul<Grid>("Soru").IsVisible) SoruKapat(); else if (ara.Text != "") ara.Text = ""; else return;
                e.Handled = true;
            }
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && !Bul<Grid>("Soru").IsVisible) { ara.Focus(); ara.SelectAll(); e.Handled = true; }
        }

        // ---- ayarlar ----

        void AyarlariGoster()
        {
            ayarDoluyor = true;
            Bul<CheckBox>("ABildirim").IsChecked = ayar.Bildirim;
            Bul<CheckBox>("ATamEkran").IsChecked = ayar.TamEkrandaSus;
            Bul<CheckBox>("ABaslangic").IsChecked = BaslangictaMi();
            Bul<CheckBox>("ANobetci").IsChecked = NobetciKur.Acik;
            ayarDoluyor = false;
            Bul<Button>("ASil").IsEnabled = olaylar.Count > 0;
        }

        static string BaslangicKomutu { get { return "\"" + Assembly.GetExecutingAssembly().Location + "\" --gizli"; } }

        static bool BaslangictaMi()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunYolu))
                return k != null && Izleyici.Es(k.GetValue(Program.Ad) as string, BaslangicKomutu);
        }

        static bool BaslangicYaz(bool ac)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunYolu))
                    if (ac) k.SetValue(Program.Ad, BaslangicKomutu); else k.DeleteValue(Program.Ad, false);
                return true;
            }
            catch (Exception e) { Kayit.Hata("başlangıç", e); return false; }
        }

        // ---- aç / gizle / çık ----

        public void Ac()
        {
            w.Show();
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
        }

        void Kapaniyor(object g, System.ComponentModel.CancelEventArgs e)
        {
            if (cikiyor) return;
            e.Cancel = true;
            w.Hide();
            if (ayar.ArkaPlanSoylendi) return;
            ayar.ArkaPlanSoylendi = true;
            ayar.Yaz();
            bildirim.Haber(T("İzlemeye devam ediyorum"), T("Saatin yanındaki yeşil simgeden açabilir, sağ tıklayıp çıkabilirsin."));
        }

        public void Cik()
        {
            if (cikiyor) return;
            cikiyor = true;
            ayar.Yaz();
            izleyici.Durdur();
            foreach (var o in olaylar) if (o.Surec != null || !o.Yazildi) Kayit.Yaz(o); // hâlâ açık olanlar da kaybolmasın
            tepsi.Visible = false;
            tepsi.Dispose();
            Application.Current.Shutdown();
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int d);
    }

    // ---- sağ alttaki bildirim ----

    class Bildirim
    {
        readonly Window w;
        readonly DispatcherTimer sayac = new DispatcherTimer();
        readonly Dictionary<string, DateTime> sonlar = new Dictionary<string, DateTime>();
        Olay olay;

        static string T(string s, params object[] a) { return Dil.T(s, a); }
        X Bul<X>(string ad) where X : class { return (X)w.FindName(ad); }

        public Bildirim(Action<Olay> ac, Action<Olay> sustur)
        {
            w = (Window)Program.Yukle("Bildirim.xaml");
            w.SourceInitialized += (g, e) =>
            {
                var h = new WindowInteropHelper(w).Handle;
                SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000000 | 0x80); // odağı çalma, Alt+Tab'da görünme
            };
            w.Closing += (g, e) => { e.Cancel = true; w.Hide(); };
            w.SizeChanged += (g, e) => Yerlestir();
            sayac.Tick += (g, e) => { if (!w.IsMouseOver) { sayac.Stop(); w.Hide(); } };
            Bul<Button>("BKapat").Click += (g, e) => w.Hide();
            Bul<Button>("BAc").Click += (g, e) => { w.Hide(); ac(olay); };
            Bul<Button>("BSustur").Click += (g, e) => { w.Hide(); sustur(olay); };
        }

        public void Goster(Olay o, int kacinci, bool cozumdenSonra)
        {
            // aynı açan art arda gelirse bir dakikada bir kez haber ver; bildirim hâlâ ekrandaysa sayıyı tazele
            DateTime son;
            bool ayni = w.IsVisible && olay != null && olay.Anahtar == o.Anahtar;
            if (!ayni && sonlar.TryGetValue(o.Anahtar, out son) && (DateTime.Now - son).TotalSeconds < 60) return;
            sonlar[o.Anahtar] = DateTime.Now;
            olay = o;
            Bul<Image>("BResim").Source = Simge.Resim(o);
            Bul<TextBlock>("BSimge").Text = Simge.Isaret(o);
            Yaz(cozumdenSonra ? T("Çözümden sonra yine siyah pencere açtı") : kacinci > 1 ? T("Siyah pencere açtı, {0}. kez", kacinci) : T("Siyah pencere açtı"), Yazim.Baslik(o), Yazim.Kisalt(o.Komut.Replace("\n", " "), 200), true, 7);
        }

        public void Haber(string baslik, string yazi)
        {
            olay = null;
            Bul<Image>("BResim").Source = null;
            Bul<TextBlock>("BSimge").Text = "\uE946";
            Yaz("", baslik, yazi, false, 6);
        }

        void Yaz(string ust, string baslik, string komut, bool dugme, int sn)
        {
            Bul<TextBlock>("BUst").Text = ust;
            Bul<TextBlock>("BUst").Visibility = ust == "" ? Visibility.Collapsed : Visibility.Visible;
            Bul<TextBlock>("BBaslik").Text = baslik;
            var k = Bul<TextBlock>("BKomut");
            k.Text = komut;
            k.TextWrapping = dugme ? TextWrapping.NoWrap : TextWrapping.Wrap;
            k.FontFamily = dugme ? (System.Windows.Media.FontFamily)Application.Current.Resources["Kod"] : w.FontFamily;
            Bul<StackPanel>("BDugmeler").Visibility = dugme ? Visibility.Visible : Visibility.Collapsed;
            bool yeni = !w.IsVisible;
            w.Show();
            Yerlestir();
            if (yeni && SystemParameters.ClientAreaAnimation)
                w.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            sayac.Stop();
            sayac.Interval = TimeSpan.FromSeconds(sn);
            sayac.Start();
        }

        void Yerlestir()
        {
            var a = SystemParameters.WorkArea;
            w.Left = a.Right - w.ActualWidth - 4;
            w.Top = a.Bottom - w.ActualHeight - 4;
        }

        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    }
}
