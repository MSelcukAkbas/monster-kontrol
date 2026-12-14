using MonsterPerformans.Cekirdek.Fan;

namespace MonsterPerformans.Cekirdek.Tests;

public class KademeliFanTestleri
{
    static readonly KademeTablosu D = KademeTablosu.Dengeli, S = KademeTablosu.Sessiz;

    /// <summary>İlk örnek beklemeden kademeye geçer; yavaşlama yok (önceki hız 0).</summary>
    [Theory]
    [InlineData(35, 0, 0)]
    [InlineData(49, 0, 0)]
    [InlineData(50, 0, 15)]
    [InlineData(59, 0, 15)]
    [InlineData(60, 20, 20)]
    [InlineData(70, 30, 40)]
    [InlineData(84, 30, 40)]
    [InlineData(85, 30, 40)]
    [InlineData(86, 44, 52)]
    [InlineData(88, 72, 76)]
    [InlineData(89, 86, 88)]
    [InlineData(90, 100, 100)]
    [InlineData(105, 100, 100)]
    public void Dengeli_tablosu(int c, int cpu, int gpu) => Assert.Equal((cpu, gpu), new KademeliFan(D).Adim(c, null));

    [Theory]
    [InlineData(59, 0, 0)]
    [InlineData(60, 0, 15)]
    [InlineData(69, 0, 15)]
    [InlineData(70, 15, 15)]
    [InlineData(79, 15, 15)]
    [InlineData(80, 25, 30)]
    [InlineData(85, 25, 30)]
    [InlineData(86, 40, 44)]
    [InlineData(90, 100, 100)]
    public void Sessiz_tablosu(int c, int cpu, int gpu) => Assert.Equal((cpu, gpu), new KademeliFan(S).Adim(c, null));

    static KademeliFan Baslat(KademeTablosu t, int c)
    {
        var f = new KademeliFan(t);
        f.Adim(c, null);
        return f;
    }

    [Theory]
    [InlineData(10, 52, 15)]
    [InlineData(20, 62, 15)]
    public void Kademe_cikisi_bekler(int bekleme, int c, int gpu)
    {
        var f = Baslat(bekleme == 10 ? D : S, 45);
        for (var i = 1; i < bekleme; i++) Assert.Equal((0, 0), f.Adim(c, null));
        Assert.Equal((0, gpu), f.Adim(c, null));
    }

    [Fact]
    public void Kisa_sicrama_kademe_degistirmez_sayac_sifirlanir()
    {
        var f = Baslat(D, 45);
        for (var i = 0; i < 9; i++) f.Adim(51, null);
        f.Adim(48, null); // eşiğin altına bir kez: sayaç baştan
        for (var i = 0; i < 9; i++) Assert.Equal((0, 0), f.Adim(51, null));
        Assert.Equal((0, 15), f.Adim(51, null));
    }

    [Fact]
    public void Dengeli_inis_3_derece_asagida_ve_10_sn_surunce()
    {
        var f = Baslat(D, 55);
        for (var i = 0; i < 30; i++) Assert.Equal((0, 15), f.Adim(48, null)); // 48 > 47: kademede kalır
        for (var i = 1; i < D.BeklemeSn; i++) f.Adim(47, null);
        Assert.Equal(1, f.Kademe);
        Assert.Equal((0, 14), f.Adim(47, null)); // kapandı: saniyede 1 puan yavaşlar
        Assert.Equal(0, f.Kademe);
        Assert.Equal((0, 13), f.Adim(47, null));
    }

    [Fact]
    public void Sessiz_inis_5_derece_asagida()
    {
        var f = Baslat(S, 62);
        for (var i = 0; i < 60; i++) f.Adim(56, null); // 56 > 55: kademede kalır
        Assert.Equal(1, f.Kademe);
        for (var i = 0; i < S.BeklemeSn; i++) f.Adim(55, null);
        Assert.Equal(0, f.Kademe);
    }

    [Fact]
    public void Rampa_beklemeden_baslar_yavas_iner()
    {
        var f = Baslat(D, 75);
        Assert.Equal((100, 100), f.Adim(90, null));
        Assert.Equal((99, 99), f.Adim(84, null));
        for (var i = 0; i < 200; i++) f.Adim(84, null); // 84 > 82: rampa kademesinde, taban hıza iner
        Assert.Equal(4, f.Kademe);
        Assert.Equal((30, 40), f.Adim(84, null));
    }

    [Fact]
    public void Sicak_gpu_iki_fani_tam_yapar()
    {
        var f = Baslat(S, 45);
        Assert.Equal((100, 100), f.Adim(86, 86));
    }

    [Fact]
    public void Sifirla_sonrasi_beklemeden_gecer()
    {
        var f = Baslat(D, 45);
        f.Sifirla();
        Assert.Equal((30, 40), f.Adim(75, null));
    }
}
