using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MonsterPerformans.Cekirdek.Guc;

namespace MonsterPerformans.Sayfalar;

public partial class AyarlarSayfasi : UserControl
{
    static readonly Brush Kirmizi = new SolidColorBrush(Color.FromRgb(0xFF, 0x45, 0x45));
    bool _yukleniyor;

    public AyarlarSayfasi()
    {
        InitializeComponent();
        Baslat.IsChecked = WindowsIleBaslat.Acik;
        for (var c = AcilDurum.EnDusukEsik; c <= AcilDurum.EnYuksekEsik; c++) Esik.Items.Add($"{c}°C");
        if (App.DonanimHatasi is { } hata)
        {
            DchuNoktasi.Fill = Kirmizi;
            DchuBaslik.Text = "Clevo sürücüsü bulunamadı: profiller uygulanamaz";
            DchuAyrinti.Text = hata;
        }
        else
        {
            DchuAyrinti.Text = App.DllYolu;
            DchuAyrinti.ToolTip = App.DllYolu;
        }
        if (!App.NvmlVar)
        {
            NvmlNoktasi.Fill = Kirmizi;
            NvmlBaslik.Text = "NVIDIA sürücüsü (NVML) bulunamadı";
        }
        Loaded += (_, _) =>
        {
            App.DurumDegisti += Dugme;
            Dugme();
        };
        Unloaded += (_, _) => App.DurumDegisti -= Dugme;
    }

    void Dugme()
    {
        GuvenliDugmesi.IsEnabled = App.DonanimVar && !App.Mesgul;
        var a = App.Ayarlar;
        _yukleniyor = true;
        Yeniden.IsChecked = a.YenidenUygula;
        Esik.SelectedIndex = a.AcilEsik - AcilDurum.EnDusukEsik;
        Politika.SelectedIndex = (int)a.DogrulamaHatasi;
        EnYuksekMhz.Value = a.EnYuksekMhz;
        _yukleniyor = false;
        SonProfilYazisi.Text = a.SonProfil is { } p ? $"Son profil: {p}" : "Son profil yok (güvenli durumda ya da hiç seçilmedi).";
        AcilYazisi.Text = App.AcilKademe == AcilKademe.Yok ? "" : $"Şu an acil durumda: {AcilDurum.Ad(App.AcilKademe)}.";
    }

    void Ayar_Degisti(object sender, RoutedEventArgs e)
    {
        if (_yukleniyor || !IsLoaded) return;
        var a = App.Ayarlar;
        a.YenidenUygula = Yeniden.IsChecked == true;
        a.AcilEsik = AcilDurum.EnDusukEsik + Math.Max(0, Esik.SelectedIndex);
        a.DogrulamaHatasi = (DogrulamaPolitikasi)Math.Max(0, Politika.SelectedIndex);
        if (EnYuksekMhz.Value is { } mhz) a.EnYuksekMhz = Math.Clamp((int)Math.Round(mhz), PerformansAyarlari.EnAzMhz, PerformansAyarlari.EnCokMhz);
        App.AyarlarDegisti();
    }

    void Baslat_Click(object sender, RoutedEventArgs e)
    {
        WindowsIleBaslat.Acik = Baslat.IsChecked == true;
        Baslat.IsChecked = WindowsIleBaslat.Acik; // kayıt defterinde gerçekte ne olduğunu göster
    }

    async void Guvenli_Click(object sender, RoutedEventArgs e)
    {
        await App.GuvenliDurumaDon();
        GuvenliSonuc.Text = App.SonIslem;
        GuvenliSonuc.Visibility = Visibility.Visible;
    }
}
