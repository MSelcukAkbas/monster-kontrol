namespace MonsterPerformans.Cekirdek.Fan;

/// <summary>
/// EC fan eğrisinin değiştirilebilen 2. ve 3. noktası (°C, fan %). 1. ve 4. nokta EC'de sabit,
/// komut 14 onları taşımaz (docs/01). EC'de CPU 4. noktası (100°C, 255), GPU'nunki (99°C, 255).
/// Yazılım fan döngüsü (<see cref="Deger"/>) ise 4. noktayı kısılma noktasına (<see cref="CpuKisilma"/>, <see cref="GpuKisilma"/>) çeker.
/// </summary>
public readonly record struct FanEgrisi(int T2, int D2, int T3, int D3)
{
    // Eğim hesabında CC'nin kullandığı uç noktalar (sayfa 4 kaydı; GPU için de 100°C)
    public const int T1 = 40, D1 = 35, T4 = 100, D4 = 100;

    /// <summary>Özel modda en düşük fan %. %10 donanımda kararlı (docs/01, 11.11 merdiveni); kullanıcı kararı: hiçbir fan %15 altına inmez.</summary>
    public const int EnAz = 15;

    /// <summary>
    /// Kısılma noktası: yazılım eğrisi burada %100 olur (kullanıcı kararı, tüm profiller). CPU: TjMax 100 − TCC ofseti 10
    /// (MSR 0x1A2), 89°C'ye kadar frekans tam. GPU: NVML ısı yavaşlatması (0x20) 84°C'de örneklerin %30'u, 85°C'de %80'i
    /// (15.11 CS2 kaydı, docs/02); NVML'in 87°C "en yüksek çalışma" değeri geç kalır. EC eğrisi (komut 14) T4 ile kalır.
    /// </summary>
    public const int CpuKisilma = 90, GpuKisilma = 85;

    /// <summary>t3 kısılma noktasından en az bu kadar önce: rampa en çok ~11 puan/°C dik kalsın (2°C'lik rampa 26 puan/°C'ydi).</summary>
    public const int RampaC = 5;

    /// <summary>
    /// Geçersizse nedenini verir. <paramref name="t4Canli"/> = 4. noktanın sıcaklığı: EC'ye yazarken tampon 13'teki,
    /// düzenleyicide kısılma noktası.
    /// </summary>
    public string? Hata(int t4Canli) =>
        !(T1 < T2 && T2 < T3 && T3 < t4Canli) ? $"Sıcaklıklar {T1} < t2 < t3 < {t4Canli} olmalı (t2={T2}, t3={T3})"
        : !(EnAz <= D2 && D2 <= D3 && D3 <= D4) ? $"Fan %: {EnAz} ≤ d2 ≤ d3 ≤ {D4} olmalı (d2={D2}, d3={D3})"
        : null;

    /// <summary>
    /// Eğrinin bu sıcaklıktaki fan %'si: t2 altı d2 (düz), t2–t3 doğrusal, t3'ten <paramref name="kisilma"/>'ya %100'e doğrusal,
    /// sonrası %100. Önce kısılma sınanır: elle bozulmuş t3 ≥ kısılma eğrisi de orada %100 olur, sıfıra bölmez.
    /// </summary>
    public int Deger(int c, int kisilma) =>
        c >= kisilma ? D4
        : c <= T2 ? D2
        : c <= T3 ? D2 + (D3 - D2) * (c - T2) / (T3 - T2)
        : D3 + (D4 - D3) * (c - T3) / (kisilma - T3);

    /// <summary>
    /// GPU uykudayken EC GPU fanını durdurur (GPU sıcaklığı yok). Isı boruları ortak, GPU fanı daha sessiz:
    /// CPU eğrisinin istediğini GPU fanı üstlenir, CPU fanı 30 puan aşağıda (en az %15); kısılma noktasında ikisi de %100.
    /// Dönüş: (CPU %, GPU %).
    /// </summary>
    public (int Cpu, int Gpu) UykuHedefi(int cpuC)
    {
        if (cpuC >= CpuKisilma) return (D4, D4);
        var x = Deger(cpuC, CpuKisilma);
        return (Math.Max(EnAz, x - UykuFarki), Math.Max(EnAz, x));
    }

    public const int UykuFarki = 30;

    /// <summary>Yazılım fan döngüsünün hedefi (CPU %, GPU %). <paramref name="gpuC"/> null = GPU uykuda.</summary>
    public static (int Cpu, int Gpu) Hedef(FanEgrisi cpu, FanEgrisi gpu, int cpuC, int? gpuC) =>
        gpuC is { } g ? (Math.Max(EnAz, cpu.Deger(cpuC, CpuKisilma)), Math.Max(EnAz, gpu.Deger(g, GpuKisilma))) : cpu.UykuHedefi(cpuC);

    /// <summary>
    /// Fan hemen hızlanır, saniyede en çok 1 puan yavaşlar (EC'nin kendi eğrisi de böyle iner): sensör ±1°C oynarken
    /// kısılma rampasının dik kısmı fanı inip kaldırmasın.
    /// </summary>
    public static int Yumusat(int hedef, int onceki) => Math.Max(hedef, onceki - 1);

    /// <summary>Fan % → EC duty (0–255), yarım yukarı yuvarlanır.</summary>
    public static byte Duty(int yuzde) => (byte)((yuzde * 255 + 50) / 100);

    /// <summary>EC duty → fan %. Duty yüzdeden üretildiyse Duty(Yuzde(x)) == x.</summary>
    public static int Yuzde(byte duty) => (duty * 100 + 127) / 255;

    /// <summary>CC'nin eğimi: round(Δd% × 2,55 × 16 / Δt), tamsayıyla yarım yukarı.</summary>
    internal static int Egim(int t1, int d1, int t2, int d2)
    {
        int pay = (d2 - d1) * 408, payda = 10 * (t2 - t1);
        return (2 * pay + payda) / (2 * payda);
    }
}
