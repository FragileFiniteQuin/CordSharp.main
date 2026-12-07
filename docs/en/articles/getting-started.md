# Write your first bot

**English** · [Türkçe](../../tr/articles/getting-started.md)

Create an application in the Discord Developer Portal and install the bot in your development server with the `bot` and `applications.commands` scopes. Set `CORDSHARP_BOT_TOKEN` to its bot token and `CORDSHARP_GUILD_ID` to the development server ID.

```sh
dotnet new console -n MyDiscordBot
cd MyDiscordBot
```

Set the target framework in `MyDiscordBot.csproj` to `net8.0` or `net9.0`, then install the package.

```sh
dotnet add package CordSharp --version 1.0.0
```

Put the following code in `Program.cs`.

```csharp
using CordSharp.Core;
using CordSharp.Core.Commands;
using CordSharp.Core.Gateway;
using CordSharp.Core.Models;

string token = Environment.GetEnvironmentVariable("CORDSHARP_BOT_TOKEN")
    ?? throw new InvalidOperationException("Set CORDSHARP_BOT_TOKEN.");
ulong guildId = ulong.Parse(Environment.GetEnvironmentVariable("CORDSHARP_GUILD_ID")
    ?? throw new InvalidOperationException("Set CORDSHARP_GUILD_ID."));

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; shutdown.Cancel(); };

await using var bot = new CordSharpBuilder().WithToken(token).Build();
var commands = new InteractionService();
commands.RegisterModule<PingModule>();

bot.InteractionCreated += interaction =>
    interaction.Type == 2 && interaction.Data is { } data
        ? commands.ExecuteInteractionAsync(new CommandContext(interaction, bot.RestClient), data.Name)
        : Task.CompletedTask;

try
{
    var user = await bot.RestClient.GetCurrentBotUserAsync(shutdown.Token)
        ?? throw new InvalidOperationException("Discord returned no bot identity.");
    foreach (var schema in commands.ExportApplicationCommandSchemas())
        await bot.RestClient.RegisterApplicationCommandAsync(user.Id, schema, guildId, shutdown.Token);
    await bot.ConnectAsync();
    await bot.Completion.WaitAsync(shutdown.Token);
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }

public sealed class PingModule : ModuleBase
{
    [SlashCommand("ping", "Check whether the bot is online")]
    public Task PingAsync() => Context.RespondAsync("Pong!", ephemeral: true);
}
```

Run `dotnet run` and invoke `/ping` in the development server. Press Ctrl+C to disconnect after receiving `Pong!`.
