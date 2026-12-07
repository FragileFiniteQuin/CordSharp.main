using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using CordSharp.Core.Models;

namespace CordSharp.Core
{
    public sealed partial class CordSharpClient
    {
        #region Custom Emoji Management

        /// <summary>
        /// Dispatches a GET request to list all custom emojis for a guild.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>A list of <see cref="DiscordEmoji"/> objects.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<DiscordEmoji>?> ListGuildEmojisAsync(
            ulong guildId,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<List<DiscordEmoji>>(
                    HttpMethod.Get, $"guilds/{guildId}/emojis",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a GET request to retrieve a single custom emoji by ID.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="emojiId">Snowflake ID of the emoji to retrieve.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The <see cref="DiscordEmoji"/> model.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordEmoji?> GetGuildEmojiAsync(
            ulong guildId,
            ulong emojiId,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<DiscordEmoji>(
                    HttpMethod.Get, $"guilds/{guildId}/emojis/{emojiId}",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to register a new custom emoji from a
        /// base64-encoded image Data URI.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="name">Emoji name (alphanumeric and underscores only).</param>
        /// <param name="base64ImageData">Fully formed Data URI string.</param>
        /// <param name="roleIds">Optional role IDs restricting usage.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The newly created <see cref="DiscordEmoji"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordEmoji?> CreateGuildEmojiAsync(
            ulong guildId,
            string name,
            string base64ImageData,
            List<ulong>? roleIds = null,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new
            {
                name,
                image = base64ImageData,
                roles = roleIds?.Select(r => r.ToString()).ToArray() ?? Array.Empty<string>()
            };

            return await SendAndDeserializeAsync<DiscordEmoji>(
                    HttpMethod.Post, $"guilds/{guildId}/emojis", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to mutate a custom emoji's name or role restrictions.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="emojiId">Snowflake ID of the emoji to modify.</param>
        /// <param name="name">Optional new emoji name.</param>
        /// <param name="roleIds">Optional replacement list of permitted role IDs.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The updated <see cref="DiscordEmoji"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordEmoji?> ModifyGuildEmojiAsync(
            ulong guildId,
            ulong emojiId,
            string? name = null,
            List<ulong>? roleIds = null,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new
            {
                name,
                roles = roleIds?.Select(r => r.ToString()).ToArray()
            };

            return await SendAndDeserializeAsync<DiscordEmoji>(
                    HttpMethod.Patch, $"guilds/{guildId}/emojis/{emojiId}", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to permanently deregister a custom emoji.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="emojiId">Snowflake ID of the emoji to delete.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task DeleteGuildEmojiAsync(
            ulong guildId,
            ulong emojiId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete, $"guilds/{guildId}/emojis/{emojiId}", null, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion
    }
}
