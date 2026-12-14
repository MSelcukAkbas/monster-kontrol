using MonsterKontrol.Dchu;
using MonsterPerformans.Cekirdek.Sensorler;

namespace MonsterPerformans.Cekirdek;

/// <summary>Sensörlerden tek örnek alır. Donanıma yazmaz.</summary>
public sealed class Ornekleyici(IDchu dchu, PdhSayaclari pdh, Nvml? nvml)
{
    static readonly double?[] PdhYok = new double?[PdhSayaclari.Sayaclar.Length];

    /// <param name="tam">false: yalnız sıcaklık ve fan (DCHU + GPU sıcaklığı); PDH okunmaz, GHz boş kalır.</param>
    public Olcum Oku(bool tam = true) =>
        new(DateTime.Now, DchuDurumu.Coz(dchu.TamponOku(Komutlar.DurumTamponu)), tam ? pdh.Oku() : PdhYok, nvml?.Oku(tam));
}
