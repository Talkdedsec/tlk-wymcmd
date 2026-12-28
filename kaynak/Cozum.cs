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

        int SonrakiSayi(Takip t) { return olaylar.Count(x => x.Anahtar == t.Anahtar && !x.Gecmis && x.Zaman > t.Zaman); }

        static string Sure(double dk)
        {
            if (dk < 60) return T("{0} dakika", Math.Max(1, (int)dk));
            return dk < 48 * 60 ? T("{0} saat", Math.Round(dk / 60, 1).ToString("0.#")) : T("{0} gün", (int)(dk / 1440));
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

        void CozumleriGoster(List<Cozum> l, string baslik = null)
        {
            for (int i = 0; i < l.Count; i++)
            {
                l[i].No = l.Count > 1 ? (i + 1) + "." : "";
                l[i].Bicim = (Style)Application.Current.Resources[i == 0 ? (object)"Ana" : typeof(Button)];
            }
            Bul<TextBlock>("CozumBaslik").Text = baslik ?? T("Nasıl çözerim");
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
                if (n > 0) Sonuc("\uE7BA", "Uyari", T("Çözüm yetmedi, {0} kez daha geldi", n), T("Denenen: {0} ({1}). Aşağıdaki sıradaki yolu dene.", T(t.Ne), Yazim.Kisa(t.Zaman)));
                else if (t.Yetti) Sonuc("\uE73E", "Yesil", T("Çözüldü görünüyor"), t.Duzen > 0 ? T("{0}. Önceden {1} arayla geliyordu, izlenen {2} içinde bir daha gelmedi.", T(t.Ne), Sure(t.Duzen), Sure(t.IzlenenDk)) : T("{0}. İzlenen {1} içinde bir daha gelmedi.", T(t.Ne), Sure(t.IzlenenDk)));
                else Sonuc("\uE823", "Yazi", T("Uygulandı, takip ediliyor"), T("{0}. Şimdilik gelmedi. Kesin demek için izleme açıkken yaklaşık {1} daha geçmeli.", T(t.Ne), Sure(t.GerekenDk - t.IzlenenDk)));
                return;
            }

            if (o.Aday != null)
            {
                bool acik = gorev != null ? gorev.Acik : baslangic ?? o.Aday.Acik;
                Sonuc(acik ? "\uE946" : "\uE73E", acik ? "Yazi" : "Yesil", acik ? T("Açık, çalışınca siyah pencere gösterebilir") : T("Kapalı, pencere açmaz"), acik ? T("Rahatsız ettiğinden emin değilsen dokunma. Pencere gerçekten gelirse \"Açanlar\" listesinde görürsün.") : "");
                return;
            }

            string neden;
            switch (o.Tur)
            {
                case "gorev": neden = T("Bu bir zamanlanmış görev. Windows onu zamanı gelince kendiliğinden çalıştırıyor, işi bitince pencere kapanıyor."); break;
                case "baslangic": neden = T("Windows açılırken kendiliğinden başlıyor, işi bitince pencere kapanıyor."); break;
                case "hizmet": neden = T("Bir Windows hizmeti arka planda komut çalıştırıyor, iş bitince pencere kapanıyor."); break;
                case "kullanici": if (o.Betik != "") { neden = T("Masaüstünden ya da Windows açılırken başlamış, ekranda görünmeyen bir betik komut çalıştırıyor: {0}. Bu betiği sen koymadıysan bakmaya değer.", BetikAdi(o)); break; }
                    neden = T("Masaüstünden, bir klasörden ya da Başlat'tan açılmış. İçindeki komut bitince pencere hemen kapanır, bu normaldir."); break;
                case "wmi": neden = T("Bir program ya da kalıcı bir kayıt bu komutu Windows'a çalıştırtmış. Asıl isteyen görünmüyor."); break;
                case "bilinmiyor": neden = T("Açan program, wymcmd göremeden kapanmış. Aşağıdakilerle sonraki gelişinde bulunabilir."); break;
                default: neden = T("{0} arka planda bir komut çalıştırıyor, komut bitince pencere kapanıyor.", Yazim.Baslik(o)); break;
            }
            if (o.SahipTahmin) neden += " " + T("Aynı anda birden çok pencere açıldı, bu pencerenin sahibi tahmin edildi.");
            if (o.Surec != null && o.Bitis == null && o.Sure == null)
                Sonuc("\uE768", "Yazi", T("Şu an açık"), neden);
            else if (Sonuclar.Hata(o))
                Sonuc("\uE7BA", "Uyari", T("Hatayla kapanıyor: {0}", Sonuclar.Kod(o.CikisKodu.Value)), neden + " " + T("Son çalışmada iş tamamlanmamış olabilir."));
            else if (o.CikisKodu == 0)
                Sonuc("\uE73E", "Yesil", T("İşini bitirip kapanıyor, hata yok"), neden);
            else
                Sonuc("\uE946", "Yazi", o.CikisKodu != null ? T("Pencere elle kapatılmış") : T("Açılıp kapanıyor"), neden);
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
            if (supheli) l.Add(C(T("Virüs taraması yap"), T("Bakmaya değer bir işaret var. Önce Windows Güvenliği ile hızlı tarama yap."), T("Taramayı aç"), () => Calistir("windowsdefender://threat/", "")));

            switch (o.Tur)
            {
                case "gorev":
                    if (o.GorevYol == "" || g == null)
                    {
                        l.Add(C(T("Görev Zamanlayıcı'da bul"), o.GorevYol == "" ? (o.GorevTahmin != "" ? T("Hangi görev olduğu kesinleşmedi, bu yüzden buradan değiştirmiyorum. En yakın tahmin: {0}", o.GorevTahmin) : T("Hangi görev olduğu bulunamadı. Görev Zamanlayıcı'da bu komutu çalıştıran görevi arayabilirsin.")) : T("Bu görev artık yok ya da okumaya iznimiz yok."), T("Görev Zamanlayıcı"), () => Calistir("taskschd.msc", "")));
                        if (o.GorevYol == "" && !Gunluk.Acik) l.Add(C(T("Sonrakinde kesin bulunsun"), T("Windows'un görev geçmişi açılırsa görevin adı işlem numarasından kesin öğrenilir. Bir kez yönetici onayı ister."), T("Geçmişi aç"), GunluguAc));
                        break;
                    }
                    if (g.Penceresiz) l.Add(C(T("Penceresiz çalışıyor"), T("Görev işini yapıyor, siyah pencere göstermiyor. İstersen eski hâline dönebilirsin."), T("Eski hâline döndür"), () => GorevUygula(o, "goster", null)));
                    else if (g.Acik && g.Uygun) l.Add(C(T("Penceresiz çalıştır"), T("En iyi yol bu. Görev işini yapmaya devam eder, siyah pencere hiç görünmez."), T("Penceresiz yap"), () =>
                        Sor(T("Görev penceresiz çalışsın mı?"), T("{0} aynı işi görünmeden yapar. Buradan geri alabilirsin. Bundan sonra Görev Zamanlayıcı bu görevin hata kodunu göstermeyebilir. Görevi kuran program güncellenirse ayar eski hâline dönebilir.", o.Baslik), T("Penceresiz yap"), () => GorevUygula(o, "gizle", T("Görev penceresiz yapıldı")))));
                    else if (g.Acik) l.Add(C(T("Pencere buradan gizlenemiyor"), T("Pencereyi görev değil, çalıştırdığı betik ya da program açıyor. Görevi kapatabilir ya da betiği düzeltebilirsin."), "", null));
                    if (g.Acik) l.Add(C(T("Görevi tamamen kapat"), o.GorevYol.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase) ? T("Windows'un kendi görevi, kapatmak son çare olsun.") : T("Bu işe hiç ihtiyacın yoksa. Bir programın güncelleme ya da yedekleme işi olabilir."), T("Görevi kapat"), () =>
                        Sor(T("Bu görev kapatılsın mı?"), T("{0} bundan sonra kendiliğinden çalışmaz. İstediğinde buradan yeniden açabilirsin.", o.Baslik), T("Görevi kapat"), () => GorevUygula(o, "kapat", T("Görev kapatıldı")))));
                    else l.Add(C(T("Görev kapalı"), T("Artık çalışmıyor. Bir şey eksik kalırsa yeniden aç."), T("Yeniden aç"), () => GorevUygula(o, "ac", null)));
                    break;

                case "baslangic":
                    if (baslangic == null) l.Add(C(T("Başlangıç kaydı artık yok"), T("Windows açılırken bir daha çalışmaz."), "", null));
                    else if (baslangic == true) l.Add(C(T("Windows ile açılmasın"), T("Program silinmez, yalnız kendiliğinden başlamaz. İstediğinde buradan geri açabilirsin."), T("Başlangıçtan kapat"), () => BaslangicUygula(o, false)));
                    else l.Add(C(T("Başlangıçta kapalı"), T("Windows açılırken çalışmıyor."), T("Yeniden aç"), () => BaslangicUygula(o, true)));
                    break;

                case "hizmet":
                    l.Add(C(T("Hizmetin programını güncelle"), T("Pencere göstermesi çoğu zaman programın eski sürümündendir. Hizmetin hangi programa ait olduğuna aşağıdaki dosya yolundan bak."), T("Yüklü uygulamalar"), () => Calistir("ms-settings:appsfeatures", "")));
                    l.Add(C(T("Hizmeti durdurup dene"), T("Listede \"{0}\" adını bul, sağ tıklayıp Durdur de. Pencere gelmez olursa sebep odur. Tanımadığın Windows hizmetlerine dokunma.", o.Baslik), T("Hizmetleri aç"), () => Calistir("services.msc", "")));
                    break;

                case "kullanici":
                    if (o.Betik != "" && File.Exists(Cozucu.IsAdi(o.Betik))) l.Add(C(T("Betiğe bak"), T("Pencereyi açan dosya bu: {0}. Tanımıyorsan silmeden önce virüs taraması yap.", Cozucu.IsAdi(o.Betik)), T("Klasörünü aç"), () => Calistir("explorer.exe", "/select,\"" + Cozucu.IsAdi(o.Betik) + "\"")));
                    if (AcikKomut(o) != null && !supheli) l.Add(AcikTut(o, T("Hemen kapanıyorsa ne yazdığını gör")));
                    l.Add(C(T("Sen açmadıysan başlangıca bak"), T("Windows açılınca kendiliğinden başlayan programların arasında olabilir."), T("Başlangıç ayarları"), () => Calistir("ms-settings:startupapps", "")));
                    break;

                case "wmi":
                    l.Add(C(T("Kalıcı kayıtlara bak"), T("Windows'a yerleştirilmiş komutları listeler, hiçbir şeyi değiştirmez. Yönetici onayı ister. Liste boşsa komutu açık olan bir program istemiştir."), T("Listeyi aç"), () => WmiListe()));
                    if (!supheli) l.Add(C(T("Virüs taraması yap"), T("Tanımadığın bir komutsa Windows Güvenliği ile hızlı tarama yap."), T("Taramayı aç"), () => Calistir("windowsdefender://threat/", "")));
                    break;

                case "bilinmiyor":
                    if (!NobetciKur.Acik) l.Add(C(T("Nöbetçiyi aç"), T("wymcmd kapalıyken de kaydeder. Ne kadar erken başlarsa açanı görme ihtimali o kadar artar."), T("Nöbetçiyi aç"), () => NobetciAyarla(true)));
                    l.Add(C(T("Olası açanlara bak"), T("Siyah pencere açabilecek görevler ve başlangıç programları arasında tanıdık bir şey var mı?"), T("Listeyi göster"), () => Bul<RadioButton>("Olasi").IsChecked = true));
                    break;

                default:
                    l.Add(C(T("Programı güncelle"), T("{0} içinden ya da kendi sitesinden son sürüme geç. Pencereyi gizlemeyi unutan sürümler çoğu zaman güncellemeyle düzelir. Kullanmıyorsan kaldır.", Yazim.Baslik(o)), T("Yüklü uygulamalar"), () => Calistir("ms-settings:appsfeatures", "")));
                    l.Add(C(T("Kendiliğinden açılmasın"), T("Programı yalnız ihtiyacın olunca açarsan arka planda pencere de açamaz."), T("Başlangıç ayarları"), () => Calistir("ms-settings:startupapps", "")));
                    if (o.Aday == null && !ayar.Kucultulen.Contains(o.Anahtar)) l.Add(C(T("Pencereyi önünden çek"), T("Programdan vazgeçemiyorsan pencere gelince görev çubuğuna insin. Çok hızlı kapananlar yine bir an görünebilir."), T("Kendiliğinden küçült"), () => { ayar.Kucultulen.Add(o.Anahtar); ayar.Yaz(); Yenile(); }));
                    break;
            }

            if (Sonuclar.Hata(o) && !supheli && (o.Tur == "gorev" || o.Tur == "baslangic") && AcikKomut(o) != null) l.Add(AcikTut(o, T("Hatanın ne olduğunu gör")));

            if (o.Aday == null && o.Tur != "bilinmiyor")
            {
                var t = TakipBul(o);
                if (t == null) l.Add(C(T("Başka yolla çözdüysen"), T("Söyle, takip edeyim. Bir daha gelirse haber veririm, gelmezse çözüldüğünü yazarım."), T("Çözdüm, takip et"), () => { TakipBaslat(o, "Kendin çözdün"); Yenile(); }));
                else l.Add(C(T("Takip açık"), T("Başlangıcı {0}.", Yazim.Kisa(t.Zaman)), T("Takibi bırak"), () => { ayar.Takipler.Remove(t); ayar.Yaz(); Yenile(); }));
            }
            return l;
        }

        Cozum AcikTut(Olay o, string baslik)
        {
            return C(baslik, T("Aynı komutu bir kez daha çalıştırır, bu kez pencere kapanmaz. Yazdıklarını ve hatayı okuyabilirsin."), T("Açık tutarak çalıştır"), () =>
                Sor(T("Bu komut yeniden çalıştırılsın mı?"), o.Komut + "\n\n" + T("Komut ne yapıyorsa bir kez daha yapar. Tanımıyorsan çalıştırma."), T("Çalıştır"), () =>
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

        static string BetikAdi(Olay o) { string y = Cozucu.IsAdi(o.Betik); return y.Substring(y.LastIndexOf('\\') + 1); }

        static void WmiListe()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                    "-NoProfile -NoExit -Command \"Get-CimInstance -Namespace root/subscription -ClassName __EventConsumer | Format-List Name, CommandLineTemplate, ExecutablePath, ScriptText\"") { UseShellExecute = true, Verb = "runas" });
            }
            catch (System.ComponentModel.Win32Exception) { } // onay verilmedi
        }

        /// "cmd /c x" ise "/k x" (iş bitince kapanma), değilse komutun tamamı "/k" içinde. Çalıştırılamayacaksa null.
        public static string AcikKomut(Olay o)
        {
            var m = Regex.Match(o.Komut, "^\\s*(?:\"[^\"]*\\\\cmd\\.exe\"|\"?cmd(?:\\.exe)?\"?|[A-Za-z]:\\\\\\S*\\\\cmd\\.exe)(?=\\s|$)(.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
            if (o.Komut.Length > 1500) return null; // onay ekranında tamamı okunamaz
            // cmd bu işaretleri kendine göre yorumlar, komut aynı komut olmaz
            if (!m.Success && o.Komut.IndexOfAny("&|<>^%\r\n".ToCharArray()) >= 0) return null;
            if (!m.Success) return o.Komut.Trim() == "" ? null : "/k \"" + o.Komut.Trim() + "\"";
            string arg = m.Groups[1].Value;
            // yalnız baştaki seçenekler arasındaki /c; komutun içinde geçen "/c" yazısına dokunulmaz
            var c = new Regex("^((?:\\s*/(?![ck])[a-z](?::\\S+)?)*\\s*)/c(?=[\\s\"]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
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
                    if (!oldu) Sor(T("Görev değiştirilemedi"), T("Windows izin vermedi ya da onay penceresi kapatıldı. Görev olduğu gibi duruyor."), T("Tamam"), null);
                });
            }) { IsBackground = true };
            is2.SetApartmentState(ApartmentState.STA);
            is2.Start();
        }

        void BaslangicUygula(Olay o, bool acik)
        {
            if (!Adaylar.BaslangicAyarla(o, acik))
            {
                Sor(T("Buradan değiştirilemiyor"), T("Bu kayıt bilgisayarın bütün kullanıcıları için. Açılacak ayar ekranında \"{0}\" anahtarını değiştir.", o.Baslik), T("Ayarı aç"), () => Calistir("ms-settings:startupapps", ""));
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
                if (o != null && ayar.Bildirim && !(ayar.TamEkrandaSus && TamEkran())) bildirim.Haber(T("Çözüldü görünüyor: {0}", Yazim.Baslik(o)), T("{0}, o zamandan beri siyah pencere gelmedi.", T(t.Ne)));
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
            Bul<TextBlock>("DTur").Text = T("Bilgisayar kontrolü");
            Bul<TextBox>("DBaslik").Text = o.Baslik;
            Sonuc(d.Sorun ? "\uE7BA" : "\uE73E", d.Sorun ? "Uyari" : "Yesil", d.Sorun ? T("Bakmaya değer") : T("Sorun yok"), d.Sonuc);
            CozumleriGoster(d.Sorun || d.Dugme != "" ? new List<Cozum> { C(d.Dugme == "" ? T("Ne yapabilirsin") : d.Dugme, d.Cozum, d.Dugme, () => DenetlemeDuzelt(d)) } : new List<Cozum>());
        }

        void DenetlemeDuzelt(Denetleme d)
        {
            switch (d.Is)
            {
                case "gunluk": GunluguAc(); break;
                case "nobetci": NobetciAyarla(true); break;
                case "regedit": Calistir("regedit.exe", ""); break;
                case "tarama": Calistir("windowsdefender://threat/", ""); break;
                case "ortam": Calistir("rundll32.exe", "sysdm.cpl,EditEnvironmentVariables"); break;
                case "autorun":
                    Sor(T("Açılış komutu kaldırılsın mı?"), T("Komut İstemi bundan sonra bu komutu çalıştırmadan açılır. Eski değer kayıt klasöründeki yedek\\autorun.txt dosyasına yazılır."), T("Kaldır"), () =>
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
