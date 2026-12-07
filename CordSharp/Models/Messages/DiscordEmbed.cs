using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    public class EmbedField
    {
        [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
        [JsonPropertyName("value")] public string Value { get; set; } = string.Empty;
        [JsonPropertyName("inline")] public bool Inline { get; set; }
    }

    public class EmbedFooter
    {
        [JsonPropertyName("text")] public string Text { get; set; } = string.Empty;
        [JsonPropertyName("icon_url")] public string? IconUrl { get; set; }
    }

    public class EmbedImage
    {
        [JsonPropertyName("flags")] public DiscordEmbedMediaFlags? Flags { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
    }

    public class EmbedThumbnail
    {
        [JsonPropertyName("flags")] public DiscordEmbedMediaFlags? Flags { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
    }

    public class EmbedAuthor
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("icon_url")] public string? IconUrl { get; set; }
    }

    public class DiscordEmbed
    {
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("audio")] public EmbedAudio? Audio { get; set; }
        [JsonPropertyName("flags")] public DiscordMediaFlags? Flags { get; set; }
        [JsonPropertyName("title")] public string? Title { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("color")] public int? Color { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("timestamp")] public string? Timestamp { get; set; }
        [JsonPropertyName("fields")] public List<EmbedField> Fields { get; set; } = new();
        [JsonPropertyName("image")] public EmbedImage? Image { get; set; }
        [JsonPropertyName("thumbnail")] public EmbedThumbnail? Thumbnail { get; set; }
        [JsonPropertyName("footer")] public EmbedFooter? Footer { get; set; }
        [JsonPropertyName("author")] public EmbedAuthor? Author { get; set; }
    }
}
