using System.Text.Json.Serialization;

namespace CordSharp.Core.Models;

public sealed class DiscordAllowedMentions
{
    public static DiscordAllowedMentions None => new();
    [JsonPropertyName("parse")] public IReadOnlyList<string> Parse { get; init; } = Array.Empty<string>();
    [JsonPropertyName("users")] public IReadOnlyList<string>? Users { get; init; }
    [JsonPropertyName("roles")] public IReadOnlyList<string>? Roles { get; init; }
    [JsonPropertyName("replied_user")] public bool RepliedUser { get; init; }
}
