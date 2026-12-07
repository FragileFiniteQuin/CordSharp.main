# İlk botunu yaz

**Türkçe** · [English](../../en/articles/getting-started.md)

Discord Developer Portal’da bir uygulama oluşturup botu geliştirme sunucuna `bot` ve `applications.commands` kapsamlarıyla kur. Bot token’ını `CORDSHARP_BOT_TOKEN`, geliştirme sunucusunun kimliğini `CORDSHARP_GUILD_ID` ortam değişkenine koy.

```sh
dotnet new console -n MyDiscordBot
cd MyDiscordBot
```

`MyDiscordBot.csproj` içinde hedef framework olarak `net8.0` veya `net9.0` seç, ardından paketi kur.

```sh
dotnet add package CordSharp --version 1.0.0
```

Aşağıdaki kodu `Program.cs` dosyasına koy.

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

`dotnet run` ile başlat ve geliştirme sunucunda `/ping` komutunu çağır. `Pong!` yanıtını gördükten sonra Ctrl+C ile bağlantıyı kapatabilirsin.
