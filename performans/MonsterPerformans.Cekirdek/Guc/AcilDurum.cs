using MonsterPerformans.Cekirdek.Fan;

namespace MonsterPerformans.Cekirdek.Guc;

/// <summary>
/// Birikimli acil kademeleri: her kademe öncekinin üstüne ekler. Sıra önce fan, sonra frekans, sonra güç
/// (15.11 kullanıcı kararı: fanda pay varken performans kısılmaz).
/// </summary>
public enum AcilKademe { Yok, Fan, Frekans, Guc }

/// <summary>
/// Acil durum durum makinesi (1 Hz, saf: donanıma dokunmaz). Ham sıcaklıkla çalışır, yumuşatma yok.
/// Giriş: CPU ≥ eşik ya da GPU ≥ 90°C, 3 örnek üst üste. Hâlâ sıcaksa her 30 sn bir kademe yükselir.
/// Çıkış: CPU (ve uyanıksa GPU) 85°C altında 60 sn → profil olduğu gibi geri uygulanır.
/// </summary>
public sealed class AcilDurum
{
    // GPU 90: kart 87°C'de ("en yüksek çalışma", yavaşlama 97) kendini zaten tutuyor, 11–15.11 kayıtlarında 87'yi hiç aşmadı;
    // 87'de tetik ağır oyundaki normal hali acil sayardı. Acil yalnız kart kendi sınırını tutamazsa.
    // Ayar varsayılanı 96 (kullanıcı kararı 29.11.2026): CPU 90°C'de kendini kısar (TjMax 100 − 10), acil yalnız bu yetmezse
    public const int EnDusukEsik = 92, VarsayilanEsik = 96, EnYuksekEsik = 96, GpuEsik = 90, CikisC = 85;
    public const int GirisOrnek = 3, KademeSn = 30, CikisSn = 60, GpuTutmaSn = 5;

    int _esik = EnDusukEsik, _sicak, _kademeSuresi, _serin, _gpuYasi;
    int? _sonGpu;

    public AcilKademe Kademe { get; private set; }

    /// <summary>92–96 arası (docs/04): daha düşüğü normal yükte (TCC platosu 90–91°C) boşuna tetiklenir.</summary>
    public int Esik { get => _esik; set => _esik = Math.Clamp(value, EnDusukEsik, EnYuksekEsik); }

    /// <summary>CPU geçersizse null (sensör hatası); GPU uykudaysa null.</summary>
    public AcilKademe Adim(int? cpuC, int? gpuC)
    {
        // NVML yükte sıcaklığı arada boş döndürür: son geçerli değer 5 sn tutulur, yoksa GPU tetiği hiç 3 örnek biriktiremez
        if (gpuC is { } g) (_sonGpu, _gpuYasi) = (g, 0);
        else if (++_gpuYasi > GpuTutmaSn) _sonGpu = null;
        gpuC = _sonGpu;

        var sicak = cpuC >= _esik || gpuC >= GpuEsik;
        if (Kademe == AcilKademe.Yok)
        {
            _sicak = sicak ? _sicak + 1 : 0;
            if (_sicak >= GirisOrnek) { Kademe = AcilKademe.Fan; _kademeSuresi = 0; _serin = 0; }
            return Kademe;
        }

        // Geçersiz CPU okuması serin sayılmaz: sensör bozukken acil durumdan çıkılmaz
        _serin = cpuC < CikisC && (gpuC is null || gpuC < CikisC) ? _serin + 1 : 0;
        if (_serin >= CikisSn) { Kademe = AcilKademe.Yok; _sicak = 0; return Kademe; }

        _kademeSuresi = sicak ? _kademeSuresi + 1 : 0;
        if (_kademeSuresi >= KademeSn && Kademe < AcilKademe.Guc) { Kademe++; _kademeSuresi = 0; }
        return Kademe;
    }

    /// <summary>Profilin acil kademedeki hali. Kullanıcı acil durumda başka profil seçerse o da bu süzgeçten geçer.</summary>
    public static Profil Uyarla(Profil p, AcilKademe k) => k switch
    {
        AcilKademe.Yok => p,
        AcilKademe.Fan => p with { Fan = FanModu.Maksimum },
        AcilKademe.Frekans => p with { FrekansYuzde = Math.Min(p.FrekansYuzde, 80), Fan = FanModu.Maksimum },
        _ => p with { FrekansYuzde = Math.Min(p.FrekansYuzde, 60), Fan = FanModu.Maksimum, Guc = GucSeviyesi.Sessiz },
    };

    public static string Ad(AcilKademe k) => k switch
    {
        AcilKademe.Fan => "fanlar en yüksek",
        AcilKademe.Frekans => "fanlar en yüksek, frekans %80",
        AcilKademe.Guc => "fanlar en yüksek, frekans %60, güç Sessiz",
        _ => "bitti",
    };
}
