using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    public class DiscordReaction
    {
        [JsonPropertyName("user_id")] public string UserId { get; set; } = string.Empty;
        [JsonPropertyName("channel_id")] public string ChannelId { get; set; } = string.Empty;
        [JsonPropertyName("message_id")] public string MessageId { get; set; } = string.Empty;
        [JsonPropertyName("guild_id")] public string? GuildId { get; set; }
        [JsonPropertyName("emoji")] public DiscordEmoji? Emoji { get; set; }
    }
}
