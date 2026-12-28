using System.Text.RegularExpressions;

namespace Wymcmd
{
    /// Sık görülen programların ve komutların sade açıklaması. Ada bakar; dosyanın gerçekten o program olduğunu kanıtlamaz.
    static class Bilinen
    {
        static readonly string[,] Acanlar =
        {
            { @"OfficeBackgroundTaskHandler|officec2rclient|\\Microsoft\\Office\\", "Microsoft Office'in arka planda güncelleme ve bakım işi." },
            { @"MicrosoftEdgeUpdate|GoogleUpdat|BraveSoftwareUpdate|\\Mozilla\\", "İnternet tarayıcının kendini güncelleyen parçası." },
            { @"\\nvcontainer\.exe|NVIDIA Corporation|\bNvTm", "NVIDIA ekran kartı yazılımının arka plan işi." },
            { @"\\Adobe\\|AdobeARM", "Adobe programlarının güncelleme ya da lisans işi." },
            { @"\bdsregcmd\b", "Windows'un iş ve okul hesabı bağlantısını denetleyen parçası." },
            { @"\bCompatTelRunner\b", "Windows'un güncelleme uyumluluğu için bilgi toplayan parçası." },
            { @"\\Code\.exe", "Visual Studio Code ya da bir eklentisi komut çalıştırıyor." },
            { @"\\(Docker Desktop|com\.docker[^\\]*)\.exe", "Docker arka planda komut çalıştırıyor." },
            { @"\\(steam|EpicGamesLauncher)\.exe", "Oyun mağazası, oyun kurarken ya da başlatırken yardımcı komut çalıştırıyor." },
        };
        static readonly string[,] Komutlar =
        {
            { "schtasks", "zamanlanmış görevleri okuyor ya da değiştiriyor" }, { "reg", "Windows ayar kayıtlarını okuyor ya da değiştiriyor" },
            { "tasklist", "açık olan programları listeliyor" }, { "taskkill", "açık olan bir programı kapatıyor" },
            { "wmic", "bilgisayar bilgisini soruyor" }, { "ipconfig", "ağ bilgisini okuyor" }, { "netsh", "ağ ayarlarını okuyor ya da değiştiriyor" },
            { "ping", "ağ bağlantısını yokluyor ya da kısa süre bekliyor" }, { "curl", "internetten veri alıyor ya da gönderiyor" },
            { "git", "kod deposuyla ilgili bir iş yapıyor" }, { "node", "Node.js ile yazılmış bir programı çalıştırıyor" },
            { "python", "Python ile yazılmış bir programı çalıştırıyor" }, { "winget", "program kuruyor ya da güncelliyor" },
            { "nvidia-smi", "ekran kartının durumunu okuyor" }, { "adb", "bağlı Android cihazla konuşuyor" }, { "ffmpeg", "ses ya da video dönüştürüyor" },
        };

        public static string Anlat(Olay o)
        {
            string yer = o.Dosya + " " + o.GorevYol + " " + (o.Tur == "gorev" || o.Tur == "baslangic" ? o.Komut : ""), sonuc = "";
            for (int i = 0; i < Acanlar.GetLength(0); i++)
                if (Regex.IsMatch(yer, Acanlar[i, 0], RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) { sonuc = Dil.T(Acanlar[i, 1]); break; }

            // "cmd /c tasklist ..." gibi sarılmışsa içteki komuta bak
            string k = Regex.Replace(o.Komut, "^\\s*\"?([A-Za-z]:\\\\[^\"]*\\\\)?cmd(\\.exe)?\"?\\s+(/[a-z]\\S*\\s+)*", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            var m = Regex.Match(k, "^[\"\\s]*(?:[A-Za-z]:\\\\(?:[^\"<>|]*\\\\)?)?([\\w.-]+?)(?:\\.exe)?(?=[\"\\s]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (m.Success)
                for (int i = 0; i < Komutlar.GetLength(0); i++)
                    if (Izleyici.Es(m.Groups[1].Value, Komutlar[i, 0])) { sonuc += (sonuc == "" ? "" : " ") + Dil.T("Komut, {0}.", Dil.T(Komutlar[i, 1])); break; }
            return sonuc;
        }
    }
}
