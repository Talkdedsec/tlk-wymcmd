using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Brush = System.Windows.Media.Brush;

namespace Wymcmd
{
    class Eylem : ICommand
    {
        readonly Action a;
        public Eylem(Action a) { this.a = a; }
        public bool CanExecute(object p) { return true; }
        public void Execute(object p) { a(); }
        public event EventHandler CanExecuteChanged { add { } remove { } }
    }

    class Cozum
    {
        public string No { get; set; }
        public string Baslik { get; set; }
        public string Yazi { get; set; }
        public string Dugme { get; set; }
        public ICommand Eylem { get; set; }
        public Style Bicim { get; set; }
        public Visibility DugmeVar { get { return string.IsNullOrEmpty(Dugme) ? Visibility.Collapsed : Visibility.Visible; } }
    }

    /// Ayrıntı ekranının "Sonuç" ve "Nasıl çözerim" kısmı.
    partial class Ana
    {
        Takip TakipBul(Olay o) { return ayar.Takipler.Find(t => t.Anahtar == o.Anahtar); }

        int SonrakiSayi(Takip t) { return olaylar.Count(x => x.Anahtar == t.Anahtar && x.Zaman > t.Zaman); }

        static string Sure(double dk)
        {
            if (dk < 60) return Math.Max(1, (int)dk) + " dakika";
            return dk < 48 * 60 ? Math.Round(dk / 60, 1).ToString("0.#") + " saat" : (int)(dk / 1440) + " gün";
        }

        void Sonuc(string simge, string renk, string baslik, string yazi)
        {
            Bul<TextBlock>("SonucSimge").Text = simge;
            Bul<TextBlock>("SonucSimge").Foreground = Renk(renk);
            Bul<TextBlock>("SonucBaslik").Text = baslik;
            var y = Bul<TextBox>("SonucYazi");
            y.Text = yazi;
            y.Visibility = yazi == "" ? Visibility.Collapsed : Visibility.Visible;
        }

        void CozumleriGoster(List<Cozum> l, string baslik = "Nasıl çözerim")
        {
            for (int i = 0; i < l.Count; i++)
            {
                l[i].No = l.Count > 1 ? (i + 1) + "." : "";
                l[i].Bicim = (Style)Application.Current.Resources[i == 0 ? (object)"Ana" : typeof(Button)];
            }
            Bul<TextBlock>("CozumBaslik").Text = baslik;
            Bul<TextBlock>("CozumBaslik").Visibility = l.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            Bul<ItemsControl>("Cozumler").ItemsSource = l;
        }

        static Cozum C(string baslik, string yazi, string dugme, Action a) { return new Cozum { Baslik = baslik, Yazi = yazi, Dugme = dugme, Eylem = a == null ? null : new Eylem(a) }; }

        // ---- sonuç ----

        void SonucYaz(Olay o, GorevHali gorev, bool? baslangic = null)
        {
            var t = o.Aday == null ? TakipBul(o) : null;
            if (t != null)
            {
                int n = SonrakiSayi(t);
                if (n > 0) Sonuc("\uE7BA", "Uyari", "Çözüm yetmedi, " + n + " kez daha geldi", "Denenen: " + t.Ne + " (" + t.Zaman.ToString("dd.MM HH:mm") + "). Aşağıdaki sıradaki yolu dene.");
                else if (t.Yetti) Sonuc("\uE73E", "Yesil", "Çözüldü görünüyor", t.Ne + ". " + (t.Duzen > 0 ? "Eskiden " + Sure(t.Duzen) + (t.Duzen < 60 ? "da" : t.Duzen < 48 * 60 ? "te" : "de") + " bir gelirdi, " : "") + "izlenen " + Sure(t.IzlenenDk) + " içinde bir daha gelmedi.");
                else Sonuc("\uE823", "Yazi", "Uygulandı, takip ediliyor", t.Ne + ". Şimdilik gelmedi. Kesin demek için izleme açıkken yaklaşık " + Sure(t.GerekenDk - t.IzlenenDk) + " daha geçmeli.");
                return;
            }

            if (o.Aday != null)
            {
                bool acik = gorev != null ? gorev.Acik : baslangic ?? o.Aday.Acik;
                Sonuc(acik ? "\uE946" : "\uE73E", acik ? "Yazi" : "Yesil", acik ? "Açık, çalışınca siyah pencere gösterebilir" : "Kapalı, pencere açmaz", acik ? "Rahatsız ettiğinden emin değilsen dokunma. Pencere gerçekten gelirse \"Açanlar\" listesinde görürsün." : "");
                return;
            }

            string neden;
            switch (o.Tur)
            {
                case "gorev": neden = "Bu bir zamanlanmış görev. Windows onu zamanı gelince kendiliğinden çalıştırıyor, işi bitince pencere kapanıyor."; break;
                case "baslangic": neden = "Windows açılırken kendiliğinden başlıyor, işi bitince pencere kapanıyor."; break;
                case "hizmet": neden = "Bir Windows hizmeti arka planda komut çalıştırıyor, iş bitince pencere kapanıyor."; break;
                case "kullanici": neden = "Masaüstünden, bir klasörden ya da Başlat'tan açılmış. İçindeki komut bitince pencere hemen kapanır, bu normaldir."; break;
                case "bilinmiyor": neden = "Açan program, wymcmd göremeden kapanmış. Aşağıdakilerle sonraki gelişinde bulunabilir."; break;
                default: neden = o.Baslik + " arka planda bir komut çalıştırıyor, komut bitince pencere kapanıyor."; break;
            }
            if (o.Surec != null && o.Bitis == null && o.Sure == null)
                Sonuc("\uE768", "Yazi", "Şu an açık", neden);
            else if (Sonuclar.Hata(o))
                Sonuc("\uE7BA", "Uyari", "Hatayla kapanıyor: " + Sonuclar.Kod(o.CikisKodu.Value), neden + " Son çalışmada iş tamamlanmamış olabilir.");
            else if (o.CikisKodu == 0)
                Sonuc("\uE73E", "Yesil", "İşini bitirip kapanıyor, hata yok", neden);
            else
                Sonuc("\uE946", "Yazi", o.CikisKodu != null ? "Pencere elle kapatılmış" : "Açılıp kapanıyor", neden);
        }

        // ---- çözümler ----

        void CozumYaz()
        {
            var o = secili;
            if (o == null) return;
            if (o.GorevYol == "" && o.Tur != "baslangic") { SonucYaz(o, null); CozumleriGoster(Cozumler(o, null, null)); return; }
            // görevin ya da başlangıç kaydının şu anki hâli arkada okunur
            if (o != cozumIcin) { SonucYaz(o, null); CozumleriGoster(new List<Cozum>()); }
            var is1 = new Thread(() =>
            {
                GorevHali h = o.GorevYol != "" ? Gorev.Hal(o.GorevYol) : null;
                bool? b = o.Tur == "baslangic" ? Adaylar.BaslangicAcikMi(o) : null;
                Ekranda(() => { if (secili != o) return; cozumIcin = o; SonucYaz(o, h, b); CozumleriGoster(Cozumler(o, h, b)); });
            }) { IsBackground = true };
            is1.SetApartmentState(ApartmentState.STA);
            is1.Start();
        }
        Olay cozumIcin;

        List<Cozum> Cozumler(Olay o, GorevHali g, bool? baslangic)
        {
            var l = new List<Cozum>();
            bool supheli = o.Uyari.Count > 0;
            if (supheli) l.Add(C("Virüs taraması yap", "Bakmaya değer bir işaret var. Önce Windows Güvenliği ile hızlı tarama yap.", "Taramayı aç", () => Calistir("windowsdefender://threat/", "")));

            switch (o.Tur)
            {
                case "gorev":
                    if (o.GorevYol == "" || g == null)
                    {
                        l.Add(C("Görev Zamanlayıcı'da bul", o.GorevYol == "" ? "Görevin adı kesin bulunamadı. " + o.Oneri : "Bu görev artık yok ya da okumaya iznimiz yok.", "Görev Zamanlayıcı", () => Calistir("taskschd.msc", "")));
                        break;
                    }
                    if (g.Penceresiz) l.Add(C("Penceresiz çalışıyor", "Görev işini yapıyor, siyah pencere göstermiyor. İstersen eski hâline dönebilirsin.", "Eski hâline döndür", () => GorevUygula(o, "goster", null)));
                    else if (g.Acik && g.Uygun) l.Add(C("Penceresiz çalıştır", "En iyi yol bu. Görev işini yapmaya devam eder, siyah pencere hiç görünmez.", "Penceresiz yap", () =>
                        Sor("Görev penceresiz çalışsın mı?", o.Baslik + " aynı işi görünmeden yapar. Görevin eski hâli yedeklenir, buradan geri alabilirsin. Bundan sonra Görev Zamanlayıcı bu görevin hata kodunu göstermeyebilir. Görevi kuran program güncellenirse ayar eski hâline dönebilir.", "Penceresiz yap", () => GorevUygula(o, "gizle", "Görev penceresiz yapıldı"))));
                    if (g.Acik) l.Add(C("Görevi tamamen kapat", o.GorevYol.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase) ? "Windows'un kendi görevi, kapatmak son çare olsun." : "Bu işe hiç ihtiyacın yoksa. Bir programın güncelleme ya da yedekleme işi olabilir.", "Görevi kapat", () =>
                        Sor("Bu görev kapatılsın mı?", o.Baslik + " bundan sonra kendiliğinden çalışmaz. İstediğinde buradan yeniden açabilirsin.", "Görevi kapat", () => GorevUygula(o, "kapat", "Görev kapatıldı"))));
                    else l.Add(C("Görev kapalı", "Artık çalışmıyor. Bir şey eksik kalırsa yeniden aç.", "Yeniden aç", () => GorevUygula(o, "ac", null)));
                    break;

                case "baslangic":
                    if (baslangic == null) l.Add(C("Başlangıç kaydı artık yok", "Windows açılırken bir daha çalışmaz.", "", null));
                    else if (baslangic == true) l.Add(C("Windows ile açılmasın", "Program silinmez, yalnız kendiliğinden başlamaz. İstediğinde buradan geri açabilirsin.", "Başlangıçtan kapat", () => BaslangicUygula(o, false)));
                    else l.Add(C("Başlangıçta kapalı", "Windows açılırken çalışmıyor.", "Yeniden aç", () => BaslangicUygula(o, true)));
                    break;

                case "hizmet":
                    l.Add(C("Hizmetin programını güncelle", "Pencere göstermesi çoğu zaman programın eski sürümündendir. Hizmetin hangi programa ait olduğuna aşağıdaki dosya yolundan bak.", "Yüklü uygulamalar", () => Calistir("ms-settings:appsfeatures", "")));
                    l.Add(C("Hizmeti durdurup dene", "Listede \"" + o.Baslik + "\" adını bul, sağ tıklayıp Durdur de. Pencere gelmez olursa sebep odur. Tanımadığın Windows hizmetlerine dokunma.", "Hizmetleri aç", () => Calistir("services.msc", "")));
                    break;

                case "kullanici":
                    if (AcikKomut(o) != null && !supheli) l.Add(AcikTut(o, "Hemen kapanıyorsa ne yazdığını gör"));
                    l.Add(C("Sen açmadıysan başlangıca bak", "Windows açılınca kendiliğinden başlayan programların arasında olabilir.", "Başlangıç ayarları", () => Calistir("ms-settings:startupapps", "")));
                    break;

                case "bilinmiyor":
                    if (!NobetciKur.Acik) l.Add(C("Nöbetçiyi aç", "wymcmd kapalıyken de kaydeder. Ne kadar erken başlarsa açanı görme ihtimali o kadar artar.", "Nöbetçiyi aç", () => NobetciAyarla(true)));
                    l.Add(C("Olası açanlara bak", "Siyah pencere açabilecek görevler ve başlangıç programları arasında tanıdık bir şey var mı?", "Listeyi göster", () => Bul<RadioButton>("Olasi").IsChecked = true));
                    break;

                default:
                    l.Add(C("Programı güncelle", o.Baslik + " içinden ya da kendi sitesinden son sürüme geç. Pencereyi gizlemeyi unutan sürümler çoğu zaman güncellemeyle düzelir. Kullanmıyorsan kaldır.", "Yüklü uygulamalar", () => Calistir("ms-settings:appsfeatures", "")));
                    l.Add(C("Kendiliğinden açılmasın", "Programı yalnız ihtiyacın olunca açarsan arka planda pencere de açamaz.", "Başlangıç ayarları", () => Calistir("ms-settings:startupapps", "")));
                    if (o.Aday == null && !ayar.Kucultulen.Contains(o.Anahtar)) l.Add(C("Pencereyi önünden çek", "Programdan vazgeçemiyorsan pencere gelince görev çubuğuna insin. Çok hızlı kapananlar yine bir an görünebilir.", "Kendiliğinden küçült", () => { ayar.Kucultulen.Add(o.Anahtar); ayar.Yaz(); Yenile(); }));
                    break;
            }

            if (Sonuclar.Hata(o) && !supheli && (o.Tur == "gorev" || o.Tur == "baslangic") && AcikKomut(o) != null) l.Add(AcikTut(o, "Hatanın ne olduğunu gör"));

            if (o.Aday == null && o.Tur != "bilinmiyor")
            {
                var t = TakipBul(o);
                if (t == null) l.Add(C("Başka yolla çözdüysen", "Söyle, takip edeyim. Bir daha gelirse haber veririm, gelmezse çözüldüğünü yazarım.", "Çözdüm, takip et", () => { TakipBaslat(o, "Kendin çözdün"); Yenile(); }));
                else l.Add(C("Takip açık", "Başlangıcı " + t.Zaman.ToString("dd.MM.yyyy HH:mm") + ".", "Takibi bırak", () => { ayar.Takipler.Remove(t); ayar.Yaz(); Yenile(); }));
            }
            return l;
        }

        Cozum AcikTut(Olay o, string baslik)
        {
            return C(baslik, "Aynı komutu bir kez daha çalıştırır, bu kez pencere kapanmaz. Yazdıklarını ve hatayı okuyabilirsin.", "Açık tutarak çalıştır", () =>
                Sor("Bu komut yeniden çalıştırılsın mı?", Yazim.Kisalt(o.Komut, 400) + "\n\nKomut ne yapıyorsa bir kez daha yapar. Tanımıyorsan çalıştırma.", "Çalıştır", () =>
                {
                    string hedef = Yazim.Hedef(o);
                    try
                    {
                        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), AcikKomut(o))
                        { UseShellExecute = true, WorkingDirectory = hedef != null ? Path.GetDirectoryName(hedef) : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) });
                    }
                    catch (Exception e) { Kayit.Hata("açık tut", e); }
                }));
        }

        /// "cmd /c x" ise "/k x" (iş bitince kapanma), değilse komutun tamamı "/k" içinde. Çalıştırılamayacaksa null.
        public static string AcikKomut(Olay o)
        {
            var m = Regex.Match(o.Komut, "^\\s*(?:\"[^\"]*\\\\cmd\\.exe\"|\"?cmd(?:\\.exe)?\"?|[A-Za-z]:\\\\\\S*\\\\cmd\\.exe)(?=\\s|$)(.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (!m.Success) return o.Komut.Trim() == "" ? null : "/k \"" + o.Komut.Trim() + "\"";
            string arg = m.Groups[1].Value;
            var c = new Regex("(^|\\s)/c(?=[\\s\"]|$)", RegexOptions.IgnoreCase);
            return c.IsMatch(arg) ? c.Replace(arg, "$1/k", 1).Trim() : null;
        }

        void GorevUygula(Olay o, string is1, string takip)
        {
            Bul<ItemsControl>("Cozumler").IsEnabled = false;
            var is2 = new Thread(() =>
            {
                bool oldu = Gorev.Uygula(is1, o.GorevYol);
                Ekranda(() =>
                {
                    Bul<ItemsControl>("Cozumler").IsEnabled = true;
                    if (oldu)
                    {
                        if (takip != null) TakipBaslat(o, takip);
                        else ayar.Takipler.RemoveAll(t => t.Anahtar == o.Anahtar);
                        ayar.Yaz();
                    }
                    Yenile();
                    if (AdayKipi) AdaylariBul(); else adaylar = null;
                    if (!oldu) Sor("Görev değiştirilemedi", "Windows izin vermedi ya da onay penceresi kapatıldı. Görev olduğu gibi duruyor.", "Tamam", null);
                });
            }) { IsBackground = true };
            is2.SetApartmentState(ApartmentState.STA);
            is2.Start();
        }

        void BaslangicUygula(Olay o, bool acik)
        {
            if (!Adaylar.BaslangicAyarla(o, acik))
            {
                Sor("Buradan değiştirilemiyor", "Bu kayıt bilgisayarın bütün kullanıcıları için. Açılacak ayar ekranında \"" + o.Baslik + "\" anahtarını değiştir.", "Ayarı aç", () => Calistir("ms-settings:startupapps", ""));
                return;
            }
            if (acik) ayar.Takipler.RemoveAll(t => t.Anahtar == o.Anahtar); else TakipBaslat(o, "Başlangıçtan kapatıldı");
            ayar.Yaz();
            Yenile();
            if (AdayKipi) AdaylariBul(); else adaylar = null;
        }

        // ---- takip ----

        void TakipBaslat(Olay o, string ne)
        {
            var grup = olaylar.Where(x => x.Anahtar == o.Anahtar).ToList();
            if (grup.Count == 0) return; // hiç yakalanmamış aday; takip edilecek bir şey yok
            ayar.Takipler.RemoveAll(t => t.Anahtar == o.Anahtar);
            ayar.Takipler.Add(new Takip { Anahtar = o.Anahtar, Ne = ne, Zaman = DateTime.Now, Duzen = Yazim.DuzenDk(grup) });
            ayar.Yaz();
        }

        DateTime takipSaat = DateTime.Now, takipYazim = DateTime.Now;

        /// Yarım dakikada bir: izlenen süreyi ekler, yeterince geçtiyse haber verir.
        void TakipIsle()
        {
            double dk = Math.Min(1, (DateTime.Now - takipSaat).TotalMinutes); // uykuda geçen süre sayılmaz
            takipSaat = DateTime.Now;
            if (izleyici.Duraklatildi || ayar.Takipler.Count == 0) return;
            bool yeni = false, yaz = (DateTime.Now - takipYazim).TotalMinutes > 5;
            foreach (var t in ayar.Takipler)
            {
                t.IzlenenDk += dk;
                if (t.Bildirildi || !t.Yetti || SonrakiSayi(t) > 0) continue;
                t.Bildirildi = yaz = yeni = true;
                var o = olaylar.LastOrDefault(x => x.Anahtar == t.Anahtar);
                if (o != null && ayar.Bildirim && !(ayar.TamEkrandaSus && TamEkran())) bildirim.Haber("Çözüldü görünüyor: " + o.Baslik, t.Ne + ", o zamandan beri siyah pencere gelmedi.");
            }
            if (yeni) Yenile();
            if (yaz) { takipYazim = DateTime.Now; ayar.Yaz(); }
        }

        // ---- bilgisayar kontrolü ----

        List<Olay> denetimler;
        bool KontrolKipi { get { return Bul<RadioButton>("Kontrol").IsChecked == true; } }

        void KontrolEt()
        {
            if (kontrolde) return;
            kontrolde = true;
            bool b = BaslangictaMi(), n = NobetciKur.Acik;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var l = Kontrol.Bak(b, n);
                Ekranda(() =>
                {
                    kontrolde = false;
                    string eski = secili != null && secili.Denetleme != null ? secili.Baslik : null;
                    denetimler = l;
                    if (KontrolKipi) { if (eski != null) secili = l.Find(x => x.Baslik == eski); Yenile(); }
                });
            });
        }
        bool kontrolde;

        void DenetlemeYaz(Olay o)
        {
            var d = o.Denetleme;
            Bul<TextBlock>("DTur").Text = "Bilgisayar kontrolü";
            Bul<TextBox>("DBaslik").Text = o.Baslik;
            Sonuc(d.Sorun ? "\uE7BA" : "\uE73E", d.Sorun ? "Uyari" : "Yesil", d.Sorun ? "Bakmaya değer" : "Sorun yok", d.Sonuc);
            CozumleriGoster(d.Sorun ? new List<Cozum> { C(d.Dugme == "" ? "Ne yapabilirsin" : d.Dugme, d.Cozum, d.Dugme, () => DenetlemeDuzelt(d)) } : new List<Cozum>());
        }

        void DenetlemeDuzelt(Denetleme d)
        {
            switch (d.Is)
            {
                case "nobetci": NobetciAyarla(true); break;
                case "regedit": Calistir("regedit.exe", ""); break;
                case "tarama": Calistir("windowsdefender://threat/", ""); break;
                case "ortam": Calistir("rundll32.exe", "sysdm.cpl,EditEnvironmentVariables"); break;
                case "autorun":
                    Sor("Açılış komutu kaldırılsın mı?", "Komut İstemi bundan sonra bu komutu çalıştırmadan açılır. Eski değer kayıt klasöründeki yedek\\autorun.txt dosyasına yazılır.", "Kaldır", () =>
                    {
                        try
                        {
                            using (var k = Registry.CurrentUser.OpenSubKey(Kontrol.AutoRunYolu, true))
                            {
                                string yer = Path.Combine(Kayit.Klasor, "yedek");
                                Directory.CreateDirectory(yer);
                                File.AppendAllText(Path.Combine(yer, "autorun.txt"), DateTime.Now + "  " + k.GetValue("AutoRun") + Environment.NewLine);
                                k.DeleteValue("AutoRun");
                            }
                        }
                        catch (Exception e) { Kayit.Hata("autorun", e); }
                        KontrolEt();
                    });
                    break;
            }
        }
    }
}
