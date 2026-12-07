# Slash komutları

**Türkçe** · [English](../../en/articles/slash-commands.md)

Metot parametreleri Discord seçeneklerine dönüşür. Aşağıdaki örnekte sayı isteğe bağlıdır. Komut çağrıldığında yönlendirici seçenek adlarını eşleştirir ve değeri handler'a verir.

```csharp
using CordSharp.Core.Commands;

public sealed class Utilities : ModuleBase
{
    [SlashCommand("ping", "Check whether the bot is online")]
    public Task PingAsync([OptionDescription("Optional number")] int? number = null) =>
        Context.RespondAsync(number.HasValue ? $"Pong! {number}" : "Pong!", ephemeral: true);
}
```

Modülü `InteractionService.RegisterModule<Utilities>()` ile ekle. Şemaları `ExportApplicationCommandSchemas()` ile çıkar. Her şemayı `RegisterApplicationCommandAsync` ile kaydet. Gateway'in `InteractionCreated` olayında `ExecuteInteractionAsync` çağır. [Başlangıç rehberi](getting-started.md) bağlantı ve kapanışı da gösterir.

Uzun işlemlerde önce `await Context.DeferAsync(true)`, iş bitince `await Context.EditOriginalAsync(builder)` kullan. Kullanıcı ve bot izinleri için `RequireUserPermission` ve `RequireBotPermission` attribute'ları vardır.
