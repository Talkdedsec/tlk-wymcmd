<p align="center"><img src="docs/img/banner.png" alt="wymcmd: Siyah pencereyi kim açtı?" width="920"></p>

# wymcmd

Bir an görünüp kapanan siyah (cmd, PowerShell) pencereyi yakalar; ne çalıştığını, kimin açtığını ve nasıl durduracağını söyler.

[English](README.md) · [Site](https://talkdedsec.github.io/tlk-wymcmd/) · [İndir](https://github.com/Talkdedsec/tlk-wymcmd/releases/latest)

| Sürüm | Durum |
|---|---|
| **v2** | Güncel sürüm. Yeni baştan yazıldı, geliştirme burada sürüyor. |
| **v1** (0.4.4 ve öncesi) | **Artık güncelleme almıyor.** [Kodu](https://github.com/Talkdedsec/tlk-wymcmd/tree/v1) ve [son sürümü](https://github.com/Talkdedsec/tlk-wymcmd/releases/tag/v0.4.4) duruyor. |

![Program ekranı, örnek kayıtlarla](docs/img/ekran.png)

## Ne yapar

- **Kim açtı:** program, zamanlanmış görev, Windows hizmeti ya da başlangıç programı
- **Ne oldu:** tam komut, ne kadar açık kaldığı, hata verip vermediği, kaç dakikada bir geldiği
- **Nasıl çözerim:** görevi penceresiz çalıştırma ya da kapatma, başlangıçtan çıkarma, komutu açık tutarak yeniden çalıştırma
- **Çözüldü mü:** uygulanan çözümü takip eder, pencere yine gelirse söyler
- **Nöbetçi:** istersen program kapalıyken de kaydeder, Windows ile kendisi başlar

## Kullanım

1. [Son sürümden](https://github.com/Talkdedsec/tlk-wymcmd/releases/latest) `wymcmd.exe` dosyasını indir, kalıcı bir klasöre koy ve çalıştır. Kurulum ve yönetici izni istemez.
2. Sağ üstteki çarktan **Kapalıyken de kaydet** ayarını aç.
3. Siyah pencere gelince bildirimdeki **Nasıl çözerim** düğmesine bas.

Program dijital imzalı olmadığı için Windows ilk açılışta uyarabilir.

## v1'den geliyorsan

v2 aynı işi yapan ayrı bir program, v1'in üstüne kurulmaz ve kayıtlarını almaz. v1'i kaldırmak için kendi komutunu kullan: `wymcmd uninstall --purge`.

v1'deki şunlar v2'de yok: komut satırı, Windows kayıtlarından geçmişi çıkarma, kara kutu, kurallar, dışa aktarma ve İngilizce arayüz. Bunlara ihtiyacın varsa v1 çalışmaya devam eder, ama güncellenmez.

## Kendin derle

Windows'un içindeki C# derleyicisini kullanır, ek kurulum gerekmez:

```powershell
powershell -ExecutionPolicy Bypass -File .\derle.ps1
```

## Gizlilik

Kayıtlar bilgisayarında kalır, internete gönderilmez. "İnternette ara" dersen tarayıcında yalnız programın ya da görevin adı aranır. Komut satırlarında şifre geçebileceği için `kayitlar` klasörünü paylaşma.

## Sınırları

- Yalnız program ya da nöbetçi çalışırken gelen pencereleri yakalar.
- Açık bir Terminal'e yeni sekme olarak gelenleri saymaz.
- 64 bit Windows 11'de denendi. Windows 10'da, yönetici izniyle çalışan programların ve hizmetlerin açtığı pencerelerde denenmedi.
- Virüs programı değildir; şüpheli komut işareti yalnız uyarıdır.

## Lisans

Kaynağı açık ama açık kaynak değil: kullanmak ücretsiz; değiştirmek, yeniden dağıtmak ve satmak yasak. Bkz. [LICENSE](LICENSE).

---

[Talkdedsec](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec)
