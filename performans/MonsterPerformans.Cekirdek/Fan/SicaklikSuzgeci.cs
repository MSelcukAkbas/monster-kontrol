namespace MonsterPerformans.Cekirdek.Fan;

/// <summary>
/// Fan eğrisinin girişi: son 13 saniyenin ortadaki 7 örneğinin ortalaması (TUXEDO Control Center'ın Clevo fan
/// döngüsündeki süzgeç). En sıcak çekirdeğin tek saniyelik ±1–2°C sıçramaları dik kısılma rampasında fanı oynatmasın:
/// 15.11 CS2 kaydında fanın yön değiştirmesi dakikada 5,7'den 1,3'e iner. Acil durum ham sıcaklıkla çalışır.
/// </summary>
public sealed class SicaklikSuzgeci
{
    const int Pencere = 13, Atilan = 3; // her uçtan 3 örnek atılır, ortadaki 7 kalır
    readonly Queue<int> _son = new();

    /// <summary>Örneği ekler, süzülmüş sıcaklığı verir. Pencere dolana kadar tüm örneklerin ortalaması.</summary>
    public int Ekle(int c)
    {
        _son.Enqueue(c);
        if (_son.Count > Pencere) _son.Dequeue();
        var s = _son.Order().ToArray();
        var orta = s.Length == Pencere ? s[Atilan..^Atilan] : s;
        return (int)Math.Round(orta.Average(), MidpointRounding.AwayFromZero);
    }

    public void Temizle() => _son.Clear();
}
