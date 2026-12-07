# Monetization, Auto-Mod & Polls

**English** · [Türkçe](../../tr/articles/monetization-automod.md)

CordSharp supports the latest features of Discord's v10 API out-of-the-box.

## 1. Creating Native Polls

You can now create elegant polls that render beautifully within Discord's native UI.
Simply use the `DiscordPollBuilder` model.

```csharp
var poll = new DiscordPollBuilder()
    .WithQuestion("What do you think of CordSharp?")
    .AddAnswer("It's amazing!")
    .AddAnswer("It's perfect!")
    .WithDuration(24) // Poll will run for 24 hours
    .WithMultiselect(false)
    .Build();

var message = new DiscordMessageBuilder()
    .WithContent("Please cast your vote:")
    .WithPoll(poll);

await client.SendComplexMessageAsync(channelId, message);
```

## 2. Monetization (Selling Premium Features)

If you are selling premium features on your bot (SKUs), you can easily check if your users or guilds own the required Premium Entitlements via CordSharp.

```csharp
// List the store items (SKUs) registered to your application
var skus = await client.GetSKUsAsync(ApplicationId);

foreach(var sku in skus)
{
    Console.WriteLine($"Item: {sku.Name}");
}

// Check if a user has purchased a specific product (Entitlements)
var entitlements = await client.GetEntitlementsAsync(
    applicationId: ApplicationId,
    userId: UserId
);

if (entitlements != null && entitlements.Count > 0)
{
    Console.WriteLine("This user is a PREMIUM member!");
}
```

## 3. Managing Auto-Mod Rules

You can dynamically configure and manage auto-moderation rules (like profanity or spam filters) in your servers programmatically.

```csharp
var rule = new AutoModRule
{
    Name = "Profanity Filter",
    EventType = 1, // Message Send
    TriggerType = 1, // Keyword
    TriggerMetadata = new AutoModTriggerMetadata
    {
        KeywordFilter = new List<string> { "badword1", "badword2" }
    },
    Actions = new List<AutoModAction>
    {
        new AutoModAction 
        { 
            Type = 1 // Block Message
        }
    },
    Enabled = true
};

// Add the Rule to the Server
await client.CreateAutoModRuleAsync(GuildId, rule, auditLogReason: "Configured via bot panel");
```
