<p align="center"><img src="docs/img/paylas.png" alt="wymcmd: Siyah pencereyi kim açtı?" width="920"></p>

# wymcmd

Bir an görünüp kapanan siyah (cmd, PowerShell) pencereyi yakalar; ne çalıştığını, kimin açtığını ve nasıl durduracağını söyler.

[English](README.md) · [Site](https://talkdedsec.github.io/tlk-wymcmd/) · [v2'yi indir](https://github.com/Talkdedsec/tlk-wymcmd/releases/latest) · [v1'i indir](https://github.com/Talkdedsec/tlk-wymcmd/releases/tag/v0.4.4)

| Sürüm | Durum |
|---|---|
| **v2** | Güncel sürüm. Yeni baştan yazıldı, geliştirme burada sürüyor. Türkçe ve İngilizce. |
| **v1** (0.4.4 ve öncesi) | **Artık güncelleme almıyor.** [Kodu](https://github.com/Talkdedsec/tlk-wymcmd/tree/v1) ve [son sürümü](https://github.com/Talkdedsec/tlk-wymcmd/releases/tag/v0.4.4) duruyor. |

![Program ekranı, örnek kayıtlarla](docs/img/ekran.png)

## Ne yapar

- **Kim açtı:** program, zamanlanmış görev, Windows hizmeti ya da başlangıç programı
- **Ne oldu:** tam komut, ne kadar açık kaldığı, hata verip vermediği, kaç dakikada bir geldiği
- **Nasıl çözerim:** görevi penceresiz çalıştırma ya da kapatma, başlangıçtan çıkarma, komutu açık tutarak yeniden çalıştırma
- **Çözüldü mü:** uygulanan çözümü takip eder, pencere yine gelirse söyler
- **Nöbetçi:** istersen program kapalıyken de kaydeder, Windows ile kendisi başlar
- **Emin değilse söyler:** görevi Windows'un verdiği işlem numarasından bulur. Yalnız tahmin edebiliyorsa bunu yazar ve görevi değiştiren düğme göstermez
- **Gizlenmiş komutlar:** `-EncodedCommand` ile yazılmış PowerShell komutlarını okunur hâle getirir

## Kullanım

1. [Son sürümden](https://github.com/Talkdedsec/tlk-wymcmd/releases/latest) `wymcmd.exe` dosyasını indir, kalıcı bir klasöre koy ve çalıştır. Kurulum ve yönetici izni istemez.
2. Sağ üstteki çarktan **Kapalıyken de kaydet** ayarını aç.
3. Siyah pencere gelince bildirimdeki **Nasıl çözerim** düğmesine bas.

Program dijital imzalı olmadığı için Windows ilk açılışta uyarabilir. Dili Windows'a göre seçer, ayarlardan değiştirebilirsin.

### Dışa aktarma

Ayarlar > **Kayıtları dışa aktar**, ya da ekranı açmadan:

```powershell
.\wymcmd.exe --export kayitlar.csv
```

`.csv` ve `.json` yazar. Çıkış kodu 0 ise dosya yazılmıştır, 1 ise yazılamamıştır.

### Teknik kullanıcılar için

**Uzman modu** (ayarlarda, kapalı gelir) işlem numarasını, bitiş kodunu, dosyanın SHA-256 özetini, tam zinciri ve **JSON kopyala** düğmesini ekler. Bir programı o an ya da aynı açan aynı komutu her çalıştırdığında sonlandırabilir. Bu kural önce onay ister, yalnız wymcmd açıkken işler ve tahminle hiç çalışmaz. Windows'un kendi işlemleri, kurulumlar ve disk araçları hiç sonlandırılmaz.

**`wymcmd-cli.exe`** ayrı komut satırı sürümüdür. Tek başına çalışır, aynı kayıtları okur:

```powershell
.\wymcmd-cli.exe watch
.\wymcmd-cli.exe why
.\wymcmd-cli.exe history --days 3 --find yedek
.\wymcmd-cli.exe openers --json
```

| Komut | Ne yapar |
|---|---|
| `watch` | pencereleri açıldıkça gösterir; `--find`, `--count`, `--for`, eşleşeni sonlandırmak için `--end` |
| `why [id]` | bir pencere hakkında bilinen her şey |
| `list`, `openers`, `export` | kayıtlar, tek tek ya da açana göre |
| `history` | hiçbir şey izlemiyorken başlatılan programlar, Windows kayıtlarından: görev geçmişi, Güvenlik (4688), Sysmon, PowerShell betikleri |
| `sources` | bu kayıtlardan hangisi okunabiliyor, kapalıysa hangi komutla açılır |
| `tasks`, `task hide\|restore\|off\|on` | pencere açabilecek görevler ve onları değiştirme |
| `tree <pid>`, `check` | süreç ağacı ve Komut İstemi'ni etkileyen ayarlar |

`help` ve `version` dışındaki her komut `--json` alır. Çıkış kodları: 0 tamam, 1 hata, 2 yönetici izni gerek, 3 kayıt kapalı, 4 bulunamadı.

### Hiçbir şey izlemiyorken çalışan görevler

Ayarlar > **Kapalıyken çalışan görevlere bak**, Windows'un görev geçmişindeki son 7 günü okur. Bu geçmiş çoğu bilgisayarda kapalıdır; wymcmd açmayı önerir, bir kez yönetici onayı ister.

## Kaldırma

Ayarlar > **wymcmd'yi kaldır**, ya da ekranı açmadan:

```powershell
.\wymcmd.exe --uninstall
```

Nöbetçiyi durdurur; dosyalarını, Windows ile başlama kayıtlarını, bütün pencere kayıtlarını ve ayarları siler. Sonra `wymcmd.exe` dosyasını sen silersin. Penceresiz yaptığın görevler öyle çalışmaya devam eder; eski hâline döndüreceksen önce onu yap.

## v1'den geliyorsan

v2 aynı işi yapan ayrı bir program, v1'in üstüne kurulmaz ve kayıtlarını almaz. v1'i kaldırmak için kendi komutunu kullan: `wymcmd uninstall --purge`.

v1'deki şunlar v2'de yok: kara kutu, arka plan hizmeti, desenli kurallar, risk puanı ve ARM64'e özel sürüm. Bunlara ihtiyacın varsa v1 çalışmaya devam eder, ama güncellenmez.

## Kendin derle

Windows'un içindeki C# derleyicisini kullanır, ek kurulum gerekmez:

```powershell
powershell -ExecutionPolicy Bypass -File .\derle.ps1
```

Testler: `.\test.ps1`. `.\test.ps1 -Gercek` ayrıca gerçek pencereler açar ve iki geçici zamanlanmış görev kurup siler.

## Gizlilik

Kayıtlar bilgisayarında kalır, internete gönderilmez. "İnternette ara" dersen tarayıcında yalnız programın ya da görevin adı aranır. Komut satırlarında şifre geçebileceği için `kayitlar` klasörünü paylaşma.

## Sınırları

- Yalnız program ya da nöbetçi çalışırken gelen pencereleri yakalar.
- Birkaç milisaniyede kapanan pencere kaydedilir, ama açanı bilinmeyebilir.
- Açık bir Terminal'e yeni sekme olarak gelenleri saymaz.
- En çok 5.000 kayıt tutar. Dolunca önce en sık gelenlerin eskileri silinir; her açanın son 20 kaydı kalır.
- Pencerenin kime ait olduğu Windows'tan öğrenilemezse sahibi tahmin edilir ve tahmin olduğu yazılır.
- 64 bit Windows 11'de denendi. Windows 10'da, yönetici izniyle çalışan programların ve hizmetlerin açtığı pencerelerde denenmedi.
- Sonlandırma genelde anında olur; Windows Terminal'de pencerenin kimin olduğu öğrenilene kadar birkaç saniye sürebilir. Tahmin edilen hiç sonlandırılmaz.
- Güvenlik günlüğü ve Sysmon okuma yalnız örnek kayıtlarla denendi, bunların açık olduğu bir bilgisayarda denenmedi. `history` başlatılan programları listeler, görülen pencereleri değil. Çok büyük günlükte en yeni bölümü okur ve bunu yazar.
- Virüs programı değildir; şüpheli komut işareti yalnız uyarıdır.

## Lisans

Kaynağı açık ama açık kaynak değil: kullanmak ücretsiz; değiştirmek, yeniden dağıtmak ve satmak yasak. Bkz. [LICENSE](LICENSE).

---

[Talkdedsec](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec)
