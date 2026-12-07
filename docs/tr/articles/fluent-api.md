# Akıcı Sözdizimi (Fluent API)

**Türkçe** · [English](../../en/articles/fluent-api.md)

CordSharp 3.0 ile birlikte bot mantığınızı "İngilizce konuşur gibi" (veya çok daha akıcı bir şekilde) yazmanızı sağlayacak yeni Fluent API (Akıcı Sözdizimi) özellikleri eklendi. Artık sürekli ID'leri alıp `CordSharpClient`'a göndermek yerine, eylemleri doğrudan nesnelerin üzerinde çalıştırabilirsiniz!

## Eski Yöntem vs. Yeni Yöntem

### Mesaj Gönderme

**Eski Yöntem (3.0 Öncesi):**
```csharp
await client.SendMessageAsync(ulong.Parse(channel.Id), "Merhaba Dünya!");
```

**Yeni Yöntem (Fluent API):**
```csharp
await channel.SendMessageAsync(client, "Merhaba Dünya!");
```

### Mesaj Silme
```csharp
// Eski
await client.DeleteMessageAsync(ulong.Parse(channel.Id), message.Id);

// Yeni
await message.DeleteAsync(client);
```

### Kullanıcı Yasaklama (Ban)
```csharp
// Eski
await client.BanUserAsync(ulong.Parse(guild.Id), user.Id, "Spam");

// Yeni
await user.BanAsync(client, ulong.Parse(guild.Id), "Spam");
```

## Nasıl Kullanılır?
Dosyanızın en üstüne uzantılar (extensions) ad uzayını (namespace) eklemeniz yeterlidir:
```csharp
using CordSharp.Core.Extensions;
```

Bunu yaptığınız an `DiscordChannel`, `DiscordUser`, `DiscordMessage`, ve `DiscordGuild` nesnelerinizin üzerinde yeni extension (uzantı) metotları belirecektir.

> [!NOTE]
> HTTP isteğini göndermek için extension metoduna `CordSharpClient` örneğini ver.
