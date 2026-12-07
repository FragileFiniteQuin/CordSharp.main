# Slash commands

**English** · [Türkçe](../../tr/articles/slash-commands.md)

Method parameters become Discord options. An optional parameter can have a default value. The dispatcher matches incoming options by name.

```csharp
using CordSharp.Core.Commands;

public sealed class Utilities : ModuleBase
{
    [SlashCommand("ping", "Check whether the bot is online")]
    public Task PingAsync([OptionDescription("Optional number")] int? number = null) =>
        Context.RespondAsync(number.HasValue ? $"Pong! {number}" : "Pong!", ephemeral: true);
}
```

Register the module with `InteractionService.RegisterModule<Utilities>()`, export schemas with `ExportApplicationCommandSchemas()` and register each with `RegisterApplicationCommandAsync`. Call `ExecuteInteractionAsync` from the Gateway's `InteractionCreated` handler. The [Getting started guide](getting-started.md) includes connection and shutdown handling.

For long operations, call `await Context.DeferAsync(true)` first, then `await Context.EditOriginalAsync(builder)` to deliver the result. Use `RequireUserPermission` and `RequireBotPermission` to declare permission requirements.
