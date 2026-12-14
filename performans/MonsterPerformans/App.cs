using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using MonsterKontrol.Dchu;
using MonsterPerformans.Cekirdek;
using MonsterPerformans.Cekirdek.Fan;
using MonsterPerformans.Cekirdek.Guc;
using MonsterPerformans.Cekirdek.Sensorler;

namespace MonsterPerformans;

public static class App
{
    public static string? DonanimHatasi { get; private set; }
    public static string? DllYolu { get; private set; }
    public static bool NvmlVar { get; private set; }

    /// <summary>Son 5 dk (1 Hz), yalnız bellekte. Yalnız arayüz iş parçacığında yazılır ve okunur.</summary>
    public static Gecmis<Olcum> Gecmis { get; } = new(300);
    public static string? PlanAdi { get; private set; }
    public static event Action<Olcum>? YeniOlcum;

    /// <summary>Ana pencere görünür (Monster Kontrol yazar). Kapalıyken yalnız sıcaklık ve fan okunur.</summary>
    public static volatile bool PencereAcik;

    /// <summary>Kullanıcı profilleri ve tepsi profili. Yalnız arayüz iş parçacığında.</summary>
    public static PerformansAyarlari Ayarlar { get; private set; } = new();

    /// <summary>Bu oturumda son uygulanan profil. Açılışta null: uygulama açılırken donanıma yazmaz.</summary>
    public static string? EtkinProfil { get; private set; }

    /// <summary>Son uygulamanın adım adım özeti (pano durum satırı).</summary>
    public static string? SonIslem { get; private set; }

    /// <summary>Bir uygulama sürüyor: tüm profil düğmeleri griye döner (iki profilin yazmaları karışmasın).</summary>
    public static bool Uygulaniyor { get; private set; }

    public static bool DonanimVar => _uygulayici is not null;

    /// <summary>"Ölçüm yap" sürüyor. Profil düğmeleri griye döner; acil durum yine çalışır.</summary>
    public static bool OlcumSuruyor { get; private set; }

    /// <summary>Kullanıcının profil yazması beklemeli.</summary>
    public static bool Mesgul => Uygulaniyor || OlcumSuruyor;

    /// <summary>Profil listesi, etkin profil ya da uygulama durumu değişti.</summary>
    public static event Action? DurumDegisti;

    /// <summary>Çıkış başladı: pencere kapanışı artık tepsiye gizlemez.</summary>
    public static bool Cikiliyor { get; private set; }

    static ProfilUygulayici? _uygulayici;
    static FanKontrol? _fan;
    static bool _fanDegisti; // fan bu oturumda otomatikten çıkarıldı: çıkışta güvenli duruma dön (bekçi yok)

    /// <summary>Kullanıcının son seçtiği profil: acil durum bunun kısılmış halini yazar, bitince bunu geri yükler.</summary>
    static Profil? _temel;
    static readonly AcilDurum _acil = new();
    static AcilKademe _uygulananKademe;

    /// <summary>Uygulanmış acil kademe (Yok: acil durum yok).</summary>
    public static AcilKademe AcilKademe => _uygulananKademe;

    static DchuCihazi? _dchu;
    static PdhSayaclari? _pdh;
    static Nvml? _nvml;
    static readonly CancellationTokenSource _dur = new();
    static Task? _ornekleme;
    static Dispatcher _arayuz = null!;

    /// <summary>Pencere ve tepsi dışında her şeyi başlatır (Monster Kontrol çağırır).</summary>
    public static void Baslat(Dispatcher arayuz)
    {
        _arayuz = arayuz;
        try
        {
            _dchu = new DchuCihazi();
            DllYolu = _dchu.DllYolu;
            _fan = new FanKontrol(_dchu);
            _uygulayici = new ProfilUygulayici(_dchu, new WindowsGucPlani(), _fan);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException) { DonanimHatasi = ex.Message; }
        _pdh = new PdhSayaclari();
        _nvml = Nvml.Ac();
        NvmlVar = _nvml is not null;
        Ayarlar = PerformansAyarlari.Oku(PerformansAyarlari.VarsayilanYol);
        AyarlariYansit();

        // Açılışta yalnız okuma; yeniden uygulama ayarı açıksa son profil 3 sn sonra yazılır
        if (_dchu is not null)
        {
            _ornekleme = Task.Run(() => Ornekle(new Ornekleyici(_dchu, _pdh, _nvml), _dur.Token));
            _ = YenidenUygula("Açılış");
            SystemEvents.PowerModeChanged += GucDegisti;
        }

        WindowsIleBaslat.YoluTazele();
    }

    /// <summary>1 Hz; DCHU ve PDH okumaları bloklar, arayüz iş parçacığında yapılmaz.</summary>
    static async Task Ornekle(Ornekleyici ornekleyici, CancellationToken dur)
    {
        var plan = new WindowsGucPlani();
        using var saat = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            do
            {
                try
                {
                    var o = ornekleyici.Oku(PencereAcik || OlcumSuruyor); // "Ölçüm yap" GHz ister
                    var ad = WindowsGucPlani.Ad(plan.Etkin);
                    _ = _arayuz.BeginInvoke(() =>
                    {
                        Gecmis.Ekle(o);
                        PlanAdi = ad;
                        YeniOlcum?.Invoke(o);
                        AcilKontrol(o);
                    });
                    FanDongusu(o);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Debug.WriteLine($"Örnek alınamadı: {ex.Message}"); // tek örnek kaçar, döngü sürer
                }
            } while (await saat.WaitForNextTickAsync(dur));
        }
        catch (OperationCanceledException) { }
    }

    // true başlar: önceki oturum çöktüyse asılı kalan 0x68 sabit hızı ilk örnekte 0x69 ile temizlenir
    static bool _yazilimFani = true;
    static int? _sonGpuC;
    static int _cpuFan, _gpuFan; // son yazılan %: FanEgrisi.Yumusat inişi buna göre sınırlar
    static uint _sonFanYazisi;
    static int _fanYenile = 1; // 1: değer aynı olsa da yaz (açılış, profil yazıldı, uykudan dönüş)
    static readonly SicaklikSuzgeci _cpuSuzgeci = new(), _gpuSuzgeci = new();
    // Dengeli ve Sessiz'in fanı; profil değişince yeniden kurulur. Yalnız örnekleyici iş parçacığında
    static KademeliFan? _kademeli;
    static Profil? _kademeliProfili;

    /// <summary>
    /// Örnekleyici iş parçacığında, 1 Hz. Özel fanlı profilde (acil yokken; acilin her kademesi fanları Maksimum yapar)
    /// fanları EC değil uygulama yönetir: iki eğri hesaplanıp 0x68 ile yazılır (kısılma noktasında %100, iniş saniyede
    /// 1 puan). EC'nin eğrisine dönüşte (0x69) CPU fanı %95'e fırlayıp 1 puan/sn iniyor, bu yüzden
    /// 0x69 yalnız koşul bozulunca (acil Maksimum, Özel olmayan profil) ve çıkışta. GPU uykudayken EC GPU fanını durdurur:
    /// o zaman <see cref="FanEgrisi.UykuHedefi"/>. Çökmede son hız asılı kalır; EC'nin 90°C+ koruması sürer.
    /// </summary>
    static void FanDongusu(Olcum o)
    {
        // Profil yazılırken karışma; EC'nin sıfır tamponunda son yazılan hız kalsın (0x69 sıçratır)
        if (_dchu is null || Uygulaniyor || !o.Dchu.Gecerli) return;
        var p = _temel;
        try
        {
            // Süzgeçler her örnekte beslenir: yazılım fanı yeniden başlayınca eski sıcaklık kalmasın
            var cpuC = _cpuSuzgeci.Ekle(o.Dchu.CpuC);
            // NVML yükte arada boş döner: uyanıkken son geçerli GPU sıcaklığı, hiç yoksa CPU'nunki
            int? gpuC = null;
            if (!GucDurumu.Uyuyor()) gpuC = _gpuSuzgeci.Ekle((_sonGpuC = o.Gpu?.C ?? _sonGpuC ?? o.Dchu.CpuC).Value);
            else _gpuSuzgeci.Temizle();
            if (p is { Fan: FanModu.Ozel } && _uygulananKademe == AcilKademe.Yok)
            {
                var tablo = ReferenceEquals(p, HazirProfiller.Dengeli) ? KademeTablosu.Dengeli
                    : ReferenceEquals(p, HazirProfiller.Sessiz) ? KademeTablosu.Sessiz : null;
                if (tablo is not null)
                {
                    if (!ReferenceEquals(_kademeliProfili, p)) (_kademeli, _kademeliProfili) = (new KademeliFan(tablo), p);
                    (_cpuFan, _gpuFan) = _kademeli!.Adim(Math.Max(cpuC, gpuC ?? cpuC), gpuC); // yavaşlama içinde
                }
                else
                {
                    _kademeliProfili = null;
                    var h = FanEgrisi.Hedef(p.CpuEgrisi, p.GpuEgrisi, cpuC, gpuC);
                    (_cpuFan, _gpuFan) = (FanEgrisi.Yumusat(h.Cpu, _cpuFan), FanEgrisi.Yumusat(h.Gpu, _gpuFan));
                }
                var deger = FanEgrisi.Duty(_cpuFan) | (uint)FanEgrisi.Duty(_gpuFan) << 8;
                // Her DCHU yazması kernel'de ms'ler sürer; EC son hızı tutar, değişmeyeni yeniden yazmaya gerek yok
                if (Interlocked.Exchange(ref _fanYenile, 0) == 1 || deger != _sonFanYazisi || !_yazilimFani)
                {
                    _dchu.Yaz(Komutlar.FanHizi, deger);
                    _sonFanYazisi = deger;
                }
                _yazilimFani = true;
            }
            else
            {
                _cpuFan = _gpuFan = 0; // yeniden başlarken eğri hemen uygulanır
                _kademeliProfili = null;
                if (_yazilimFani)
                {
                    _dchu.Yaz(Komutlar.FanOtomatik, 0x0F);
                    _yazilimFani = false;
                }
            }
        }
        catch (Exception ex) { Debug.WriteLine($"Fan döngüsü yazamadı: {ex.Message}"); }
    }

    /// <summary>
    /// Profili arka planda uygular (eğri doğrulaması ~1 sn bekleyebilir). Aynı anda yalnız bir uygulama.
    /// Acil durum sürüyorsa profilin kısılmış hali yazılır. <paramref name="kalici"/>: açılışta yeniden uygulanacak profil olarak sakla.
    /// </summary>
    public static Task Uygula(Profil p, bool kalici = true, string? neden = null)
    {
        if (_uygulayici is null || Uygulaniyor) return Task.CompletedTask;
        _temel = p;
        if (kalici && Ayarlar.SonProfil != p.Ad) { Ayarlar.SonProfil = p.Ad; AyarlarDegisti(); }
        var k = _uygulananKademe = _acil.Kademe;
        var baslik = (neden is null ? "" : neden + ": ") + p.Ad + (k == AcilKademe.Yok ? "" : $" (acil durum: {AcilDurum.Ad(k)})");
        return ProfilYaz(AcilDurum.Uyarla(p, k), baslik);
    }

    public static Task GuvenliDurumaDon()
    {
        if (_uygulayici is null || Uygulaniyor) return Task.CompletedTask;
        _temel = null;
        if (Ayarlar.SonProfil is not null) { Ayarlar.SonProfil = null; AyarlarDegisti(); }
        _uygulananKademe = AcilKademe.Yok; // acil durum sürüyorsa sonraki örnek Dengeli üstünden yeniden kısar
        return GuvenliYaz("Güvenli durum");
    }

    static Task ProfilYaz(Profil p, string baslik)
    {
        var politika = Ayarlar.DogrulamaHatasi;
        return Calistir(u =>
        {
            if (p.Fan != FanModu.Otomatik) _fanDegisti = true; // yazma yarıda kalsa da çıkışta geri alınsın
            return u.Uygula(p, politika);
        }, baslik, _temel?.Ad);
    }

    static Task GuvenliYaz(string baslik) => Calistir(u =>
    {
        var s = u.GuvenliDurum();
        _fanDegisti = false;
        return s;
    }, baslik, null);

    /// <summary>
    /// Her örnekte (arayüz iş parçacığı). Kademe değişince profili kısarak yazar; başka bir yazma sürüyorsa
    /// sonraki örnekte yeniden dener (kademe ancak yazma başlarken işaretlenir).
    /// </summary>
    static void AcilKontrol(Olcum o)
    {
        var k = _acil.Adim(o.Dchu.Gecerli ? o.Dchu.CpuC : null, o.Gpu?.C);
        if (k == _uygulananKademe || Uygulaniyor || _uygulayici is null) return;
        _uygulananKademe = k;
        var neden = (o.Dchu.Gecerli ? $"CPU {o.Dchu.CpuC}°C" : "CPU okunamadı") + (o.Gpu?.C is { } g ? $", GPU {g}°C" : "");
        if (k != AcilKademe.Yok)
            _ = ProfilYaz(AcilDurum.Uyarla(_temel ?? HazirProfiller.Dengeli, k), $"Acil durum ({neden}): {AcilDurum.Ad(k)}");
        else if (_temel is { } t)
            _ = ProfilYaz(t, $"Acil durum bitti ({neden}): {t.Ad} geri yüklendi");
        else
            _ = GuvenliYaz($"Acil durum bitti ({neden}): güvenli durum");
    }

    /// <summary>docs/03: açılışta ve uykudan dönüşte 3 sn bekle (EC ve sürücü otursun), sonra son profili yeniden yaz.</summary>
    static async Task YenidenUygula(string neden)
    {
        if (!Ayarlar.YenidenUygula) return;
        await Task.Delay(TimeSpan.FromSeconds(3));
        if (Ayarlar.YenidenUygula && !Cikiliyor && !OlcumSuruyor && (_temel ?? Ayarlar.Bul(Ayarlar.SonProfil)) is { } p)
            await Uygula(p, neden: neden);
    }

    /// <summary>
    /// Profili geçici uygular, CPU + GPU'yu <paramref name="saniye"/> boyunca yükler, sonra önceki profile
    /// (yoksa güvenli duruma) döner. CPU 95°C'yi görür ya da acil durum başlarsa hemen keser.
    /// </summary>
    public static async Task<(OlcumSonucu? Sonuc, string? Kiyas)> OlcumYap(Profil p, int saniye, Action<string> durum, CancellationToken iptal)
    {
        if (_uygulayici is null || Mesgul) return (null, null);
        OlcumSuruyor = true;
        DurumDegisti?.Invoke();
        var onceki = _temel;
        var ornekler = new List<Olcum>();
        string? kesildi = null;
        using var dur = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        void Topla(Olcum o)
        {
            ornekler.Add(o);
            if (o.Dchu.Gecerli && o.Dchu.CpuC >= 95) kesildi ??= $"CPU {o.Dchu.CpuC}°C'de kesildi";
            else if (_acil.Kademe != AcilKademe.Yok) kesildi ??= "acil durum nedeniyle kesildi";
            if (kesildi is not null) dur.Cancel();
            durum($"Yük altında {ornekler.Count}/{saniye} sn · CPU {(o.Dchu.Gecerli ? $"{o.Dchu.CpuC}°C" : "–")}"
                  + (o.Gpu?.C is { } g ? $" · GPU {g}°C" : ""));
        }
        var gpuYuku = false;
        try
        {
            durum($"{p.Ad} uygulanıyor…");
            await Uygula(p, kalici: false, neden: "Ölçüm");
            dur.CancelAfter(TimeSpan.FromSeconds(saniye));
            YeniOlcum += Topla;
            var cpu = Yuk.Cpu(dur.Token);
            var gpu = Yuk.Gpu(dur.Token);
            try { gpuYuku = await gpu; }
            catch (Exception ex) // GPU yükü isteğe bağlı: ne olursa olsun CPU yükü sürer
            {
                Debug.WriteLine($"Ölçüm: GPU yükü başlamadı ({ex.Message}), yalnız CPU yüklendi");
            }
            await cpu;
        }
        finally
        {
            dur.Cancel(); // hata ile çıkılsa da yük iş parçacıkları dursun
            YeniOlcum -= Topla;
            durum("Önceki duruma dönülüyor…");
            while (Uygulaniyor) await Task.Delay(200); // acil yazma sürüyorsa bitsin, geri dönüş düşmesin
            if (onceki is not null) await Uygula(onceki, kalici: false, neden: "Ölçüm bitti");
            else
            {
                _temel = null;
                _uygulananKademe = AcilKademe.Yok; // acil durum sürüyorsa sonraki örnek yeniden kısar
                await GuvenliYaz("Ölçüm bitti: güvenli durum");
            }
            OlcumSuruyor = false;
            DurumDegisti?.Invoke();
        }

        if (kesildi is null && iptal.IsCancellationRequested) kesildi = "iptal edildi";
        var s = OlcumSonucu.Ozetle(p.Ad, DateTime.Now, saniye, ornekler, gpuYuku, kesildi);
        if (s is null) return (null, null);
        var kiyas = s.Kiyas(OlcumSonucu.Oku(OlcumSonucu.VarsayilanYol));
        try { OlcumSonucu.Ekle(OlcumSonucu.VarsayilanYol, s); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine($"Ölçüm saklanamadı: {ex.Message}"); }
        return (s, kiyas);
    }

    static void GucDegisti(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume) return;
        Interlocked.Exchange(ref _fanYenile, 1); // EC uykuda fan hızını unutmuş olabilir
        _arayuz.BeginInvoke(() => YenidenUygula("Uykudan dönüş"));
    }

    static async Task Calistir(Func<ProfilUygulayici, IReadOnlyList<AdimSonucu>> islem, string baslik, string? etkin)
    {
        if (_uygulayici is not { } u || Uygulaniyor) return;
        Uygulaniyor = true;
        _fanYenile = 1;
        DurumDegisti?.Invoke();
        try
        {
            var s = await Task.Run(() => islem(u));
            EtkinProfil = etkin;
            SonIslem = $"{baslik} · {Ozet(s)}";
        }
        finally
        {
            Interlocked.Exchange(ref _fanYenile, 1); // profil fan durumunu değiştirmiş olabilir
            Uygulaniyor = false;
            DurumDegisti?.Invoke();
        }
    }

    public static string Ozet(IReadOnlyList<AdimSonucu> s) => string.Join(" · ", s.Select(a => a.Durum switch
    {
        AdimDurumu.Dogrulandi => $"{a.Adim} doğrulandı ✓",
        AdimDurumu.Yazildi => $"{a.Adim} yazıldı",
        _ => $"{a.Adim} başarısız: {a.Hata}",
    }));

    /// <summary>Profil listesi değişince çağrılır: diske yazar ve sayfaları/tepsiyi yeniler.</summary>
    public static void AyarlarDegisti()
    {
        AyarlariYansit();
        try { Ayarlar.Yaz(PerformansAyarlari.VarsayilanYol); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine($"Ayarlar yazılamadı: {ex.Message}"); }
        DurumDegisti?.Invoke();
    }

    static void AyarlariYansit()
    {
        _acil.Esik = Ayarlar.AcilEsik;
        ProfilUygulayici.EnYuksekMhz = Ayarlar.EnYuksekMhz;
    }

    public static void PencereyiGoster()
    {
        var p = Application.Current.MainWindow;
        p.Show();
        if (p.WindowState == WindowState.Minimized) p.WindowState = WindowState.Normal;
        p.Activate();
    }

    public static void Cik()
    {
        Cikiliyor = true;
        Application.Current.Shutdown();
    }

    /// <summary>Güvenli kapanış: örnekleme durur, fan bu oturumda değiştiyse otomatiğe döner.</summary>
    public static void Durdur()
    {
        SystemEvents.PowerModeChanged -= GucDegisti;
        _dur.Cancel();
        _ornekleme?.Wait(TimeSpan.FromSeconds(2));
        if (_fanDegisti)
        {
            try { _uygulayici?.FanOtomatigeDon(AcilDurum.Uyarla(_temel ?? HazirProfiller.Dengeli, _uygulananKademe).Guc); }
            catch (Exception ex) { Debug.WriteLine($"Çıkışta fan güvenli duruma dönmedi: {ex.Message}"); }
        }
        _nvml?.Dispose();
        _pdh?.Dispose();
        _dchu?.Dispose();
    }
}
