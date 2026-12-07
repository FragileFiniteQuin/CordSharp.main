# Gelişmiş Ölçeklendirme (Sharding)

**Türkçe** · [English](../../en/articles/advanced-sharding.md)

Eğer botunuz 2.500'den fazla sunucuda (Guild) bulunuyorsa, Discord botunuzu tek bir Gateway WebSocket bağlantısı üzerinden çalıştırmanıza izin vermez. Veriyi bölümlere (Shard) ayırmanızı şart koşar.

CordSharp ile Sharding yönetimi, manuel olarak bağlantılarla uğraşmanıza gerek kalmayacak kadar otomatiktir.

## CordSharpShardedClient Kullanımı

Tek yapmanız gereken `CordSharpGatewayClient` yerine **`CordSharpShardedClient`** kullanmaktır.

```csharp
using System;
using System.Threading.Tasks;
using CordSharp.Core.Gateway;

class Program
{
    static async Task Main(string[] args)
    {
        string token = "SİZİN_GİZLİ_BOT_TOKEN_INIZ";

        // Orkestratörü (Yöneticiyi) oluşturun
        var shardedClient = new CordSharpShardedClient(token);

        // Herhangi bir shard bağlandığında çalışacak (id: Hangi shard olduğunu söyler)
        shardedClient.Ready += (shardId, user) =>
        {
            Console.WriteLine($"[Shard {shardId}] Başarıyla giriş yaptı!");
            return Task.CompletedTask;
        };

        // BÜYÜK AVANTAJ: Event'leri tek bir havuzda dinlersiniz.
        // Hangi shard'dan mesaj gelirse gelsin bu metod tetiklenir.
        shardedClient.MessageCreated += (msg) =>
        {
            Console.WriteLine($"Bir mesaj alındı: {msg.Content}");
            return Task.CompletedTask;
        };

        // StartAsync(null) dediğinizde CordSharp otomatik olarak Discord'a sorar:
        // "Benim kaç shard'a ihtiyacım var?"
        // Eğer 50 ise, 50 farklı WebSocket bağlantısını rate-limit kurallarına (max_concurrency) 
        // tam uyacak şekilde 5'er saniye arayla başlatır.
        await shardedClient.StartAsync();

        await Task.Delay(-1);
    }
}
```

### Arka Planda Neler Oluyor?
- CordSharp, Discord'un `/gateway/bot` adresine giderek **Tavsiye Edilen Shard (Recommended Shards)** sayısını çeker.
- Tam o sayı kadar `CordSharpGatewayClient` instance'ı yaratır.
- Tüm bu instance'ların (Gateway'lerin) tetiklediği eventleri alır, birleştirir ve size **tek bir event** gibi sunar. Böylece döngülerle uğraşmazsınız.
