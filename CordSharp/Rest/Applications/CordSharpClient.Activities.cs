using System.Globalization;

namespace CordSharp.Core;

public sealed record DiscordActivityLocation(string Id, string Kind, string ChannelId, string? GuildId);
public sealed record DiscordActivityInstance(string ApplicationId, string InstanceId, string LaunchId,
    DiscordActivityLocation Location, IReadOnlyList<string> Users);

public sealed partial class CordSharpClient
{
    public Task<DiscordActivityInstance?> GetActivityInstanceAsync(ulong applicationId, string instanceId,
        CancellationToken cancellationToken = default) =>
        ExecuteApiAsync<DiscordActivityInstance>(DiscordApi.ApplicationsGetActivityInstance,
            new Dictionary<string, string>
            {
                ["application_id"] = applicationId.ToString(CultureInfo.InvariantCulture),
                ["instance_id"] = instanceId
            }, cancellationToken: cancellationToken);
}
