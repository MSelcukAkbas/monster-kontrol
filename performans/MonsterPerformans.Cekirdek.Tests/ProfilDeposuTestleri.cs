using MonsterPerformans.Cekirdek.Fan;
using MonsterPerformans.Cekirdek.Guc;
using static MonsterPerformans.Cekirdek.Tests.FanTestleri;

namespace MonsterPerformans.Cekirdek.Tests;

public class ProfilDeposuTestleri : IDisposable
{
    readonly string _yol = Path.Combine(Path.GetTempPath(), $"mp-test-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(_yol);

    [Fact]
    public void Kayit_geri_okunur()
    {
        var a = new PerformansAyarlari();
        var k = a.Kopyala(HazirProfiller.Performans);
        a.TepsiProfili = k.Ad;
        a.Yaz(_yol);

        var b = PerformansAyarlari.Oku(_yol);
        Assert.Equal([k], b.Profiller);
        Assert.Equal("Performans kopyası", b.TepsiProfili);
        Assert.Equal(HazirEgriler.Performans, b.Profiller[0].CpuEgrisi); // kopya hazır profilin eğrisini taşır
    }

    [Theory]
    [InlineData("{ bozuk")]
    [InlineData("""{"Profiller":[{"Ad":"X","Guc":"Uydurma"}]}""")]
    public void Bozuk_dosya_bos_ayar_verir(string icerik)
    {
        File.WriteAllText(_yol, icerik);
        Assert.Empty(PerformansAyarlari.Oku(_yol).Profiller);
    }

    [Fact]
    public void Elle_duzenlenmis_degerler_sinirlanir()
    {
        File.WriteAllText(_yol, """
            {"Profiller":[
              {"Ad":"sessiz","Guc":"Sessiz","WindowsPlani":"381b4222-f694-41f0-9685-ff5bb260df2e","FrekansYuzde":50,"Turbo":false,"Fan":"Otomatik"},
              {"Ad":"A","Guc":"Sessiz","WindowsPlani":"381b4222-f694-41f0-9685-ff5bb260df2e","FrekansYuzde":500,"Turbo":false,"Fan":"Otomatik"},
              {"Ad":"A","Guc":"Eglence","WindowsPlani":"381b4222-f694-41f0-9685-ff5bb260df2e","FrekansYuzde":0,"Turbo":true,"Fan":"Otomatik"}
            ],"TepsiProfili":"Yok"}
            """);
        var a = PerformansAyarlari.Oku(_yol);
        var p = Assert.Single(a.Profiller); // hazır adı ve yinelenen ad düşer
        Assert.Equal(100, p.FrekansYuzde);
        Assert.Equal(default, p.CpuEgrisi); // boş eğri boş kalır

        File.WriteAllText(_yol, """{"Profiller":[{"Ad":"E","Guc":"Sessiz","WindowsPlani":"381b4222-f694-41f0-9685-ff5bb260df2e","FrekansYuzde":50,"Turbo":false,"Fan":"Ozel","CpuEgrisi":{"T2":41,"D2":10,"T3":80,"D3":40},"GpuEgrisi":{"T2":41,"D2":10,"T3":80,"D3":12}}]}""");
        var e = Assert.Single(PerformansAyarlari.Oku(_yol).Profiller);
        Assert.Equal(new FanEgrisi(41, 15, 80, 40), e.CpuEgrisi);
        Assert.Equal(new FanEgrisi(41, 15, 80, 15), e.GpuEgrisi);
        Assert.Null(a.TepsiProfili);
    }

    [Fact]
    public void Kopya_adi_tekil_ve_ad_degisince_tepsi_tasinir()
    {
        var a = new PerformansAyarlari();
        var k1 = a.Kopyala(HazirProfiller.Sessiz);
        var k2 = a.Kopyala(HazirProfiller.Sessiz);
        Assert.Equal("Sessiz kopyası 2", k2.Ad);

        a.TepsiProfili = k1.Ad;
        a.Degistir(k1, k1 with { Ad = "Oyun" });
        Assert.Equal("Oyun", a.TepsiProfili);
        Assert.Throws<ArgumentException>(() => a.Degistir(k2, k2 with { Ad = "Oyun" }));
        Assert.Throws<ArgumentException>(() => a.Degistir(k2, k2 with { Ad = "dengeli" }));

        a.Sil(a.Profiller[0]);
        Assert.Null(a.TepsiProfili);
        Assert.True(HazirProfiller.Kilitli(HazirProfiller.Dengeli));
        Assert.False(HazirProfiller.Kilitli(k2));
    }

    [Fact]
    public void Hazir_egriler_iki_fan_icin_gecerli() =>
        Assert.All(HazirEgriler.Hepsi, h =>
        {
            Assert.Null(h.Cpu.Hata(FanEgrisi.CpuKisilma));
            Assert.Null(h.Gpu.Hata(FanEgrisi.GpuKisilma));
            Assert.Null(h.Cpu.Hata(100)); // EC'nin 4. noktası (komut 14 doğrulaması)
            Assert.Null(h.Gpu.Hata(99));
        });

    [Fact]
    public void Kisilma_noktasini_asan_eski_egri_rampaya_tasinir()
    {
        // Kullanıcının profilleri (15.11): "ultra Sessiz" GPU t3 = 85 = kısılma noktası, "custom" CPU t3 = 88 (2°C'lik dik rampa)
        File.WriteAllText(_yol, """{"Profiller":[{"Ad":"ultra Sessiz","Guc":"Sessiz","WindowsPlani":"381b4222-f694-41f0-9685-ff5bb260df2e","FrekansYuzde":35,"Turbo":false,"Fan":"Ozel","CpuEgrisi":{"T2":50,"D2":20,"T3":85,"D3":45},"GpuEgrisi":{"T2":50,"D2":25,"T3":85,"D3":55}},{"Ad":"custom","Guc":"Eglence","WindowsPlani":"cfda36e9-41fd-4b93-b905-94299a13d052","FrekansYuzde":85,"Turbo":true,"Fan":"Otomatik","CpuEgrisi":{"T2":50,"D2":25,"T3":88,"D3":48},"GpuEgrisi":{"T2":50,"D2":65,"T3":85,"D3":90}}]}""");
        var l = PerformansAyarlari.Oku(_yol).Profiller;
        Assert.Equal(new FanEgrisi(50, 25, 85, 46), l[1].CpuEgrisi); // 85°C'de eski eğrinin değeri: 25 + 23×35/38 (= hazır Dengeli)
        Assert.Equal(new FanEgrisi(50, 65, 80, 86), l[1].GpuEgrisi);
        var p = l[0];
        Assert.Equal(new FanEgrisi(50, 20, 85, 45), p.CpuEgrisi); // t3 = 90 − 5: dokunulmaz
        Assert.Equal(new FanEgrisi(50, 25, 80, 50), p.GpuEgrisi); // 80°C'de eski eğrinin değeri: 25 + 30×30/35
        var eski = new FanEgrisi(50, 25, 85, 55);
        for (var c = 30; c <= 80; c++)
            Assert.InRange(p.GpuEgrisi.Deger(c, FanEgrisi.GpuKisilma) - eski.Deger(c, FanEgrisi.GpuKisilma), -1, 1);
        Assert.Equal(100, p.GpuEgrisi.Deger(FanEgrisi.GpuKisilma, FanEgrisi.GpuKisilma));
    }

    [Fact]
    public void Guvenli_durum_sirasi()
    {
        var d = new SahteDchu(T13());
        var p = new ProfilTestleri.SahtePlan();
        p.Etkinlestir(WindowsGucPlani.KopyaGuid(WindowsGucPlani.Dengeli));
        var s = new ProfilUygulayici(d, p, new FanKontrol(d, TimeSpan.Zero)).GuvenliDurum();

        Assert.Equal([AdimDurumu.Yazildi, AdimDurumu.Yazildi, AdimDurumu.Dogrulandi], s.Select(a => a.Durum));
        Assert.Equal([(0x79, 0x1900_0000L), (0x79, 0x0100_0000L), (0x69, 0x0FL), (0x79, 0x1900_0003L)], d.Yazilanlar);
        Assert.Equal(WindowsGucPlani.Dengeli, p.Etkin);
    }

    [Fact]
    public void Plan_listesi_dengeliyi_icerir_kopyalari_icermez() // salt okuma
    {
        var l = WindowsGucPlani.Planlar();
        Assert.Contains(l, x => x.Guid == WindowsGucPlani.Dengeli);
        Assert.DoesNotContain(l, x => x.Ad.StartsWith(WindowsGucPlani.KopyaOnEki));
    }

    [Fact]
    public void Eski_dosya_yeni_ayarlari_varsayilanla_acar()
    {
        File.WriteAllText(_yol, """{"Profiller":[],"TepsiProfili":null}""");
        var a = PerformansAyarlari.Oku(_yol);
        Assert.Equal(96, a.AcilEsik);
        Assert.False(a.YenidenUygula);
        Assert.Equal(4100, a.EnYuksekMhz);
        Assert.Equal(DogrulamaPolitikasi.FanOtomatik, a.DogrulamaHatasi);
    }

    [Fact]
    public void Yeni_ayarlar_sinirlanir_ve_gecersiz_son_profil_silinir()
    {
        File.WriteAllText(_yol, """{"AcilEsik":80,"SonProfil":"Yok","DogrulamaHatasi":7,"EnYuksekMhz":99999}""");
        var a = PerformansAyarlari.Oku(_yol);
        Assert.Equal(92, a.AcilEsik);
        Assert.Equal(PerformansAyarlari.EnCokMhz, a.EnYuksekMhz);
        Assert.Null(a.SonProfil);
        Assert.Equal(DogrulamaPolitikasi.FanOtomatik, a.DogrulamaHatasi);
    }

    [Fact]
    public void Son_profil_ad_degisince_tasinir_silinince_bosalir()
    {
        var a = new PerformansAyarlari();
        var k = a.Kopyala(HazirProfiller.Dengeli);
        a.SonProfil = k.Ad;
        var y = k with { Ad = "Yeni" };
        a.Degistir(k, y);
        Assert.Equal("Yeni", a.SonProfil);
        Assert.Same(y, a.Bul("Yeni"));
        a.Sil(y);
        Assert.Null(a.SonProfil);
        Assert.Same(HazirProfiller.Sessiz, a.Bul("Sessiz"));
    }
}
