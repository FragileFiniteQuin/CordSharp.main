using CordSharp.Core.Models;

namespace CordSharp.Core;

public sealed partial class CordSharpClient
{
    public Task<DiscordMessage?> EndPollAsync(ulong channelId, ulong messageId, CancellationToken cancellationToken = default) =>
        SendAndDeserializeAsync<DiscordMessage>(HttpMethod.Post, $"channels/{channelId}/polls/{messageId}/expire", cancellationToken: cancellationToken);

    public async Task<IReadOnlyList<DiscordUser>> GetPollAnswerVotersAsync(ulong channelId, ulong messageId,
        int answerId, int limit = 25, ulong? after = null, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
        if (answerId < 1) throw new ArgumentOutOfRangeException(nameof(answerId));
        string route = $"channels/{channelId}/polls/{messageId}/answers/{answerId}?limit={limit}";
        if (after.HasValue) route += $"&after={after}";
        var page = await SendAndDeserializeAsync<VotersPage>(HttpMethod.Get, route, cancellationToken: cancellationToken).ConfigureAwait(false);
        return page?.Users ?? throw new InvalidDataException("Missing poll voters in response.");
    }

    private sealed record VotersPage(List<DiscordUser> Users);

    public Task<DiscordPinsPage?> GetChannelPinsAsync(ulong channelId, int limit = 50,
        DateTimeOffset? before = null, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(limit));
        string route = $"channels/{channelId}/messages/pins?limit={limit}";
        if (before.HasValue) route += "&before=" + Uri.EscapeDataString(before.Value.ToString("O"));
        return SendAndDeserializeAsync<DiscordPinsPage>(HttpMethod.Get, route, cancellationToken: cancellationToken);
    }

    public Task<List<DiscordGuild>?> GetCurrentUserGuildsAsync(int limit = 200, ulong? before = null,
        ulong? after = null, int? shard = null, bool withCounts = false, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 200) throw new ArgumentOutOfRangeException(nameof(limit));
        if (shard < 0) throw new ArgumentOutOfRangeException(nameof(shard));
        string route = $"users/@me/guilds?limit={limit}";
        if (before.HasValue) route += $"&before={before}";
        if (after.HasValue) route += $"&after={after}";
        if (shard.HasValue) route += $"&shard={shard}";
        if (withCounts) route += "&with_counts=true";
        return SendAndDeserializeAsync<List<DiscordGuild>>(HttpMethod.Get, route, cancellationToken: cancellationToken);
    }

    public Task<DiscordInvite?> CreateTargetedInviteAsync(ulong channelId, IReadOnlyCollection<ulong> userIds,
        CancellationToken cancellationToken = default) =>
        SendAndDeserializeAsync<DiscordInvite>(HttpMethod.Post, $"channels/{channelId}/invites",
            new { target_user_ids = FormatInviteUsers(userIds) }, cancellationToken: cancellationToken);

    public Task AddInviteTargetUsersAsync(string code, IReadOnlyCollection<ulong> userIds, CancellationToken cancellationToken = default) =>
        ChangeInviteTargetsAsync(code, userIds, DiscordApi.BulkAddInviteTargetUsers, cancellationToken);

    public Task RemoveInviteTargetUsersAsync(string code, IReadOnlyCollection<ulong> userIds, CancellationToken cancellationToken = default) =>
        ChangeInviteTargetsAsync(code, userIds, DiscordApi.BulkRemoveInviteTargetUsers, cancellationToken);

    private async Task ChangeInviteTargetsAsync(string code, IReadOnlyCollection<ulong> ids, DiscordApiOperation operation, CancellationToken ct)
    {
        using var response = await ExecuteApiAsync(operation, new Dictionary<string, string> { ["code"] = code },
            body: new { user_ids = FormatInviteUsers(ids) }, cancellationToken: ct).ConfigureAwait(false);
    }

    private static string[] FormatInviteUsers(IReadOnlyCollection<ulong> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count is < 1 or > 1000 || ids.Contains(0UL)) throw new ArgumentException("Supply 1–1000 valid user IDs.", nameof(ids));
        return ids.Select(id => id.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    }
}
