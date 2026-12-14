using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MonsterPerformans.Cekirdek;

namespace MonsterPerformans.Sayfalar;

/// <summary>
/// Hafif çizgi grafiği (bağımlılık yok): CPU °C, GPU °C, CPU ve GPU fanı % sol eksende (0–100);
/// CPU GHz sağ eksende (0–<see cref="EnCokGhz"/>).
/// </summary>
public sealed class Grafik : FrameworkElement
{
    const double EnCokGhz = 5;
    public static readonly Brush GpuRengi = Dondur(new SolidColorBrush(Color.FromRgb(0x6C, 0xCB, 0x5F)));
    public static readonly Brush FanRengi = Dondur(new SolidColorBrush(Color.FromRgb(0x9E, 0x9E, 0x9E)));
    public static readonly Brush GpuFanRengi = Dondur(new SolidColorBrush(Color.FromRgb(0xB5, 0xE8, 0xAE)));
    public static readonly Brush GhzRengi = Dondur(new SolidColorBrush(Color.FromRgb(0xFF, 0xB9, 0x00)));
    static readonly Pen Izgara = Dondur(new Pen(new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)), 1));
    static readonly Brush EtiketRengi = Dondur(new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)));

    IReadOnlyList<Olcum> _veri = [];
    int _pencere = 60;

    /// <summary>Pencere = gösterilen saniye; az veri varsa çizgi sağdan başlar.</summary>
    public void Ayarla(IReadOnlyList<Olcum> veri, int pencere)
    {
        _veri = veri;
        _pencere = pencere;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        const double sol = 28, sag = 32;
        double g = ActualWidth - sol - sag, y = ActualHeight;
        if (g <= 0 || y <= 0) return;
        var dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        foreach (var d in new[] { 0, 25, 50, 75, 100 })
        {
            var yy = Y(d);
            dc.DrawLine(Izgara, new Point(sol, yy), new Point(sol + g, yy));
            var yazi = Yazi(d.ToString(CultureInfo.InvariantCulture));
            dc.DrawText(yazi, new Point(sol - 6 - yazi.Width, Math.Clamp(yy - yazi.Height / 2, 0, y - yazi.Height)));
            var ghz = Yazi((d * EnCokGhz / 100).ToString("0.##", CultureInfo.GetCultureInfo("tr-TR")));
            dc.DrawText(ghz, new Point(sol + g + 6, Math.Clamp(yy - ghz.Height / 2, 0, y - ghz.Height)));
        }

        var vurgu = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.DeepSkyBlue;
        Ciz(dc, o => o.Dchu.Gecerli ? o.Dchu.CpuC : null, new Pen(vurgu, 2));
        Ciz(dc, o => o.Gpu?.C, new Pen(GpuRengi, 2));
        Ciz(dc, o => o.Dchu.Gecerli ? o.Dchu.CpuDuty : null, new Pen(FanRengi, 1.5) { DashStyle = DashStyles.Dash });
        Ciz(dc, o => o.Dchu.Gecerli ? o.Dchu.GpuDuty : null, new Pen(GpuFanRengi, 1.5) { DashStyle = DashStyles.Dot });
        Ciz(dc, o => o.GercekMHz / 10 / EnCokGhz, new Pen(GhzRengi, 1.5));

        double Y(double deger) => 4 + (y - 8) * (1 - Math.Clamp(deger, 0, 100) / 100);

        FormattedText Yazi(string s) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, EtiketRengi, dip);

        void Ciz(DrawingContext d, Func<Olcum, double?> sec, Pen kalem)
        {
            var geo = new StreamGeometry();
            using (var c = geo.Open())
            {
                var acik = false;
                var kayma = _pencere - _veri.Count;
                for (var i = 0; i < _veri.Count; i++)
                {
                    if (sec(_veri[i]) is not { } v) continue; // boş ölçüm atlanır, çizgi kopmaz (NVML GPU sıcaklığını aralıklı döndürür)
                    var p = new Point(sol + g * (i + kayma) / Math.Max(1, _pencere - 1), Y(v));
                    if (acik) c.LineTo(p, true, false);
                    else { c.BeginFigure(p, false, false); acik = true; }
                }
            }
            geo.Freeze();
            d.DrawGeometry(null, kalem, geo);
        }
    }

    static T Dondur<T>(T f) where T : Freezable { f.Freeze(); return f; }
}
