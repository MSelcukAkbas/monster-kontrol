using MonsterPerformans.Cekirdek;
using MonsterPerformans.Cekirdek.Sensorler;

namespace MonsterPerformans.Cekirdek.Tests;

public class SensorTestleri
{
    // Gerçek tampon 12 (2026-11-10 21:07, prototip/kayit.py): CPU 72°C, fanlar %35, 2671/2267 RPM
    static readonly byte[] Gercek =
        [0, 0, 3, 39, 3, 183, 0, 0, 0, 0, 65, 0, 1, 0, 0, 0, 89, 53, 72, 89, 1, 20, 0, 1, 0, 0, 0, 0, 0, 0, 1, 0];

    [Fact]
    public void Tampon12_python_prototipiyle_ayni_cozulur()
    {
        var d = DchuDurumu.Coz(Gercek);
        Assert.Equal(new DchuDurumu(72, 53, 35, 35, 2671, 2267, 1), d);
        Assert.True(d.Gecerli);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(127, false)]
    [InlineData(1, true)]
    [InlineData(126, true)]
    public void Sensor_hatasi_sinirlari(byte c, bool gecerli)
    {
        var b = (byte[])Gercek.Clone();
        b[18] = c;
        Assert.Equal(gecerli, DchuDurumu.Coz(b).Gecerli);
    }

    [Fact]
    public void Duran_fan_sifir_rpm()
    {
        var b = new byte[32];
        Assert.Equal(0, DchuDurumu.Coz(b).CpuRpm);
    }
}
