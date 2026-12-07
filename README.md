# CordSharp

![CordSharp for Discord API v10 on .NET 8 and .NET 9](docs/images/readme/overview.png)

[![Build and tests](https://github.com/FragileFiniteQuin/CordSharp.main/actions/workflows/verify.yml/badge.svg)](https://github.com/FragileFiniteQuin/CordSharp.main/actions/workflows/verify.yml)
[![.NET 8 and 9](https://img.shields.io/badge/.NET-8%20%7C%209-512BD4)](#installation)
[![MIT license](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
[![Discord community](https://img.shields.io/badge/Discord-Join%20the%20community-5865F2?logo=discord&logoColor=white)](https://discord.gg/8sAETpdhv5)

CordSharp is a C# client for Discord API v10. Use it to receive Gateway events, register slash commands, make REST requests, or handle signed HTTP interactions in ASP.NET Core. The initial release is **`1.0.0`**.

**[Installation](#installation) · [First bot](#your-first-slash-command) · [Examples](#examples) · [API coverage](#api-coverage) · [Tests](#build-and-test)**

[English documentation](docs/en/index.md) · [Türkçe dokümantasyon](docs/tr/index.md)

Ask questions, share feedback, or show what you're building in the [CordSharp Discord community](https://discord.gg/8sAETpdhv5).

## Installation

Create a console project and set `<TargetFramework>net8.0</TargetFramework>` or `net9.0` in `MyDiscordBot.csproj` before adding the package.

```sh
dotnet new console -n MyDiscordBot
cd MyDiscordBot
dotnet add package CordSharp --version 1.0.0
```

If you already have a local build, point NuGet at the directory containing the package.

```sh
dotnet add package CordSharp --version 1.0.0 --source <path-to-artifacts>
```

![Animated installation walkthrough showing project creation, package installation, and environment configuration](docs/images/readme/install.gif)

## Your first slash command

1. Create an application in the [Discord Developer Portal](https://discord.com/developers/applications). Install it on a development server with the `bot` and `applications.commands` scopes.
2. Set `CORDSHARP_BOT_TOKEN` in the process environment. Set `CORDSHARP_GUILD_ID` to your development server ID so the command is registered there.
3. Put the code below in `Program.cs` and run `dotnet run`. Use `/ping` in the development server. Press Ctrl+C to disconnect.

![Animated walkthrough showing the Gateway becoming ready and the bot sending a private Pong response](docs/images/readme/first-command.gif)

<details>
<summary>Complete Program.cs for /ping</summary>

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

</details>

The GIFs illustrate the expected flow. The examples use placeholder values and show no credentials.

## Examples

### Components V2

Use `WithLayout` to build a message from text displays, action rows, and containers. This handler sends a private card with a button. Clicking it invokes the handler registered for its `custom_id`.

```csharp
using CordSharp.Core.Commands;
using CordSharp.Core.Gateway;
using CordSharp.Core.Models;

public sealed class PanelModule : ModuleBase
{
    [SlashCommand("panel", "Show bot status")]
    public Task PanelAsync() => Context.RespondAsync(new DiscordMessageBuilder()
        .WithAllowedMentions(DiscordAllowedMentions.None)
        .WithLayout(new DiscordContainer
        {
            AccentColor = 0x5865F2,
            Components = new DiscordComponent[]
            {
                new DiscordTextDisplay { Content = "## Status\nThe bot is online." },
                new DiscordActionRow().AddButton(new DiscordButton
                {
                    Style = 1, Label = "Check again", CustomId = "status:check"
                })
            }
        }), ephemeral: true);

    [ComponentInteraction("status:check")]
    public Task CheckAsync() => Context.RespondAsync("Still online.", ephemeral: true);
}
```

Register the module with `commands.RegisterModule<PanelModule>()`. In the Gateway handler, pass `data.Name` for command and autocomplete interactions (types 2 and 4), and `data.CustomId` for button, select and modal interactions (types 3 and 5).

![Animated Components V2 walkthrough showing how a layout becomes a private interaction response](docs/images/readme/components.gif)

### Commands that take longer to finish

Defer your first response before doing network or database work. Edit the original response when the operation finishes.

```csharp
[SlashCommand("identity", "Show the connected bot account")]
public async Task IdentityAsync()
{
    await Context.DeferAsync(ephemeral: true);
    var user = await Context.Client.GetCurrentBotUserAsync();

    await Context.EditOriginalAsync(new DiscordMessageBuilder()
        .WithAllowedMentions(DiscordAllowedMentions.None)
        .WithContent(user?.Username ?? "Identity unavailable."));
}
```

### REST with or without a Gateway connection

The REST client can run independently. Prefer the dedicated method where one exists. For other routes, use the catalog and provide the path parameters Discord expects.

```csharp
using CordSharp.Core;
using CordSharp.Core.Models;

using var rest = new CordSharpClient(token);

var member = await rest.GetGuildMemberAsync(guildId, userId);
var invite = await rest.ExecuteApiAsync<DiscordInvite>(
    DiscordApi.InviteResolve,
    new Dictionary<string, string> { ["code"] = inviteCode });
```

### Signed interactions in ASP.NET Core

Install the optional `CordSharp.Http` package. Use the public key for your Discord application and configure its Interactions Endpoint URL to point to the route. The package verifies signatures and answers Discord's endpoint verification PING.

```csharp
using CordSharp.Http;

app.MapDiscordInteractions("/interactions", discordApplicationPublicKey,
    (interaction, cancellationToken) => Task.FromResult(
        new DiscordInteractionResponse(4, new { content = "Pong!", flags = 64 })));
```

This HTTP example returns a response directly. For Gateway-based bots, use the command router in the quick start. [Discord interaction delivery and response types](https://docs.discord.com/developers/interactions/receiving-and-responding)

## API coverage

![Architecture diagram showing Gateway and signed HTTP delivery into bot code, with REST calls back to Discord](docs/images/readme/architecture.svg)

| Area | Available in CordSharp |
| --- | --- |
| Gateway | Intents, typed events, raw dispatch, reconnect and resume, per-shard cache and sharded sessions |
| Commands | Prefix, slash and context menus, typed options, autocomplete, subcommands, permissions and cooldowns |
| Messages | Embeds, Components V2, buttons, selects, modals, attachments, allowed mentions and polls |
| Server resources | Members and roles, audit logs, invites, webhooks, schedule listing and external event creation, active and archived threads |
| REST catalog | 245 operations from a pinned Discord v10 OpenAPI preview. Some require you to supply request fields or a response model |
| OAuth2 | Authorization code flow with PKCE, state and issuer verification, token refresh, revocation and bearer requests |
| Voice and Activities | Gateway voice-state handshake and server-side Activity lookup |

DAVE media transport, the Embedded App SDK and the Social SDK are outside the scope of version 1.0.0.

## Build and test

Repository checks use .NET 10 SDK tooling and exercise the .NET 8 and .NET 9 library targets. The HTTP checks run on .NET 10. The checks require no Discord token.

```sh
dotnet build CordSharp.Core.slnx -c Release --warnaserror
dotnet run --project tests/OfflineChecks -c Release -f net8.0
dotnet run --project tests/OfflineChecks -c Release -f net9.0
dotnet run --project tests/HttpChecks -c Release
```

Core code lives under [`CordSharp/`](CordSharp). REST, Gateway, commands and models have their own folders. The ASP.NET Core adapter is under [`CordSharp.Http/`](CordSharp.Http) and the release workflow is under [`.github/workflows/`](.github/workflows).

## Troubleshooting

| Symptom | Check |
| --- | --- |
| The package cannot be found | Confirm the version is available on your package feed, or point NuGet to the directory that contains the local `.nupkg`. |
| `/ping` does not appear | Confirm the application is installed in the same server as `CORDSHARP_GUILD_ID` and has the `applications.commands` scope. |
| A button or modal expires | Route types 3 and 5 using the custom ID and acknowledge within Discord's three-second interaction deadline. |
| Gateway connection closes after identify | Check the bot token and its configured intents. Enable privileged intents in the Developer Portal only when the bot uses them. |

## License

[MIT](LICENSE)
