using System;
using System.Threading;
using System.Threading.Tasks;
using CordSharp.Core.Models;

namespace CordSharp.Core.Extensions
{
    public static class FluentExtensions
    {
        // DiscordChannel extensions
        public static Task<DiscordMessage?> SendMessageAsync(this DiscordChannel channel, CordSharpClient client, string content, CancellationToken cancellationToken = default)
        {
            if (ulong.TryParse(channel.Id, out ulong channelId))
            {
                return client.SendMessageAsync(channelId, content, cancellationToken);
            }
            throw new InvalidOperationException("Invalid Channel Id format.");
        }

        public static Task<DiscordMessage?> SendMessageAsync(this DiscordChannel channel, CordSharpClient client, DiscordEmbed embed, CancellationToken cancellationToken = default)
        {
            if (ulong.TryParse(channel.Id, out ulong channelId))
            {
                return client.SendEmbedAsync(channelId, embed, null, cancellationToken);
            }
            throw new InvalidOperationException("Invalid Channel Id format.");
        }

        public static Task<DiscordMessage?> SendMessageAsync(this DiscordChannel channel, CordSharpClient client, DiscordMessageBuilder builder, CancellationToken cancellationToken = default)
        {
            if (ulong.TryParse(channel.Id, out ulong channelId))
            {
                return client.SendComplexMessageAsync(channelId, builder, cancellationToken);
            }
            throw new InvalidOperationException("Invalid Channel Id format.");
        }
        
        public static Task DeleteAsync(this DiscordChannel channel, CordSharpClient client, string? reason = null, CancellationToken cancellationToken = default)
        {
            if (ulong.TryParse(channel.Id, out ulong channelId))
            {
                return client.DeleteChannelAsync(channelId, reason, cancellationToken);
            }
            throw new InvalidOperationException("Invalid Channel Id format.");
        }

        // DiscordMessage extensions
        public static Task DeleteAsync(this DiscordMessage message, CordSharpClient client, string? reason = null, CancellationToken cancellationToken = default)
        {
            return client.DeleteMessageAsync(message.ChannelId, message.Id, reason, cancellationToken);
        }

        public static Task PinAsync(this DiscordMessage message, CordSharpClient client, string? reason = null, CancellationToken cancellationToken = default)
        {
            return client.PinMessageAsync(message.ChannelId, message.Id, reason, cancellationToken);
        }

        // DiscordUser extensions
        public static Task BanAsync(this DiscordUser user, CordSharpClient client, ulong guildId, string? reason = null, CancellationToken cancellationToken = default)
        {
            return client.BanUserAsync(guildId, user.Id, reason, cancellationToken);
        }

        public static Task KickAsync(this DiscordUser user, CordSharpClient client, ulong guildId, string? reason = null, CancellationToken cancellationToken = default)
        {
            return client.KickUserAsync(guildId, user.Id, reason, cancellationToken);
        }

        // DiscordGuild extensions
        public static Task<DiscordChannel?> CreateChannelAsync(this DiscordGuild guild, CordSharpClient client, string name, int type = 0, CancellationToken cancellationToken = default)
        {
            if (ulong.TryParse(guild.Id, out ulong guildId))
            {
                return client.CreateChannelAsync(guildId, name, type, null, null, null, null, null, cancellationToken);
            }
            throw new InvalidOperationException("Invalid Guild Id format.");
        }
    }
}
