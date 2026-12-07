using System.Text.Json.Serialization;

namespace CordSharp.Core.Models;

public sealed class DiscordAttachment
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("filename")] public string FileName { get; set; } = string.Empty;
    [JsonPropertyName("content_type")] public string? ContentType { get; set; }
    [JsonPropertyName("flags")] public DiscordMediaFlags Flags { get; set; }
    [JsonPropertyName("duration_secs")] public double? DurationSeconds { get; set; }
    [JsonPropertyName("waveform")] public string? Waveform { get; set; }
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("url")] public string Url { get; set; } = string.Empty;
    [JsonPropertyName("proxy_url")] public string? ProxyUrl { get; set; }
}
