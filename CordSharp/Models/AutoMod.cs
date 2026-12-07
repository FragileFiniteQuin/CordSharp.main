using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    public class AutoModRule
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("guild_id")]
        public string GuildId { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("creator_id")]
        public string CreatorId { get; set; } = string.Empty;

        [JsonPropertyName("event_type")]
        public int EventType { get; set; } = 1; // 1 = Message Send

        [JsonPropertyName("trigger_type")]
        public int TriggerType { get; set; } // 1: Keyword, 3: Spam, 4: Keyword Preset, 5: Mention Spam, 6: Member Profile

        [JsonPropertyName("trigger_metadata")]
        public AutoModTriggerMetadata? TriggerMetadata { get; set; }

        [JsonPropertyName("actions")]
        public List<AutoModAction> Actions { get; set; } = new();

        [JsonPropertyName("enabled")]
        public bool Enabled { get; set; }

        [JsonPropertyName("exempt_roles")]
        public List<string> ExemptRoles { get; set; } = new();

        [JsonPropertyName("exempt_channels")]
        public List<string> ExemptChannels { get; set; } = new();
    }

    public class AutoModTriggerMetadata
    {
        [JsonPropertyName("keyword_filter")]
        public List<string>? KeywordFilter { get; set; }

        [JsonPropertyName("regex_patterns")]
        public List<string>? RegexPatterns { get; set; }

        [JsonPropertyName("presets")]
        public List<int>? Presets { get; set; }

        [JsonPropertyName("allow_list")]
        public List<string>? AllowList { get; set; }
        
        [JsonPropertyName("mention_total_limit")]
        public int? MentionTotalLimit { get; set; }
    }

    public class AutoModAction
    {
        [JsonPropertyName("type")]
        public int Type { get; set; } // 1: Block Message, 2: Send Alert Message, 3: Timeout User

        [JsonPropertyName("metadata")]
        public AutoModActionMetadata? Metadata { get; set; }
    }

    public class AutoModActionMetadata
    {
        [JsonPropertyName("channel_id")]
        public string? ChannelId { get; set; }

        [JsonPropertyName("duration_seconds")]
        public int? DurationSeconds { get; set; }
        
        [JsonPropertyName("custom_message")]
        public string? CustomMessage { get; set; }
    }
}
