
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    /// <summary>
    /// Represents a fully materialized message layout object received from or sent to the Discord channels.
    /// </summary>
    public class DiscordMessage
    {
        [JsonPropertyName("id")]
        public string IdString { get; set; } = string.Empty;

        /// <summary>The computational Snowflake boundary ID parsed natively into an unsigned long.</summary>
        [JsonIgnore]
        public ulong Id => ulong.TryParse(IdString, out ulong parsedId) ? parsedId : 0;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;

        [JsonPropertyName("channel_id")]
        public string ChannelIdString { get; set; } = string.Empty;

        /// <summary>The computational Channel Snowflake boundary ID parsed natively into an unsigned long.</summary>
        [JsonIgnore]
        public ulong ChannelId => ulong.TryParse(ChannelIdString, out ulong parsedChannelId) ? parsedChannelId : 0;

        [JsonPropertyName("guild_id")]
        public string? GuildIdString { get; set; }

        [JsonIgnore]
        public ulong? GuildId => ulong.TryParse(GuildIdString, out ulong parsedGuildId) ? parsedGuildId : null;

        [JsonPropertyName("actor")]
        public DiscordUser? Actor { get; set; }
        [JsonPropertyName("flags")]
        public int Flags { get; set; }
        [JsonPropertyName("type")]
        public int Type { get; set; }

        [JsonPropertyName("author")]
        public DiscordUser? Author { get; set; }

        [JsonPropertyName("member")]
        public DiscordGuildMember? Member { get; set; }

        [JsonPropertyName("embeds")]
        public List<DiscordEmbed> Embeds { get; set; } = new();

        // Discord API v10 accepts components payload mapped under generic dynamic object abstractions internally
        [JsonPropertyName("components")]
        public List<JsonElement> Components { get; set; } = new();

        [JsonPropertyName("attachments")]
        public List<DiscordAttachment> Attachments { get; set; } = new();

        [JsonPropertyName("poll")]
        public DiscordPoll? Poll { get; set; }
    }
}
