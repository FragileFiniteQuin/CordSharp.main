using System.Text.Json;

namespace CordSharp.Core.Models;

public sealed record DiscordWebhook(string Id, int Type, string? GuildId, string? ChannelId, string? Name, string? Avatar, string? Token)
{
    public override string ToString() => $"DiscordWebhook {{ Id = {Id}, Type = {Type} }}";
}

public sealed record DiscordScheduledEvent(string Id, string GuildId, string? ChannelId, string Name,
    string? Description, DateTimeOffset ScheduledStartTime, DateTimeOffset? ScheduledEndTime,
    int EntityType, int Status, int? UserCount);

public sealed record DiscordThreadMember(string? Id, string? UserId, DateTimeOffset JoinTimestamp, int Flags);
public sealed record DiscordThreadPage(IReadOnlyList<DiscordThread> Threads, IReadOnlyList<DiscordThreadMember> Members, bool HasMore);

public sealed record DiscordAuditLogEntry(string Id, string? TargetId, string? UserId, int ActionType,
    string? Reason, IReadOnlyList<DiscordAuditLogChange>? Changes);
public sealed record DiscordAuditLogChange(string Key, JsonElement OldValue, JsonElement NewValue);
public sealed record DiscordAuditLog(IReadOnlyList<DiscordAuditLogEntry> AuditLogEntries, IReadOnlyList<DiscordUser> Users);
