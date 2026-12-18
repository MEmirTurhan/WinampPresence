# Winamp Presence 0.1.0

Winamp Classic için Türkçe, bağımlılıksız Windows Rich Presence istemcisi.

## Kullanım
1. Discord masaüstü uygulamasını aç. Kullanıcı Ayarları > Aktivite Gizliliği bölümünde aktivite paylaşımının açık olduğundan emin ol.
2. Winamp'ta şarkı çal.
3. WinampPresence.exe dosyasını aç ve Bağlan'a bas. Application ID hazır girilmiştir.
4. Sistem tepsisine küçültülebilir. Pencerenin X düğmesi tepsiye gizler; tamamen kapatmak için tepsi menüsünden Çıkış seç.
5. İstersen Windows ile başlat seçeneğini aç. Bu seçenek uygulamanın bulunduğu konumu kaydeder, dolayısıyla EXE'yi önce kalıcı bir klasöre taşı.

## Görsel
Discord Developer Portal'da kendi uygulamana bir Rich Presence görseli yükleyip anahtarını uygulamadaki isteğe bağlı alana yazabilirsin. Görsel olmadan da çalışır.

## Teknik bilgiler
- .NET Framework 4.x, Windows Forms; ek paket veya kullanıcı tokenı/şifresi yok.
- Winamp pencere başlığı ve belgelenmiş IPC çağrıları üzerinden parça, durum ve zaman bilgisi okunur.
- Discord'a yerel named pipe üzerinden SET_ACTIVITY (Listening türü) gönderilir.
- Ayarlar LocalAppData\WinampPresence\settings.txt dosyasına yazılır.
- Sanatçı/parça ayrımı Winamp'ın standart "Sanatçı - Parça" başlık biçimine dayanır; farklı başlıklarda kesin sanatçı ayrıştırılamayabilir. Albüm kapağı ve Spotify birlikte dinleme bu sürümde yok.
- Aktivite paylaşımı herkese açık olabilir; istenmeyen paylaşımı Bağlantıyı kes ile durdur.

## Derleme ve test
PowerShell'de Build.ps1 çalıştır. Windows'un .NET Framework derleyicisi kullanılır.
Testler: 17/17 başarılı (yerel sahte Discord IPC dahil). Gerçek Discord profil görünümü henüz doğrulanmadı.

Referanslar:
- https://github.com/discord/discord-api-docs/blob/main/developers/topics/rpc.mdx
- https://github.com/hugovk/winamp/blob/master/wa_ipc.h
