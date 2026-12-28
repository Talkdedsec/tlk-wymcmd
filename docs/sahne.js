// Kapaktaki küçük gösteri: pencere bir an görünür, kapanır, wymcmd adını söyler.
{
  const ornekler = [
    ['C:\\Araclar>yedekle.bat', '0,6', 'Siyah pencere açtı, 9. kez', 'Dosya Yedekleme', 'Zamanlanmış görev, 30 dakikada bir'],
    ['powershell.exe -File C:\\Oyun\\guncelle.ps1', '0,8', 'Siyah pencere açtı, 3. kez', 'Oyun Başlatıcı', 'Program, kendini güncelliyor'],
    ['net start "Yazici Servisi"', '0,4', 'Siyah pencere açtı', 'Yazıcı Yardımcısı', 'Windows hizmeti']
  ];
  const sahne = document.getElementById('sahne');
  const yaz = (id, metin) => { document.getElementById(id).textContent = metin; };
  let sira = 0, saatler = [];

  const oyna = () => {
    saatler.forEach(clearTimeout);
    const [komut, sure, kez, kim, tur] = ornekler[sira++ % ornekler.length];
    sahne.className = 'sahne oynuyor';
    yaz('komut', komut); yaz('sure', sure);
    const acik = parseFloat(sure.replace(',', '.')) * 1000;
    saatler = [
      setTimeout(() => sahne.classList.add('gorundu'), 350),
      setTimeout(() => { sahne.className = 'sahne oynuyor bitti'; }, 350 + acik),
      setTimeout(() => {
        yaz('kez', kez); yaz('kim', kim); yaz('tur', tur);
        sahne.className = 'sahne bitti';
      }, 700 + acik)
    ];
  };

  document.getElementById('tekrar').addEventListener('click', () => {
    sahne.scrollIntoView({ block: 'nearest' });
    oyna();
  });
  if (!matchMedia('(prefers-reduced-motion: reduce)').matches) setTimeout(oyna, 1200);
}
