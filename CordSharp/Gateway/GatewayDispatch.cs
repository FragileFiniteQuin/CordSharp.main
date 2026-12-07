using System.Text.Json;
using System.Text.Json.Serialization;

namespace CordSharp.Core.Gateway;

public sealed record GatewayDispatch(string Name, long? Sequence, JsonElement Data);

public sealed class DiscordPollVote
{
    [JsonPropertyName("user_id"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public ulong UserId { get; init; }
    [JsonPropertyName("channel_id"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public ulong ChannelId { get; init; }
    [JsonPropertyName("message_id"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public ulong MessageId { get; init; }
    [JsonPropertyName("guild_id"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public ulong? GuildId { get; init; }
    [JsonPropertyName("answer_id")]
    public int AnswerId { get; init; }
}
