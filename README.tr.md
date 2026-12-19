# Ensign

[English](README.md) | **Türkçe** | [Deutsch](README.de.md)

Subnautica temalı, sistem olaylarını (açılış, internet bağlantısı, ekran kilidi, kapanış, batarya ve şarj durumu) algılayarak yapay zeka sesleriyle bildiren Windows masaüstü asistanı.

---

## Özellikler

- **Sistem ve Ağ İzleme:** Açılışta internet kontrolü, işletim sistemi ağ olayları + hızlı paralel ping ile anlık çevrimiçi/çevrimdışı algılama, ekran kilidi (`Win+L` ve otomatik kilitlenme) ve bilgisayar/oturum kapanışında veda sesleri.
- **Güç ve Batarya Bildirimleri:** Şarj kablosu takma/çıkarma, erken fişten çekme ve ayarlanabilir düşük pil eşiği (`%10 – %95`) uyarıları. *(Bataryası bulunmayan masaüstü bilgisayarlarda pil ayarları otomatik gizlenir.)*
- **DLC Ses Paketleri ve Hazır Taslaklar:** Uygulama boyutunu küçük tutmak için ses paketleri harici olarak [Ensign-Packs](https://github.com/Makroselo/Ensign-Packs) deposundan indirilir. İlk açılışta varsayılan **Cyclops** paketi otomatik kurulur; DLC ekranı kurulu paketlerin dosya bütünlüğünü denetler ve eksik dosya varsa **Yeniden İndir** seçeneği sunar.
- **Özel Ses Ekleme (Sürükle & Bırak):** `.mp3`, `.wav`, `.m4a` ve `.wma` dosyalarını doğrudan ilgili olay kutusuna sürükleyip bırakabilir veya tıklayarak seçebilirsiniz. Her satırdaki **Düzenle** butonuyla eklediğiniz sesler arasında geçiş yapabilir veya basılı tutarak silebilirsiniz.
- **Çoklu Dil Desteği:** İlk açılışta sistem dilini otomatik algılar; ek ayarlar panelinden **Türkçe**, **English** ve **Deutsch** arasında anında geçiş yapılabilir.
- **Sistem Tepsisinde Sessiz Çalışma:** Başlangıçta sağ altta sistem tepsisinde açılır; kapatıldığında veya küçültüldüğünde tepsiye gizlenir.
- **Tek Örnek & Otomatik Güncelleme:** Uygulama aynı anda birden fazla kez açılmaz (açık pencereyi öne getirir) ve GitHub Releases üzerinden yeni sürümleri otomatik denetler.

---

## Ekran Görüntüleri

| Ayarlar | DLC Paketleri |
| :---: | :---: |
| ![Ayarlar](docs/screenshots/settings.png) | ![DLC Paketleri](docs/screenshots/dlc.png) |

| Ses Tercihleri | Özel Ses Ekleme |
| :---: | :---: |
| ![Ses Tercihleri](docs/screenshots/voices.jpg) | ![Ses Ekleme](docs/screenshots/add-sound.jpg) |

---

## İndirme ve Kurulum

[Releases](https://github.com/Makroselo/Ensign/releases/latest) sayfasından sisteminize uygun tek-dosya sürümü indirebilirsiniz:

- **`Ensign.exe` (Hafif Sürüm):** Bilgisayarınızda [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) kuruluysa bunu indirin.
- **`Ensign-Standalone.exe` (Tek Başına Çalışan):** Ek kurulum gerektirmez, doğrudan çalışır.

> **Not:** İndirilen ses paketleri ve ayarlar `%LocalAppData%\Ensign\` klasöründe saklanır.

---

## Derleme (Geliştiriciler İçin)

Gereksinim: **.NET 10 SDK** (Windows)

```powershell
dotnet build Ensign.slnx -c Release
```

## Teşekkür

Arayüz tasarımı, özel buton stili (`RButton`) ve koyu tema yaklaşımı [G-Helper](https://github.com/seerge/g-helper) projesinden esinlenilmiştir.

## Lisans

Bu proje [MIT Lisansı](LICENSE.txt) ile lisanslanmıştır.
