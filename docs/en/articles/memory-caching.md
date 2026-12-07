# Gateway cache

**English** · [Türkçe](../../tr/articles/memory-caching.md)

Each Gateway connection maintains its own guild, channel and message cache. The default capacity is 1000 messages per connection. When the cache is full, the oldest inserted message is evicted. A message edit updates its entry. Use zero capacity to disable message retention.

```csharp
await using var bot = new CordSharp.Core.CordSharpBuilder()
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
