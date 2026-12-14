using MonsterKontrol.Dchu;
using MonsterPerformans.Cekirdek.Fan;

namespace MonsterPerformans.Cekirdek.Tests;

public class FanTestleri
{
    static readonly FanEgrisi Cpu = new(53, 98, 80, 99), Gpu = new(61, 79, 80, 80);

    [Theory]
    [InlineData(30, 15, 25)]  // t2 altı: d2=25 → CPU en az %15
    [InlineData(69, 15, 36)]  // 50–88 arası doğrusal: 25 + 23×19/38 = 36
    [InlineData(88, 18, 48)]
    [InlineData(89, 44, 74)]  // t3 sonrası kısılma noktasına (90°C) %100'e: 48 + 52×1/2
    [InlineData(90, 100, 100)] // kısılma noktasında iki fan da tam
    [InlineData(105, 100, 100)]
    public void Uyku_hedefi_gpu_egriyi_ustlenir_cpu_30_asagida(int c, int cpu, int gpu) =>
        Assert.Equal((cpu, gpu), new FanEgrisi(50, 25, 88, 48).UykuHedefi(c));

    public static TheoryData<string, FanEgrisi, FanEgrisi> HazirEgriCiftleri()
    {
        var v = new TheoryData<string, FanEgrisi, FanEgrisi>();
        foreach (var p in Guc.HazirProfiller.Hepsi) v.Add(p.Ad, p.CpuEgrisi, p.GpuEgrisi);
        foreach (var h in Guc.HazirEgriler.Hepsi) v.Add("hazır " + h.Ad, h.Cpu, h.Gpu);
        return v;
    }

    /// <summary>Kullanıcı kuralı: her profilde fan, çip kendini kısmaya başladığı sıcaklıkta tam; öncesinde azalmaz.</summary>
    [Theory]
    [MemberData(nameof(HazirEgriCiftleri))]
    public void Kisilma_noktasinda_fan_tam_oncesinde_azalmaz(string ad, FanEgrisi cpu, FanEgrisi gpu)
    {
        foreach (var (e, k) in new[] { (cpu, FanEgrisi.CpuKisilma), (gpu, FanEgrisi.GpuKisilma) })
        {
            Assert.Null(e.Hata(k));
            Assert.True(e.T3 <= k - FanEgrisi.RampaC, $"{ad}: rampa en az {FanEgrisi.RampaC}°C");
            Assert.True(e.Deger(k - 1, k) < 100, ad);
            for (var c = 20; c < 110; c++) Assert.True(e.Deger(c, k) <= e.Deger(c + 1, k), $"{ad} {c}°C");
            Assert.Equal(100, e.Deger(k, k));
        }
        Assert.Equal((100, 100), FanEgrisi.Hedef(cpu, gpu, FanEgrisi.CpuKisilma, FanEgrisi.GpuKisilma));
        Assert.Equal((100, 100), FanEgrisi.Hedef(cpu, gpu, FanEgrisi.CpuKisilma, null)); // GPU uykudayken de
    }

    [Fact]
    public void Kisilma_noktasindaki_t3_bolmeden_tam_verir()
    {
        var e = new FanEgrisi(50, 25, 85, 55); // 15.11 öncesi GPU eğrisi, kısılma 85
        Assert.Equal(54, e.Deger(84, FanEgrisi.GpuKisilma)); // 25 + 30×34/35
        Assert.Equal(100, e.Deger(85, FanEgrisi.GpuKisilma));
        Assert.Equal(100, e.Deger(90, FanEgrisi.GpuKisilma));
    }

    [Fact]
    public void Suzgec_tek_saniyelik_sicramayi_atar_kalici_degisimi_izler()
    {
        var s = new SicaklikSuzgeci();
        Assert.Equal(80, s.Ekle(80));
        Assert.Equal(85, s.Ekle(90)); // pencere dolana kadar ortalama
        s.Temizle();
        for (var i = 0; i < 13; i++) s.Ekle(80);
        Assert.Equal(80, s.Ekle(95)); // tek saniyelik sıçrama uçtan atılır
        for (var i = 0; i < 11; i++) s.Ekle(90);
        Assert.Equal(90, s.Ekle(90)); // kalıcı artış 13 sn içinde tam geçer
    }

    [Theory]
    [InlineData(100, 46, 100)] // hemen hızlanır
    [InlineData(46, 100, 99)]  // saniyede 1 puan iner
    [InlineData(46, 47, 46)]
    [InlineData(46, 0, 46)]    // döngü yeni başladı
    public void Fan_hemen_hizlanir_yavas_iner(int hedef, int onceki, int beklenen) =>
        Assert.Equal(beklenen, FanEgrisi.Yumusat(hedef, onceki));

    [Fact]
    public void Hedef_uyanikken_iki_egri_uykudayken_uyku_hedefi()
    {
        FanEgrisi c = new(50, 25, 88, 48), g = new(50, 50, 85, 80);
        Assert.Equal((36, 74), FanEgrisi.Hedef(c, g, 69, 78)); // 50 + 30×28/35 = 74
        Assert.Equal((15, 25), FanEgrisi.Hedef(c, g, 40, null));
    }

    // Gerçek tampon 13 (11.11.2026, CC eğrisi yüklüyken); GPU 4. noktası 99°C
    internal static byte[] T13() => Doldur(
        [0, 0, 0, 0, 200, 0, 0, 200, 0, 0, 200, 0, 2, 0, 2, 6, 40, 89, 53, 250, 80, 252, 100, 255,
         40, 89, 61, 201, 80, 204, 99, 255, 0, 0, 100, 255, 100, 255, 0, 0, 0, 0, 0, 1]);

    static byte[] Doldur(byte[] b) { var t = new byte[256]; b.CopyTo(t, 0); return t; }

    [Fact]
    public void Komut14_prototipin_urettigi_baytlarla_ayni()
    {
        // prototip/testE_egri14.py komut14(fanlar(sayfa4())) çıktısındaki sıfır olmayan baytlar
        (int i, byte v)[] beklenen =
        [
            (2, 53), (3, 250), (4, 80), (5, 252), (6, 61), (7, 201), (8, 80), (9, 204), (10, 100), (11, 255),
            (12, 100), (13, 255), (15, 198), (17, 2), (19, 2), (21, 85), (23, 2), (25, 41), (27, 41),
        ];
        var b = new byte[256];
        foreach (var (i, v) in beklenen) b[i] = v;
        Assert.Equal(b, FanKontrol.Komut14(Cpu, Gpu));
    }

    [Fact]
    public void Yuzde35_altinda_ilk_egim_sifir_digerleri_dolu()
    {
        var e = new FanEgrisi(41, 15, 80, 40);
        Assert.Null(e.Hata(100));
        var b = FanKontrol.Komut14(e, e);
        Assert.Equal(38, b[3]); // %15 duty
        foreach (var o in new[] { 14, 20 }) // CPU, GPU
        {
            Assert.Equal(0, b[o] | b[o + 1]);
            Assert.NotEqual(0, b[o + 2] | b[o + 3]);
        }
    }

    [Fact]
    public void Tampon13_cozulur_ve_dogrulanir()
    {
        Assert.True(FanKontrol.Dogrula(T13(), Cpu, Gpu));
        Assert.False(FanKontrol.Dogrula(T13(), Cpu with { T3 = 81 }, Gpu));
        Assert.False(FanKontrol.Dogrula(T13(), Cpu, Gpu with { D2 = 80 }));
        Assert.Equal((Cpu, Gpu), new FanKontrol(new SahteDchu(T13())).EcEgrisi());
    }

    [Theory]
    [InlineData(100)]
    [InlineData(0)]
    [InlineData(35)]
    [InlineData(255)]
    public void Duty_ve_yuzde_tutarli(int duty)
    {
        var y = FanEgrisi.Yuzde((byte)duty);
        Assert.InRange(Math.Abs(FanEgrisi.Duty(y) - duty), 0, 1);
        Assert.Equal(y, FanEgrisi.Yuzde(FanEgrisi.Duty(y)));
    }

    [Theory]
    [InlineData(40, 50, 80, 60, 100)] // t2 = t1
    [InlineData(60, 50, 60, 60, 100)] // t2 = t3
    [InlineData(60, 50, 99, 60, 99)]  // t3 GPU'nun canlı 4. noktasına eşit
    [InlineData(60, 14, 80, 60, 100)]  // %15 altı
    [InlineData(60, 70, 80, 60, 100)] // fan % azalıyor
    [InlineData(60, 50, 80, 101, 100)]
    public void Gecersiz_egri_reddedilir(int t2, int d2, int t3, int d3, int t4) =>
        Assert.NotNull(new FanEgrisi(t2, d2, t3, d3).Hata(t4));

    [Fact]
    public void Gecerli_egri_kabul_edilir() => Assert.Null(Cpu.Hata(100));

    [Fact]
    public void Dogrulanan_egride_ozel_moda_gecer()
    {
        var d = new SahteDchu(T13()) { Yansit = true };
        var egri = new FanEgrisi(60, 50, 85, 80);
        Assert.True(new FanKontrol(d, TimeSpan.Zero).OzelEgriUygula(egri, egri));
        Assert.Equal([(14, -1L), (0x79, 0x0100_0006L)], d.Yazilanlar);
    }

    [Fact]
    public void Dogrulanamayan_egride_guvenli_duruma_doner()
    {
        var d = new SahteDchu(T13());
        var egri = new FanEgrisi(60, 50, 85, 80);
        Assert.False(new FanKontrol(d, TimeSpan.Zero).OzelEgriUygula(egri, egri));
        Assert.Equal([(14, -1L), (0x79, 0x0100_0000L), (0x69, 0x0FL)], d.Yazilanlar);
    }

    [Fact]
    public void Yazma_hatasinda_guvenli_duruma_doner()
    {
        var d = new SahteDchu(T13()) { YazmaHatasi = true };
        var egri = new FanEgrisi(60, 50, 85, 80);
        Assert.Throws<InvalidOperationException>(() => new FanKontrol(d, TimeSpan.Zero).OzelEgriUygula(egri, egri));
        Assert.Equal([(0x79, 0x0100_0000L), (0x69, 0x0FL)], d.Yazilanlar);
    }

    [Fact]
    public void Gecersiz_egri_hicbir_sey_yazmaz()
    {
        var d = new SahteDchu(T13()) { Yansit = true };
        // GPU 4. noktası 99°C: t3 = 99 reddedilmeli
        Assert.Throws<ArgumentException>(() =>
            new FanKontrol(d, TimeSpan.Zero).OzelEgriUygula(Cpu, new FanEgrisi(61, 79, 99, 80)));
        Assert.Empty(d.Yazilanlar);
    }

    /// <summary>Yansit: komut 14 yazılınca 2. ve 3. noktaları tampon 13'e koyar (EC gibi).</summary>
    internal sealed class SahteDchu(byte[] t13) : IDchu
    {
        public bool Yansit, YazmaHatasi;
        public List<(int Komut, long Arguman)> Yazilanlar { get; } = [];

        public void Yaz(int komut, uint arguman) => Yazilanlar.Add((komut, arguman));

        public void TamponYaz(int komut, byte[] veri)
        {
            if (YazmaHatasi) throw new InvalidOperationException("DLL hatası");
            Yazilanlar.Add((komut, -1));
            if (Yansit && komut == 14)
            {
                veri.AsSpan(2, 4).CopyTo(t13.AsSpan(18));
                veri.AsSpan(6, 4).CopyTo(t13.AsSpan(26));
            }
        }

        public byte[] TamponOku(int komut) => komut == 13 ? (byte[])t13.Clone() : new byte[256];
        public int TamsayiOku(int komut) => 0;
    }
}
