using CordSharp.Core.Commands;
using CordSharp.Core.Gateway;

var commands = new InteractionService();
commands.RegisterModule<PingModule>();
await SmokeChecks.RunAsync(commands);

public sealed class PingModule : ModuleBase
{
    [SlashCommand("cordsharp-ping", "Check command routing")]
    public Task PingAsync([OptionDescription("Optional number")] int? number = null) =>
        Context.RespondAsync(number.HasValue ? $"Pong! {number}" : "Pong!", ephemeral: true);
}
