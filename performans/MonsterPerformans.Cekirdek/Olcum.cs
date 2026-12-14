using MonsterPerformans.Cekirdek.Sensorler;

namespace MonsterPerformans.Cekirdek;

/// <summary>Bir saniyelik örnek; yalnız bellekte tutulur (pano, fan döngüsü, acil durum, "Ölçüm yap").</summary>
public sealed record Olcum(DateTime Zaman, DchuDurumu Dchu, double?[] Pdh, GpuDurumu? Gpu)
{
    /// <summary>Gerçek ortalama frekans = taban × % İşlemci Performansı (Processor Frequency tek başına tabanı verir).</summary>
    public double? GercekMHz => Pdh[2] * Pdh[1] / 100;
}
