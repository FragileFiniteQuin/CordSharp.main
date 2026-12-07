# Advanced Sharding

**English** · [Türkçe](../../tr/articles/advanced-sharding.md)

If your bot resides in more than 2,500 servers (Guilds), Discord does not allow you to run your bot over a single Gateway WebSocket connection. It requires you to split the data into segments, a process known as **Sharding**.

With CordSharp, sharding management is so highly automated that you don't have to deal with manual connections at all.

## Using CordSharpShardedClient

All you need to do is use **`CordSharpShardedClient`** instead of `CordSharpGatewayClient`.

```csharp
using System;
using System.Threading.Tasks;
using CordSharp.Core.Gateway;

class Program
{
    static async Task Main(string[] args)
    {
        string token = "YOUR_SECRET_BOT_TOKEN_HERE";

        // Create the Orchestrator
        var shardedClient = new CordSharpShardedClient(token);

        // Triggers when any shard successfully connects (id: indicates which shard)
        shardedClient.Ready += (shardId, user) =>
        {
            Console.WriteLine($"[Shard {shardId}] Logged in successfully!");
            return Task.CompletedTask;
        };

        // MAJOR ADVANTAGE: You listen to events from a single pool.
        // Regardless of which shard receives the message, this method is triggered.
        shardedClient.MessageCreated += (msg) =>
        {
            Console.WriteLine($"Message received: {msg.Content}");
            return Task.CompletedTask;
        };

        // When you call StartAsync(), CordSharp automatically asks Discord:
        // "How many shards do I need?"
        // If the answer is 50, it initializes 50 distinct WebSocket connections 
        // strictly adhering to the rate-limit constraints (max_concurrency).
        await shardedClient.StartAsync();

        await Task.Delay(-1);
    }
}
```

### What Happens Behind the Scenes?
- CordSharp fetches the **Recommended Shards** count by hitting Discord's `/gateway/bot` endpoint.
- It instantiates exactly that many `CordSharpGatewayClient` objects.
- It intercepts all events triggered by these instances (Gateways), aggregates them, and exposes them to you as a **single event stream**. This means you don't have to manage arrays or loops of clients.
