using System.Text.Json.Serialization;

namespace CordSharp.Core.Models;

[Flags]
public enum DiscordMediaFlags
{
    None = 0,
    ContainsExplicitContent = 1 << 4,
    ContainsGoreContent = 1 << 6,
    ContainsSelfHarmContent = 1 << 7
}

[Flags]
public enum DiscordEmbedMediaFlags { None = 0, IsAnimated = 1 << 5 }

public class EmbedAudio
{
    [JsonPropertyName("url")] public string? Url { get; set; }
    [JsonPropertyName("proxy_url")] public string? ProxyUrl { get; set; }
    [JsonPropertyName("content_type")] public string? ContentType { get; set; }
    [JsonPropertyName("description")] public string? Description { get; set; }
}
