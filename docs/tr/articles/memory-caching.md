# Gateway önbelleği

**Türkçe** · [English](../../en/articles/memory-caching.md)

Her Gateway bağlantısı kendi sunucu, kanal ve mesaj önbelleğini tutar. Mesaj kapasitesi bağlantı başına varsayılan olarak 1000'dir. Sınır aşıldığında ilk eklenen mesaj çıkar. Düzenlemeler aynı kaydı günceller. Mesaj saklamayı kapatmak için kapasiteyi sıfır ver.

```csharp
using CordSharp.Core;

await using var bot = new CordSharpBuilder()
    .WithToken(Environment.GetEnvironmentVariable("CORDSHARP_BOT_TOKEN")!)
    .WithMessageCacheSize(250)
    .Build();

bot.MessageUpdated += message =>
{
    if (bot.Cache.TryGetMessage(message.Id, out var cached))
        Console.WriteLine(cached?.Content);
    return Task.CompletedTask;
};
await bot.ConnectAsync();
await bot.Completion;
```
