using CordSharp.Core.Models;
using CordSharp.Core.Preconditions;

namespace CordSharp.Core;

public sealed partial class CordSharpClient
{
    public Task<DiscordChannel?> GetChannelAsync(ulong id, CancellationToken cancellationToken = default) =>
        SendAndDeserializeAsync<DiscordChannel>(HttpMethod.Get, $"channels/{id}", cancellationToken: cancellationToken);

    public Task<List<DiscordRole>?> GetGuildRolesAsync(ulong id, CancellationToken cancellationToken = default) =>
        SendAndDeserializeAsync<List<DiscordRole>>(HttpMethod.Get, $"guilds/{id}/roles", cancellationToken: cancellationToken);

    public Task<ulong> GetChannelMemberPermissionsAsync(ulong channelId, ulong userId, bool applyImplicit = true, CancellationToken cancellationToken = default) =>
        ReadPermissionsAsync($"channels/{channelId}/permissions/member/{userId}" + (applyImplicit ? "" : "?implicit=false"), cancellationToken);

    public Task<ulong> GetChannelRolePermissionsAsync(ulong channelId, ulong roleId, bool applyImplicit = true, CancellationToken cancellationToken = default) =>
        ReadPermissionsAsync($"channels/{channelId}/permissions/role/{roleId}" + (applyImplicit ? "" : "?implicit=false"), cancellationToken);

    public Task<ulong> GetGuildMemberPermissionsAsync(ulong guildId, ulong userId, CancellationToken cancellationToken = default) =>
        ReadPermissionsAsync($"guilds/{guildId}/permissions/member/{userId}", cancellationToken);

    public Task<ulong> GetGuildRolePermissionsAsync(ulong guildId, ulong roleId, CancellationToken cancellationToken = default) =>
        ReadPermissionsAsync($"guilds/{guildId}/permissions/role/{roleId}", cancellationToken);

    private async Task<ulong> ReadPermissionsAsync(string route, CancellationToken cancellationToken)
    {
        var response = await SendAndDeserializeAsync<System.Text.Json.JsonElement>(HttpMethod.Get, route, cancellationToken: cancellationToken).ConfigureAwait(false);
        return ulong.Parse(response.GetProperty("permissions").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
    }
}
