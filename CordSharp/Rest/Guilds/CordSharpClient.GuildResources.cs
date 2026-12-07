using CordSharp.Core.Models;

namespace CordSharp.Core;

public sealed partial class CordSharpClient
{
    public Task<List<DiscordWebhook>?> GetChannelWebhooksAsync(ulong channelId, CancellationToken cancellationToken = default) =>
        SendAndDeserializeAsync<List<DiscordWebhook>>(HttpMethod.Get, $"channels/{channelId}/webhooks", cancellationToken: cancellationToken);

    public Task<DiscordWebhook?> CreateWebhookAsync(ulong channelId, string name, string? reason = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > 80) throw new ArgumentOutOfRangeException(nameof(name));
        return SendAndDeserializeAsync<DiscordWebhook>(HttpMethod.Post,
            $"channels/{channelId}/webhooks", new { name }, reason, cancellationToken);
    }

    public Task<DiscordWebhook?> GetWebhookAsync(ulong webhookId, CancellationToken cancellationToken = default) =>
        SendAndDeserializeAsync<DiscordWebhook>(HttpMethod.Get, $"webhooks/{webhookId}", cancellationToken: cancellationToken);

    public async Task DeleteWebhookAsync(ulong webhookId, string? reason = null, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Delete, $"webhooks/{webhookId}", auditReason: reason,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public Task<List<DiscordScheduledEvent>?> GetScheduledEventsAsync(ulong guildId, bool withUserCount = false,
        CancellationToken cancellationToken = default) =>
        SendAndDeserializeAsync<List<DiscordScheduledEvent>>(HttpMethod.Get,
            $"guilds/{guildId}/scheduled-events?with_user_count={(withUserCount ? "true" : "false")}", cancellationToken: cancellationToken);

    public Task<DiscordThreadPage?> GetActiveGuildThreadsAsync(ulong guildId, CancellationToken cancellationToken = default) =>
        SendAndDeserializeAsync<DiscordThreadPage>(HttpMethod.Get,
            $"guilds/{guildId}/threads/active", cancellationToken: cancellationToken);

    public Task<DiscordThreadPage?> GetArchivedThreadsAsync(ulong channelId, bool privateThreads = false,
        DateTimeOffset? before = null, int limit = 50, CancellationToken cancellationToken = default)
    {
        if (limit is < 2 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        string route = $"channels/{channelId}/threads/archived/{(privateThreads ? "private" : "public")}?limit={limit}";
        if (before.HasValue) route += "&before=" + Uri.EscapeDataString(before.Value.ToString("O"));
        return SendAndDeserializeAsync<DiscordThreadPage>(HttpMethod.Get, route, cancellationToken: cancellationToken);
    }

    public Task<DiscordAuditLog?> GetGuildAuditLogAsync(ulong guildId, int limit = 50, ulong? before = null,
        ulong? userId = null, int? actionType = null, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        string route = $"guilds/{guildId}/audit-logs?limit={limit}";
        if (before.HasValue) route += $"&before={before}";
        if (userId.HasValue) route += $"&user_id={userId}";
        if (actionType.HasValue) route += $"&action_type={actionType}";
        return SendAndDeserializeAsync<DiscordAuditLog>(HttpMethod.Get, route, cancellationToken: cancellationToken);
    }
    public Task<DiscordScheduledEvent?> CreateExternalScheduledEventAsync(ulong guildId, string name, string location,
        DateTimeOffset startsAt, DateTimeOffset endsAt, string? description = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(location);
        if (name.Length > 100 || location.Length > 100 || description?.Length > 1000)
            throw new ArgumentException("Scheduled event text exceeds Discord's length limit.");
        if (endsAt <= startsAt) throw new ArgumentOutOfRangeException(nameof(endsAt));
        return SendAndDeserializeAsync<DiscordScheduledEvent>(HttpMethod.Post, $"guilds/{guildId}/scheduled-events",
            new { name, description, privacy_level = 2, entity_type = 3, scheduled_start_time = startsAt,
                scheduled_end_time = endsAt, entity_metadata = new { location } }, cancellationToken: cancellationToken);
    }

    public async Task DeleteScheduledEventAsync(ulong guildId, ulong eventId, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Delete, $"guilds/{guildId}/scheduled-events/{eventId}",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
