# 🔥 Kamp Ateşi

Görev çubuğunun üstünde duran küçük bir kamp yeri ve odak sayacı. **Sen çalıştıkça ateş büyür,** Loki de yanında uyur.

Kurulum gerektirmez: Windows'ta hazır gelen PowerShell ve .NET ile çalışır. [Saksı](https://github.com/HQPE/ai-projects-masaustu-bitki), [Simit](https://github.com/HQPE/ai-projects-masaustu-kedi), [Akvaryum](https://github.com/HQPE/ai-projects-masaustu-akvaryum) ve [Pencere Havası](https://github.com/HQPE/ai-projects-masaustu-pencere)'nın kardeşi.

![Bekleyen ateş, odağın başı, odağın sonu ve mola](docs/kamp.png)

## ⚡ Kullanım

1. **`KampAtesi.vbs`** dosyasına çift tıkla.
2. Çalışmaya başlarken ateşe tıkla. Tabelada kalan süre görünür.

- **Duraklat, devam et:** ateşe yeniden tıkla.
- **Taşı:** sürükleyip istediğin yere bırak.
- **Loki'yi sev:** Loki'ye tıkla.
- **Menü:** kampa ya da sağ alttaki simgeye sağ tıkla. Kapatmak için **Çıkış**.

> `KampAtesi.bat` de aynı işi yapar ama bir an konsol penceresi açar.

## 🏕️ Kampta neler olur?

| Olan | Kampta |
|---|---|
| **Bekliyor** | Ateş küçücük yanar |
| **Odak sürüyor** | Ateş büyür, çevre ısınıp aydınlanır, Loki uyur |
| **Odak bitti** | Kıvılcımlar saçılır, bir ateş böceği daha gelir |
| **Mola** | Loki uyanır ve şekerleme kızartır |

Her ateş böceği o gün bitirdiğin bir odaktır; en fazla 12 tanesi görünür ve gece yarısı sıfırlanır. Bilgisayar uykuya geçerse sayaç duraklar, o süre odaktan sayılmaz.

## ⚙️ Menü

Bugünün ve son 7 günün toplamı, odak süresi (15, 25, 45, 60 dakika), mola süresi (5, 10, 15 dakika), Loki, bitince ses çal, boyut, her zaman üstte, tıklamalar içinden geçsin, Windows açılınca başlat, konumu sıfırla.

Tam ekran oyun veya film açılınca kamp gizlenir ama sayaç işlemeye devam eder.

## 🔒 Gizlilik

İnternete hiç bağlanmaz. Ayarlar ve günlük odak sayıları `%APPDATA%\KampAtesiMasaustu\ayarlar.txt` dosyasında saklanır, hatalar `kampatesi-hata.log` dosyasına yazılır.

## 🧠 Nasıl çalışır?

- `KampAtesi.cs`, Windows'ta hazır gelen C# derleyicisiyle `kampatesi.ps1` tarafından açılışta derlenir.
- Alev bir resim değildir: küçük bir ızgarada ısı aşağıdan yukarı yayılır ve soğur.
- Bütün çizimler ve sesler dosya kullanmadan kodla üretilir.

## Lisans

Kod MIT lisanslıdır.
