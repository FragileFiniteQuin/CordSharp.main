using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    public class DiscordRole
    {
        [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
        [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
        [JsonPropertyName("color")] public int Color { get; set; }
        [JsonPropertyName("hoist")] public bool Hoist { get; set; }
        [JsonPropertyName("position")] public int Position { get; set; }
        [JsonPropertyName("permissions")] public string Permissions { get; set; } = "0";
        [JsonPropertyName("managed")] public bool Managed { get; set; }
        [JsonPropertyName("mentionable")] public bool Mentionable { get; set; }
    }

    public class DiscordGuildMember
    {
        [JsonPropertyName("user")] public DiscordUser? User { get; set; }
        [JsonPropertyName("nick")] public string? Nickname { get; set; }
        [JsonPropertyName("roles")] public List<string> Roles { get; set; } = new();
        [JsonPropertyName("joined_at")] public string? JoinedAt { get; set; }
        [JsonPropertyName("mute")] public bool Mute { get; set; }
        [JsonPropertyName("deaf")] public bool Deaf { get; set; }
        [JsonPropertyName("communication_disabled_until")] public string? CommunicationDisabledUntil { get; set; }
        [JsonPropertyName("permissions")] public string? Permissions { get; set; }
    }

    public class DiscordGuild
    {
        [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
        [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
        [JsonPropertyName("icon")] public string? Icon { get; set; }
        [JsonPropertyName("owner_id")] public string? OwnerId { get; set; }
        [JsonPropertyName("approximate_member_count")] public int? ApproximateMemberCount { get; set; }
        [JsonPropertyName("approximate_presence_count")] public int? ApproximatePresenceCount { get; set; }
        [JsonPropertyName("premium_tier")] public int? PremiumTier { get; set; }
        [JsonPropertyName("features")] public List<string> Features { get; set; } = new();
        [JsonPropertyName("verification_level")] public int? VerificationLevel { get; set; }
        [JsonPropertyName("system_channel_id")] public string? SystemChannelId { get; set; }
    }

    public class DiscordBan
    {
        [JsonPropertyName("reason")] public string? Reason { get; set; }
        [JsonPropertyName("user")] public DiscordUser? User { get; set; }
    }

    public class DiscordInvite
    {
        [JsonPropertyName("code")] public string Code { get; set; } = string.Empty;
        [JsonPropertyName("guild")] public DiscordGuild? Guild { get; set; }
        [JsonPropertyName("channel")] public DiscordChannel? Channel { get; set; }
        [JsonPropertyName("uses")] public int? Uses { get; set; }
        [JsonPropertyName("max_uses")] public int? MaxUses { get; set; }
        [JsonPropertyName("max_age")] public int? MaxAge { get; set; }
        [JsonPropertyName("temporary")] public bool Temporary { get; set; }
        [JsonPropertyName("created_at")] public string? CreatedAt { get; set; }
    }

    public class DiscordEmoji
    {
        [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("roles")] public List<string> Roles { get; set; } = new();
        [JsonPropertyName("user")] public DiscordUser? User { get; set; }
        [JsonPropertyName("require_colons")] public bool RequireColons { get; set; }
        [JsonPropertyName("managed")] public bool Managed { get; set; }
        [JsonPropertyName("animated")] public bool Animated { get; set; }
    }
}
