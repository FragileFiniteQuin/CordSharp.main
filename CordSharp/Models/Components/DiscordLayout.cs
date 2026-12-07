namespace CordSharp.Core.Models;

internal static class DiscordLayout
{
    internal static void Validate(IReadOnlyList<DiscordComponent> layout)
    {
        if (layout.Count == 0) throw new ArgumentException("A layout requires at least one component.");
        var ids = new HashSet<int>();
        int count = 0;
        foreach (var item in layout) Visit(item, 0);

        void Visit(DiscordComponent item, int parent)
        {
            if (++count > 40) throw new ArgumentException("A layout supports up to 40 components including children.");
            if (item?.Id is > 0 and int id && !ids.Add(id)) throw new ArgumentException($"Duplicate component ID {id}.");
            switch (item)
            {
                case DiscordContainer container when parent == 0 && container.Components is { Count: > 0 }:
                    foreach (var child in container.Components) Visit(child, 17);
                    break;
                case DiscordSection section when parent is 0 or 17 && section.Components is { Count: >= 1 and <= 3 }:
                    foreach (var child in section.Components) Visit(child, 9);
                    if (section.Accessory is not (DiscordThumbnail or DiscordButton)) throw new ArgumentException("Invalid section accessory.");
                    Visit(section.Accessory, 9);
                    break;
                case DiscordActionRow row when parent is 0 or 17 && row.Components.Count is >= 1 and <= 5:
                    if (row.Components.Count > 1 && row.Components.Any(c => c is not DiscordButton))
                        throw new ArgumentException("Select menus require a separate row.");
                    foreach (var child in row.Components) Visit(child, 1);
                    break;
                case DiscordTextDisplay text when parent is 0 or 9 or 17 && text.Content is {Length: >= 1 and <= 4000}:
                case DiscordThumbnail when parent == 9:
                case DiscordButton when parent is 1 or 9:
                case DiscordSelectMenu when parent == 1:
                case DiscordMediaGallery { Items.Count: >= 1 and <= 10 } when parent is 0 or 17:
                case DiscordSeparator { Spacing: 1 or 2 } when parent is 0 or 17:
                case DiscordFileDisplay file when parent is 0 or 17 && file.File.Url.StartsWith("attachment://", StringComparison.Ordinal):
                    break;
                default:
                    throw new ArgumentException($"Invalid component or placement: {item?.GetType().Name}.");
            }
        }
    }
}
