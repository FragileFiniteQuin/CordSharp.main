// =============================================================================
//  DiscordEmbedBuilder.cs — Enterprise Fluent Builder for Rich Embed Cards
//  Target Runtime  : .NET 8 / .NET 9
//  Namespace       : CordSharp.Core.Models
//  Author          : CordSharp Architecture Team
// =============================================================================

using System;

namespace CordSharp.Core.Models
{
    /// <summary>
    /// Provides a high-performance fluent abstraction layer for compiling compliant DiscordEmbed instances.
    /// </summary>
    public class DiscordEmbedBuilder
    {
        private readonly DiscordEmbed _embed = new();

        public DiscordEmbedBuilder WithTitle(string title)
        {
            _embed.Title = title;
            return this;
        }

        public DiscordEmbedBuilder WithDescription(string description)
        {
            _embed.Description = description;
            return this;
        }

        public DiscordEmbedBuilder WithColor(int color)
        {
            _embed.Color = color;
            return this;
        }

        public DiscordEmbedBuilder WithUrl(string url)
        {
            _embed.Url = url;
            return this;
        }

        public DiscordEmbedBuilder WithTimestamp(DateTimeOffset timestamp)
        {
            _embed.Timestamp = timestamp.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
            return this;
        }

        public DiscordEmbed Build() => _embed;
    }
}