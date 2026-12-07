using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    public class DiscordSKU
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("type")]
        public int Type { get; set; } // 5: Subscription, 6: Subscription Group

        [JsonPropertyName("application_id")]
        public string ApplicationId { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("slug")]
        public string Slug { get; set; } = string.Empty;
        
        [JsonPropertyName("flags")]
        public int Flags { get; set; }
    }

    public class DiscordEntitlement
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("sku_id")]
        public string SkuId { get; set; } = string.Empty;

        [JsonPropertyName("application_id")]
        public string ApplicationId { get; set; } = string.Empty;

        [JsonPropertyName("user_id")]
        public string? UserId { get; set; }

        [JsonPropertyName("type")]
        public int Type { get; set; }

        [JsonPropertyName("deleted")]
        public bool Deleted { get; set; }

        [JsonPropertyName("starts_at")]
        public string? StartsAt { get; set; }

        [JsonPropertyName("ends_at")]
        public string? EndsAt { get; set; }
        
        [JsonPropertyName("guild_id")]
        public string? GuildId { get; set; }
        
        [JsonPropertyName("consumed")]
        public bool Consumed { get; set; }
    }
}
