# Fate/hollow ataraxia — Türkçe Yama

[![Son sürüm](https://img.shields.io/github/v/release/efi-ii/fate-hollow-ataraxia-turkce-yama?label=s%C3%BCr%C3%BCm)](https://github.com/efi-ii/fate-hollow-ataraxia-turkce-yama/releases/latest)
[![İndirme](https://img.shields.io/github/downloads/efi-ii/fate-hollow-ataraxia-turkce-yama/total?label=indirme)](https://github.com/efi-ii/fate-hollow-ataraxia-turkce-yama/releases)
![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20Android-blue)
[![Lisans: MIT](https://img.shields.io/badge/ara%C3%A7lar-MIT-green)](LICENSE)
![Discord: efi_ii](https://img.shields.io/badge/Discord-efi__ii-5865F2?logo=discord&logoColor=white)

**Türkçe yama: efi** · Soru ve yardım için Discord: **efi_ii**

**Fate/hollow ataraxia** için Türkçe çeviri yaması. Hikaye, menüler, arayüz, haritalar,
oyun içi görseller ve mini oyunlar (Belalı Hanafuda Günlüğü, Harekat: Illya'nın Şatosu,
Tohsaka Tapınağı) Türkçedir.

Fate/stay night'ın Türkçe yaması: [fate-stay-night-turkce-yama](https://github.com/efi-ii/fate-stay-night-turkce-yama)

<p align="center">
  <img src="docs/ekran/1.webp" width="49%" alt="Bazett">
  <img src="docs/ekran/2.webp" width="49%" alt="Dolunay">
  <img src="docs/ekran/3.webp" width="49%" alt="Rin, Sakura ve Mitsuzuri">
  <img src="docs/ekran/4.webp" width="49%" alt="Şiir ekranı">
</p>

## ⬇️ İndir

**[⬇️ Türkçe Yama — en son sürümü indir](https://github.com/efi-ii/fate-hollow-ataraxia-turkce-yama/releases/latest)**

Zip'in içinde:

| Dosya | Ne işe yarar |
|---|---|
| `Kurulum.exe` | Oyunu bilgisayarda kendisi bulup yamayı kurar / kaldırır |
| `patch_lang_turkish.xp3` | Yamanın kendisi |
| `OKUBENI.txt` | Kurulum anlatımı |
| `Android/` | Kirikiroid2 uygulaması ve Android kurulum anlatımı |

## ⚠️ Gerekenler

> **Bu yama oyunun Steam sürümüyle çalışmaz.** Yalnızca İngilizce yama kurulabilen orijinal PC sürümü içindir.

- **Fate/hollow ataraxia** ve üzerine kurulu **İngilizce yama** (`patch_lang_english.xp3`).
  Oyun bu pakette yoktur; kendi kopyanızın olması gerekir.
- Windows ya da Android 10+ (Kirikiroid2 ile).

Oyun klasörünü şu dosyalardan tanıyabilirsiniz:
`FateFD.exe` (veya `hollow-….exe`), `data.xp3`, `patch.xp3`, `patch_lang_english.xp3`

## 💻 PC kurulumu

### Kolay kurulum (önerilen)
1. Zip'i bir klasöre çıkarın (zip'in içinden doğrudan çalıştırmayın).
2. `Kurulum.exe`'yi çalıştırın. Oyunu bilgisayarınızda kendisi arar.
   Bulamazsa oyun klasörünü pencereye sürükleyin ya da **Gözat...** ile seçin.
3. **Türkçe Yamayı Kur**'a basın.

> Windows "Windows bilgisayarınızı korudu" derse: **Ek bilgi → Yine de çalıştır**.

### Elle kurulum
`patch_lang_turkish.xp3` dosyasını oyun klasörüne (`data.xp3`'ün yanına) kopyalayın. Hepsi bu.

### Türkçe başlatma
- Windows diliniz Türkçe ise oyun ilk açılışta Türkçe gelir.
- Değilse: oyun penceresinin üstündeki menüden **Language → Türkçe**.

## 📱 Android kurulumu

Zip'teki `Android` klasöründe **Kirikiroid2** uygulaması ve adım adım anlatım (`ANDROID_KURULUM.txt`) var. Kısaca:

1. `Kirikiroid2.apk`'yı kurun, uygulamaya **Tüm dosyaları yönetme** izni verin.
2. Oyun klasörünü telefona kopyalayın (`patch_hd.xp3`, `.exe`, `.dll`, `.tpm` ve `settings.tjs` gerekmez).
3. Oyunun kendi `Android` klasöründeki `xp3filter.tjs` ve `config.ksc` dosyalarını telefondaki oyun klasörüne koyun.
4. `patch_lang_turkish.xp3`'ü oyun klasörüne koyup adını **`patch_lang_russian.xp3`** yapın
   (oyun Android'de yalnızca belirli dil adlarını tanıyor; menüde yine "Türkçe" yazar).
5. Kirikiroid2'de `data.xp3`'ü açın.
6. Dil: sağ alttaki **≡** → soldaki menü simgesi → **言語(&Language) → &Türkçe**.

Android 11 emülatöründe denendi. Android'de oyun 4:3 oranında ve standart çözünürlükte çalışır.

## 🎮 Discord

Windows'ta Discord açıkken profilinizde oyunun hangi bölümünde olduğunuz görünür
(ör. *Emiya Konağı · 3. gün — Kral için seçilen*).
İstemiyorsanız kurulumda kutunun işaretini kaldırın ya da oyun klasörüne
`discord_kapali.txt` adlı boş bir dosya koyun.

## 🗑️ Kaldırma

`Kurulum.exe` → **Yamayı Kaldır**, ya da oyun klasöründen `patch_lang_turkish.xp3`'ü silin.
Kayıt dosyalarınız etkilenmez.

## ❓ Sık sorulanlar

**Kayıtlarım silinir mi?** Hayır. Yama oyunun kendi dosyalarına dokunmaz, ayrı bir dil paketi olarak eklenir.

**İngilizceye geri dönebilir miyim?** Evet, istediğiniz an dil menüsünden.

**Her şey çevrildi mi?** Yetişkinlere yönelik 5 sahne pakette yoktur; bu sahneler Türkçe değildir.

**Hata buldum, nereye bildireyim?** Bu sayfadaki [Issues](../../issues) bölümüne;
mümkünse ekran görüntüsüyle ve hangi sahne olduğunu yazarak.

## 🤝 Katkıda bulunma

Çeviriyi doğrudan düzeltmek isterseniz `ceviri/po/` altındaki dosyalarda değişiklik yapıp pull request açabilirsiniz;
ayrıntılar [CONTRIBUTING.md](CONTRIBUTING.md) dosyasında.

## 🛠️ Geliştirme

Yama, bu repodaki araçlarla İngilizce dil paketinden (`patch_lang_english.xp3`) üretilir.

```
ceviri/
  po/hikaye/        Hikaye metni — senaryo dosyası başına bir .po
  po/arayuz/        Menüler, arayüz, mini oyunlar, karakter adları
  ekler/            Dil ayarları ve Discord desteği (language.dic)
  proje.ini         Oyun klasörü, kaynak/hedef dil ayarları
tool/
  src/              fhaceviri: XP3 okuma/yazma, .ks ↔ .po dönüşümü, paket derleme
  Gorsel.cs         Çevrilmiş görselleri çizen araç
  SdUret.cs         HD görsellerden standart çözünürlüklü olanları üretir (Android bunları kullanır)
  kurulum/          Kurulum.exe (WinForms) ve OKUBENI
docs/
  terim_bankasi.txt Terim sözlüğü
```

Ek bir SDK gerekmez; Windows'taki .NET Framework 4 C# derleyicisi (`csc.exe`) kullanılır.

```powershell
# 1) Araçları derle
.\tool\build.ps1

# 2) ceviri\proje.ini içindeki "oyun=" satırını kendi oyun klasörünüzle değiştirin

# 3) Çeviriyi kontrol et, paketi oluşturup oyuna kur
.\tool\bin\fhaceviri.exe kontrol ceviri
.\tool\bin\fhaceviri.exe derle ceviri --kur
```

> Çevrilmiş görseller oyunun telifli varlıklarından türetildiği için repoda yoktur; Discord eklentisi
> (`krdiscordrpc.dll`, `ceviri/ekler/` içine konur) de ayrıca indirilir.
> Eksiksiz paket için [Releases](../../releases) sayfasını kullanın.

## 📄 Lisans

`tool/` altındaki kaynak kod [MIT lisansı](LICENSE) ile dağıtılır.
Çeviri metinleri hayranlar tarafından hazırlanmış, ücretsiz ve ticari olmayan bir çalışmadır.

## Hakkında

- Çeviri ve yama: **efi**
- Çeviri, oyunun İngilizce metninden yapay zeka yardımıyla yapılmıştır.
- Android uygulaması: Kirikiroid2 (debloated sürüm); lisans ve kaynak bilgisi `ANDROID_KURULUM.txt` içindedir.

Fate/hollow ataraxia'nın tüm hakları © TYPE-MOON'a aittir.
Bu, hayranlar tarafından yapılmış ücretsiz ve resmî olmayan bir çeviri yamasıdır;
TYPE-MOON ile bir bağlantısı yoktur. Yama oyunun kendisini içermez.
