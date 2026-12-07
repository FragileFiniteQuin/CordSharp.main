namespace CordSharp.Core.Models;

public sealed record DiscordPin(DateTimeOffset PinnedAt, DiscordMessage Message);
public sealed record DiscordPinsPage(IReadOnlyList<DiscordPin> Items, bool HasMore);
