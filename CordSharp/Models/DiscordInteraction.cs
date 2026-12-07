using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    public class DiscordInteraction
    {
        [JsonPropertyName("id")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public ulong Id { get; set; }

        [JsonPropertyName("application_id")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public ulong ApplicationId { get; set; }

        [JsonPropertyName("type")]
        public int Type { get; set; }

        [JsonPropertyName("data")]
        public InteractionData? Data { get; set; }

        [JsonPropertyName("guild_id")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public ulong? GuildId { get; set; }

        [JsonPropertyName("app_permissions")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public ulong AppPermissions { get; set; }

        [JsonPropertyName("channel_id")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public ulong ChannelId { get; set; }

        [JsonPropertyName("message")]
        public DiscordMessage? Message { get; set; }

        // --- YENİ EKLENEN KISIMLAR (Kimin butona bastığını bulmak için) ---
        [JsonPropertyName("member")]
        public DiscordGuildMember? Member { get; set; }

        [JsonPropertyName("user")]
        public DiscordUser? User { get; set; }
        // ------------------------------------------------------------------

        [JsonPropertyName("token")]
        public string Token { get; set; } = string.Empty;
    }

    public class InteractionData
    {
        [JsonPropertyName("type")]
        public int CommandType { get; set; } = 1;

        [JsonPropertyName("target_id")]
        public string? TargetId { get; set; }

        [JsonPropertyName("resolved")]
        public JsonElement Resolved { get; set; }
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("options")]
        public List<InteractionOption>? Options { get; set; }

        [JsonPropertyName("custom_id")]
        public string? CustomId { get; set; }

        [JsonPropertyName("values")]
        public List<string>? Values { get; set; }

        [JsonPropertyName("component_type")]
        public int? ComponentType { get; set; }

        [JsonPropertyName("components")]
        public List<JsonElement>? Components { get; set; }

        public bool TryGetModalField(string customId, out JsonElement field)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(customId);
            if (Components != null)
                foreach (var component in Components)
                    if (Find(component, out field)) return true;
            field = default;
            return false;

            bool Find(JsonElement entry, out JsonElement result)
            {
                result = default;
                if (entry.ValueKind != JsonValueKind.Object) return false;
                if (entry.TryGetProperty("custom_id", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == customId)
                {
                    result = entry;
                    return true;
                }
                if (entry.TryGetProperty("component", out var child) && Find(child, out result)) return true;
                if (entry.TryGetProperty("components", out var children) && children.ValueKind == JsonValueKind.Array)
                    foreach (var item in children.EnumerateArray())
                        if (Find(item, out result)) return true;
                return false;
            }
        }
    }

    public class InteractionOption
    {
        [JsonPropertyName("focused")]
        public bool Focused { get; set; }

        [JsonPropertyName("type")]
        public int Type { get; set; }

        [JsonPropertyName("options")]
        public List<InteractionOption>? Options { get; set; }
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("value")]
        public JsonElement Value { get; set; }
    }
}
