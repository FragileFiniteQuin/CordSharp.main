// =============================================================================
//  DiscordUser.cs — Immutable Enterprise Data Representation Mapping
//  Target Runtime  : .NET 8 / .NET 9
//  Namespace       : CordSharp.Core.Models
//  Author          : CordSharp Architecture Team
// =============================================================================

using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    /// <summary>
    /// Represents a foundational Discord user structure context mapped from API v10 nodes.
    /// </summary>
    public class DiscordUser
    {
        [JsonPropertyName("id")]
        public string IdString { get; set; } = string.Empty;

        /// <summary>The computational Snowflake boundary ID parsed natively into an unsigned long.</summary>
        [JsonIgnore]
        public ulong Id => ulong.TryParse(IdString, out ulong parsedId) ? parsedId : 0;

        [JsonPropertyName("username")]
        public string Username { get; set; } = string.Empty;

        [JsonPropertyName("discriminator")]
        public string Discriminator { get; set; } = string.Empty;

        [JsonPropertyName("avatar")]
        public string? Avatar { get; set; }

        [JsonPropertyName("bot")]
        public bool IsBot { get; set; }

        [JsonPropertyName("mfa_enabled")]
        public bool IsMfaEnabled { get; set; }

        [JsonPropertyName("locale")]
        public string Locale { get; set; } = string.Empty;
    }
}