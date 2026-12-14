namespace MonsterPerformans.Cekirdek.Fan;

/// <summary>
/// Kademe eşikleri (°C) ve sabit hızlar (CPU %, GPU %). İlk kademe 0°C, son kademe <see cref="KademeliFan.RampaC"/>
/// rampası (tabanı kendi hızı). Çıkış eşiği <see cref="BeklemeSn"/> sn sürmeli, iniş eşiği <see cref="InisPayi"/>°C aşağıda.
/// </summary>
public sealed record KademeTablosu((int Esik, int Cpu, int Gpu)[] Kademeler, int BeklemeSn, int InisPayi)
{
    /// <summary>Kullanıcı tablosu, 29.11.2026.</summary>
    public static readonly KademeTablosu Dengeli = new([(0, 0, 0), (50, 0, 15), (60, 20, 20), (70, 30, 40), (KademeliFan.RampaC, 30, 40)], 10, 3);

    /// <summary>15 W / 2,4 GHz: 80°C altı serin sayılır, fanlar olabildiğince kapalı (29.11.2026).</summary>
    public static readonly KademeTablosu Sessiz = new([(0, 0, 0), (60, 0, 15), (70, 15, 15), (80, 25, 30), (KademeliFan.RampaC, 25, 30)], 20, 5);
}

/// <summary>
/// Kademeli fan döngüsü (Dengeli ve Sessiz). 1 Hz, saf: donanıma dokunmaz. Girdi süzülmüş max(CPU, GPU) sıcaklığı.
/// 85°C altında sabit kademeler; 85°C'de rampa beklemeden başlar, 90°C'de (CPU kısılma noktası) iki fan %100.
/// Fan anında hızlanır, saniyede en çok 1 puan yavaşlar (<see cref="FanEgrisi.Yumusat"/>).
/// Duruştan %10 bile kalkıyor, 2 dk fansız boşta +3°C (29.11 testleri): kapalı kademe güvenli.
/// </summary>
public sealed class KademeliFan(KademeTablosu tablo)
{
    public const int RampaC = 85, TamC = 90, GpuTamC = 85;

    int _kademe, _yukari, _asagi, _cpu, _gpu;
    bool _ilk = true;

    int Rampa => tablo.Kademeler.Length - 1;

    public int Kademe => _kademe;

    /// <param name="c">Süzülmüş max(CPU, GPU) °C.</param>
    /// <param name="gpuC">Süzülmüş GPU °C; uykudaysa null.</param>
    /// <returns>(CPU fanı %, GPU fanı %)</returns>
    public (int Cpu, int Gpu) Adim(int c, int? gpuC)
    {
        var gpuSicak = gpuC >= GpuTamC;
        var hedef = KademeBul(c, 0);
        if (_ilk || gpuSicak || (hedef == Rampa && _kademe < Rampa)) Gec(gpuSicak ? Rampa : hedef);
        else if (hedef > _kademe) Say(ref _yukari, ref _asagi, hedef);
        else if (KademeBul(c, tablo.InisPayi) is var alt && alt < _kademe) Say(ref _asagi, ref _yukari, alt);
        else _yukari = _asagi = 0;
        _ilk = false;

        var (cpu, gpu) = gpuSicak ? (100, 100) : Hiz(c);
        (_cpu, _gpu) = (FanEgrisi.Yumusat(cpu, _cpu), FanEgrisi.Yumusat(gpu, _gpu));
        return (_cpu, _gpu);
    }

    /// <summary>Profil değişince: sonraki örnek beklemeden doğru kademeye geçer, yavaşlama sıfırdan başlar.</summary>
    public void Sifirla() { _ilk = true; _kademe = _yukari = _asagi = _cpu = _gpu = 0; }

    void Say(ref int bu, ref int diger, int k)
    {
        diger = 0;
        if (++bu >= tablo.BeklemeSn) Gec(k);
    }

    void Gec(int k) { _kademe = k; _yukari = _asagi = 0; }

    /// <summary>Eşiği <paramref name="pay"/>°C aşağı kaydırılmış en yüksek kademe (pay > 0: iniş sınırı, eşikte kalınır).</summary>
    int KademeBul(int c, int pay)
    {
        var k = 0;
        for (var i = 1; i < tablo.Kademeler.Length; i++)
            if (pay == 0 ? c >= tablo.Kademeler[i].Esik : c > tablo.Kademeler[i].Esik - pay) k = i;
        return k;
    }

    /// <summary>Kademenin hızı; rampada 85→90°C tabandan %100'e doğrusal.</summary>
    (int Cpu, int Gpu) Hiz(int c)
    {
        var (_, cpu, gpu) = tablo.Kademeler[_kademe];
        if (_kademe != Rampa || c <= RampaC) return (cpu, gpu);
        if (c >= TamC) return (100, 100);
        int Ara(int taban) => taban + (100 - taban) * (c - RampaC) / (TamC - RampaC);
        return (Ara(cpu), Ara(gpu));
    }
}
