namespace CordSharp.Core.Models;

public sealed record DiscordMediaItem(string Url);
public sealed record DiscordGalleryItem(DiscordMediaItem Media, string? Description = null, bool Spoiler = false);
public sealed record DiscordChoiceItem(string Label, string Value, string? Description = null, bool Default = false);

public sealed class DiscordTextDisplay : DiscordComponent
{
    public DiscordTextDisplay() => Type = 10;
    public required string Content { get; init; }
}

public sealed class DiscordSection : DiscordComponent
{
    public DiscordSection() => Type = 9;
    public required IReadOnlyList<DiscordTextDisplay> Components { get; init; }
    public required DiscordComponent Accessory { get; init; }
}

public sealed class DiscordThumbnail : DiscordComponent
{
    public DiscordThumbnail() => Type = 11;
    public required DiscordMediaItem Media { get; init; }
    public string? Description { get; init; }
    public bool Spoiler { get; init; }
}

public sealed class DiscordMediaGallery : DiscordComponent
{
    public DiscordMediaGallery() => Type = 12;
    public required IReadOnlyList<DiscordGalleryItem> Items { get; init; }
}

public sealed class DiscordFileDisplay : DiscordComponent
{
    public DiscordFileDisplay() => Type = 13;
    public required DiscordMediaItem File { get; init; }
    public bool Spoiler { get; init; }
}

public sealed class DiscordSeparator : DiscordComponent
{
    public DiscordSeparator() => Type = 14;
    public bool Divider { get; init; } = true;
    public int Spacing { get; init; } = 1;
}

public sealed class DiscordContainer : DiscordComponent
{
    public DiscordContainer() => Type = 17;
    public required IReadOnlyList<DiscordComponent> Components { get; init; }
    public int? AccentColor { get; init; }
    public bool Spoiler { get; init; }
}

public sealed class DiscordLabel : DiscordComponent
{
    public DiscordLabel() => Type = 18;
    public required string Label { get; init; }
    public string? Description { get; init; }
    public required DiscordComponent Component { get; init; }
}

public sealed class DiscordFileUpload : DiscordComponent
{
    public DiscordFileUpload() => Type = 19;
    public required string CustomId { get; init; }
    public int? MinValues { get; init; }
    public int? MaxValues { get; init; }
    public bool? Required { get; init; }
    public IReadOnlyList<string>? FileTypes { get; init; }
}

public sealed class DiscordRadioGroup : DiscordComponent
{
    public DiscordRadioGroup() => Type = 21;
    public required string CustomId { get; init; }
    public required IReadOnlyList<DiscordChoiceItem> Options { get; init; }
    public bool? Required { get; init; }
}

public sealed class DiscordCheckboxGroup : DiscordComponent
{
    public DiscordCheckboxGroup() => Type = 22;
    public required string CustomId { get; init; }
    public required IReadOnlyList<DiscordChoiceItem> Options { get; init; }
    public int? MinValues { get; init; }
    public int? MaxValues { get; init; }
    public bool? Required { get; init; }
}

public sealed class DiscordCheckbox : DiscordComponent
{
    public DiscordCheckbox() => Type = 23;
    public required string CustomId { get; init; }
    public bool? Default { get; init; }
}

public sealed class DiscordTextInput : DiscordComponent
{
    public DiscordTextInput() => Type = 4;
    public required string CustomId { get; init; }
    public int Style { get; init; } = 1;
    public string? Value { get; init; }
    public string? Placeholder { get; init; }
    public int? MinLength { get; init; }
    public int? MaxLength { get; init; }
    public bool? Required { get; init; }
}
