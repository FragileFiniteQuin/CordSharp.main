using System.Text.Json.Serialization;

namespace CordSharp.Core.Models;

public sealed class DiscordVoiceServerUpdate
{
    [JsonPropertyName("guild_id"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public ulong GuildId { get; init; }
    [JsonPropertyName("endpoint")] public string? Endpoint { get; init; }
    [JsonPropertyName("token")] public string Token { get; init; } = string.Empty;
}
