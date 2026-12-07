using System.Collections.Generic;

namespace CordSharp.Core.Models
{
    /// <summary>
    /// Fluent architectural pipeline designed for crafting rich messages containing content, embeds, 
    /// interactive components, and binary file attachments.
    /// </summary>
    public class DiscordMessageBuilder
    {
        public string? Content { get; private set; }
        public List<DiscordEmbed> Embeds { get; } = new();
        public List<DiscordActionRow> Components { get; } = new();
        public Dictionary<string, byte[]> Files { get; } = new();
        public DiscordAllowedMentions? AllowedMentions { get; private set; }
        public DiscordMessageBuilder WithAllowedMentions(DiscordAllowedMentions mentions)
        {
            AllowedMentions = mentions ?? throw new ArgumentNullException(nameof(mentions));
            return this;
        }

        public DiscordPoll? Poll { get; private set; }

        public DiscordMessageBuilder WithContent(string content)
        {
            Content = content;
            return this;
        }

        public DiscordMessageBuilder AddEmbed(DiscordEmbed embed)
        {
            Embeds.Add(embed);
            return this;
        }

        public DiscordMessageBuilder AddActionRow(DiscordActionRow row)
        {
            Components.Add(row);
            return this;
        }

        public DiscordMessageBuilder AddFile(string fileName, byte[] data)
        {
            Files[fileName] = data;
            return this;
        }

        public DiscordMessageBuilder WithPoll(DiscordPoll poll)
        {
            Poll = poll;
            return this;
        }

        private DiscordComponent[]? _layout;
        public DiscordMessageBuilder WithLayout(params DiscordComponent[] components)
        {
            ArgumentNullException.ThrowIfNull(components);
            _layout = components.ToArray();
            return this;
        }

        public object BuildPayload() => BuildPayload(0);

        internal object BuildPayload(int flags)
        {
            if (_layout != null)
            {
                if (Content != null || Embeds.Count > 0 || Poll != null || Components.Count > 0)
                    throw new InvalidOperationException("Put text and action rows inside the V2 layout. Embeds and polls require legacy messages.");
                DiscordLayout.Validate(_layout);
                return new { flags = flags | (1 << 15), components = _layout, allowed_mentions = AllowedMentions };
            }
            if (Content?.Length > 2000) throw new ArgumentException("Message content exceeds 2000 characters.");
            if (Embeds.Count > 10) throw new ArgumentException("A message supports up to 10 embeds.");
            if (Components.Count > 5) throw new ArgumentException("A message supports up to five action rows.");
            foreach (var row in Components)
            {
                if (row.Components.Count is < 1 or > 5) throw new ArgumentException("An action row requires one to five components.");
                if (row.Components.Any(item => item is DiscordSelectMenu) && row.Components.Count != 1)
                    throw new ArgumentException("A select menu requires its own action row.");
            }
            return new
            {
                flags = flags == 0 ? (int?)null : flags,
                content = Content,
                embeds = Embeds.Count > 0 ? Embeds : null,
                components = Components.Count > 0 ? Components : null,
                allowed_mentions = AllowedMentions,
                poll = Poll?.ToCreatePayload()
            };
        }
    }
}
