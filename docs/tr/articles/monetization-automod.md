# Para Kazanma (Monetization) & Auto-Mod & Anketler

**Türkçe** · [English](../../en/articles/monetization-automod.md)

CordSharp, Discord'un v10 API'sindeki en güncel özellikleri destekler. 

## 1. Native Anketler (Polls) Oluşturma

Artık Discord'un kendi arayüzünde görünen, şık anketler oluşturabilirsiniz.
Bunun için `DiscordPollBuilder` modelini kullanmanız yeterlidir.

```csharp
var poll = new DiscordPollBuilder()
    .WithQuestion("Sizce CordSharp nasıl?")
    .AddAnswer("Harika!")
    .AddAnswer("Mükemmel!")
    .WithDuration(24) // Anket 24 saat sürecek
    .WithMultiselect(false)
    .Build();

var message = new DiscordMessageBuilder()
    .WithContent("Lütfen oylamaya katılın:")
    .WithPoll(poll);

await client.SendComplexMessageAsync(kanalId, message);
```

## 2. Para Kazanma (Premium Özellikler Satma)

Eğer botunuzda premium özellikler satıyorsanız (SKU), kullanıcılarınızın veya sunucuların Premium yetkilere (Entitlements) sahip olup olmadığını CordSharp ile kolayca kontrol edebilirsiniz.

```csharp
// Uygulamanıza tanımlı mağaza ürünlerini (SKU) listeleyin
var skus = await client.GetSKUsAsync(UygulamaId);

foreach(var sku in skus)
{
    Console.WriteLine($"Ürün: {sku.Name}");
}

// Bir kullanıcının bu ürünü satın alıp almadığını kontrol etme (Entitlements)
var entitlements = await client.GetEntitlementsAsync(
    applicationId: UygulamaId,
    userId: KullaniciId
);

if (entitlements != null && entitlements.Count > 0)
{
    Console.WriteLine("Bu kullanıcı PREMIUM üye!");
}
```

## 3. Auto-Mod Kuralları Yönetme

Sunuculardaki otomatik moderasyon (küfür, spam koruması) filtrelerini kod üzerinden dinamik olarak ayarlayabilir veya kurallar oluşturabilirsiniz.

```csharp
var rule = new AutoModRule
{
    Name = "Küfür Filtresi",
    EventType = 1, // Message Send
    TriggerType = 1, // Keyword
    TriggerMetadata = new AutoModTriggerMetadata
    {
        KeywordFilter = new List<string> { "kötüsöz1", "kötüsöz2" }
    },
    Actions = new List<AutoModAction>
    {
        new AutoModAction 
        { 
            Type = 1 // Block Message (Mesajı Engelle)
        }
    },
    Enabled = true
};

// Kuralı Sunucuya Ekle
await client.CreateAutoModRuleAsync(SunucuId, rule, auditLogReason: "Bot paneli üzerinden ayarlandı");
```
