# Fluent API (English-like Syntax)

**English** · [Türkçe](../../tr/articles/fluent-api.md)

CordSharp 3.0 introduces a new Fluent API designed to make writing bot logic feel like speaking English. Instead of passing IDs around and relying solely on the `CordSharpClient`, you can now execute actions directly on the objects themselves!

## The Old Way vs. The New Way

### Sending Messages

**The Old Way (Pre 3.0):**
```csharp
await client.SendMessageAsync(ulong.Parse(channel.Id), "Hello World!");
```

**The New Way (Fluent API):**
```csharp
await channel.SendMessageAsync(client, "Hello World!");
```

### Deleting Messages
```csharp
// Old
await client.DeleteMessageAsync(ulong.Parse(channel.Id), message.Id);

// New
await message.DeleteAsync(client);
```

### Banning Users
```csharp
// Old
await client.BanUserAsync(ulong.Parse(guild.Id), user.Id, "Spamming");

// New
await user.BanAsync(client, ulong.Parse(guild.Id), "Spamming");
```

## How to use it?
Simply import the extensions namespace in your file:
```csharp
using CordSharp.Core.Extensions;
```

This will instantly light up all objects (`DiscordChannel`, `DiscordUser`, `DiscordMessage`, `DiscordGuild`) with the new extension methods.

> [!NOTE]
> Pass your `CordSharpClient` instance to the extension method to send the HTTP request.
