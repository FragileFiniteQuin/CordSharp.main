using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    public class PermissionOverwrite
    {
        [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
        [JsonPropertyName("type")] public int Type { get; set; }
        [JsonPropertyName("allow")] public string Allow { get; set; } = "0";
        [JsonPropertyName("deny")] public string Deny { get; set; } = "0";
    }

    public class DiscordChannel
    {
        [JsonPropertyName("flags")] public int Flags { get; set; }
        [JsonIgnore] public bool IsObfuscated => (Flags & (1 << 17)) != 0;
        [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
        [JsonPropertyName("type")] public int Type { get; set; }
        [JsonPropertyName("guild_id")] public string? GuildId { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("topic")] public string? Topic { get; set; }
        [JsonPropertyName("position")] public int? Position { get; set; }
        [JsonPropertyName("parent_id")] public string? ParentId { get; set; }
        [JsonPropertyName("rate_limit_per_user")] public int? RateLimitPerUser { get; set; }
        [JsonPropertyName("bitrate")] public int? Bitrate { get; set; }
        [JsonPropertyName("user_limit")] public int? UserLimit { get; set; }
        [JsonPropertyName("permission_overwrites")] public List<PermissionOverwrite>? PermissionOverwrites { get; set; }
        [JsonPropertyName("rtc_region")] public string? RtcRegion { get; set; }
        [JsonPropertyName("video_quality_mode")] public int? VideoQualityMode { get; set; }
        [JsonPropertyName("default_auto_archive_duration")] public int? DefaultAutoArchiveDuration { get; set; }
    }

    public class DiscordThread
    {
        [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
        [JsonPropertyName("guild_id")] public string? GuildId { get; set; }
        [JsonPropertyName("parent_id")] public string? ParentId { get; set; }
        [JsonPropertyName("owner_id")] public string? OwnerId { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
        [JsonPropertyName("type")] public int Type { get; set; }
        [JsonPropertyName("message_count")] public int MessageCount { get; set; }
        [JsonPropertyName("member_count")] public int MemberCount { get; set; }
    }

    public class DiscordVoiceRegion
    {
        [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
        [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
        [JsonPropertyName("optimal")] public bool Optimal { get; set; }
        [JsonPropertyName("deprecated")] public bool Deprecated { get; set; }
        [JsonPropertyName("custom")] public bool Custom { get; set; }
    }
}
