<p align="center"><img src="kontrol/MonsterKontrol/logo.png" width="96" alt="Monster Kontrol logosu"></p>

# Monster Kontrol

Monster ABRA A5 V16.6 (Clevo) dizüstü için üreticinin Control Center uygulamasının yerine geçen tek bir Windows uygulaması: klavye ışığı, fan ve güç denetimi, sistem izleme.

## Ekran görüntüleri

| Efektler | Işık |
|---|---|
| ![Efektler: on bir klavye efekti ve canlı önizleme](docs/ekran/monster-efektler.png) | ![Işık: renk ve parlaklık](docs/ekran/monster-klavye-isik.png) |
| **Fan eğrisi** | **Pano** |
| ![Fan eğrisi: CPU ve GPU için sürüklenebilir eğri](docs/ekran/monster-fan-egrisi.png) | ![Pano: sıcaklık, fan ve frekans grafiği](docs/ekran/monster-pano.png) |

## Özellikler

- **Klavye:** renk, parlaklık, 11 efekt (nefes, ateş, sıcaklığa göre renk…), tepsi simgesi ve hızlı panel.
- **Performans:** CPU/GPU sıcaklık, fan, frekans ve güç panosu; hazır ve özel fan/güç profilleri; aşırı ısınmada acil durum korumaları.
- **Geçmiş:** son 5 dakikanın sıcaklık, fan ve CPU GHz grafiği panoda; yalnız bellekte tutulur, diske yazılmaz.
- **MCP sunucusu:** Claude gibi yapay zekâ araçları klavyeyi yönetebilir (`klavye/MonsterKlavye.Mcp`). Ayrı exe yok: `MonsterKontrol.exe --mcp klavye` stdio MCP sunucusu olarak açılır.

## Uyumluluk

> ⚠️ Yalnız **Monster ABRA A5 V16.6** üzerinde test edildi. Fan ve güç komutları donanıma doğrudan yazar; başka modelde kullanmak risklidir.

| Parça | Gereken | Not |
|---|---|---|
| Donanım erişimi | Clevo "Acpi Bridge" sürücüsü (`InsydeDCHU.dll`) | Clevo tabanlı olmayan bilgisayarda klavye ve fan çalışmaz. |
| Klavye | Tek bölgeli RGB | Çok bölgeli klavyelerde doğru çalışmaz. |
| Fan | Bu modelin DCHU fan komutları | Başka Clevo modellerinde farklı olabilir. |
| İşlemci | Herhangi bir x64 işlemci | Frekans sınırı yüzde olarak verilir; yüzde, Performans ayarlarındaki **En yüksek frekans** değerine göre MHz'e çevrilir (varsayılan 4100: i5-10200H). |
| Ekran kartı | NVIDIA (isteğe bağlı) | GPU verileri `nvml.dll` ile okunur; NVIDIA yoksa bu alanlar boş kalır. |
| İşletim sistemi | Windows 10/11 x64 | |

## İndirme

[Releases](../../releases) sayfasından son `MonsterKontrol.exe` dosyasını indirip çalıştırın. Tek dosyadır, kurulum ya da .NET gerektirmez. Uygulama kapatılınca tepside çalışmaya devam eder; tamamen çıkmak için tepsi simgesinden **Çıkış** seçin.

## Derleme ve çalıştırma

[.NET 10 SDK](https://dotnet.microsoft.com/download) gerekir.

```bat
MonsterKontrol.bat
```

Bat dosyası uygulamayı derleyip başlatır; `MonsterKontrol.bat temiz` her şeyi sıfırdan derler. Uygulama açıksa önce tepsi simgesinden **Çıkış** yapın.

Testler:

```bat
dotnet test klavye\MonsterKlavye.Tests
dotnet test performans\MonsterPerformans.Cekirdek.Tests
dotnet test ortak\MonsterKontrol.Dchu.Tests
```

## Yeni sürüm yayınlama

`v` ile başlayan bir etiket gönderin; GitHub Actions testleri çalıştırır, exe'yi derler ve Release'e ekler:

```bat
git tag v1.0.0
git push origin v1.0.0
```

## Proje yapısı

| Klasör | İçerik |
|---|---|
| `kontrol/` | Monster Kontrol: tek pencere, iki bölümü bir arada başlatır |
| `klavye/` | Klavye motoru, efektler, sayfalar ve MCP sunucusu |
| `performans/` | Sensörler, fan/güç profilleri, kayıt, sayfalar ve MCP sunucusu |
| `ortak/` | `InsydeDCHU.dll` sarmalayıcısı ve komut tanımları |
| `docs/` | Donanım araştırması, ölçümler, kararlar (başlangıç: `docs/README.md`) |
| `prototip/` | Araştırma sırasında kullanılan Python/PowerShell betikleri ve ölçüm kayıtları |

## Lisans

[AGPL-3.0](LICENSE). Programı değiştirip dağıtırsanız ya da ağ üzerinden sunarsanız kaynak kodunu da aynı lisansla paylaşmanız gerekir. Kapalı kaynak `InsydeDCHU.dll` sürücü kitaplığı için [ek izin](LICENSE-EXCEPTION.md) var.

v1.1.0 ve önceki sürümler MIT lisansıyla yayınlandı.
