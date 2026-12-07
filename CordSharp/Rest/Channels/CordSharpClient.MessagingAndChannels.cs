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
        public Task<DiscordChannel?> OpenDirectMessageAsync(ulong userId, CancellationToken cancellationToken = default) =>
            SendAndDeserializeAsync<DiscordChannel>(HttpMethod.Post, "users/@me/channels",
                new { recipient_id = userId.ToString() }, cancellationToken: cancellationToken);

        public Task<DiscordMessage?> GetMessageAsync(ulong channelId, ulong messageId, CancellationToken cancellationToken = default) =>
            SendAndDeserializeAsync<DiscordMessage>(HttpMethod.Get, $"channels/{channelId}/messages/{messageId}", cancellationToken: cancellationToken);

        public Task AddReactionAsync(ulong channelId, ulong messageId, string emoji, CancellationToken cancellationToken = default) =>
            ChangeOwnReactionAsync(HttpMethod.Put, channelId, messageId, emoji, cancellationToken);

        public Task RemoveOwnReactionAsync(ulong channelId, ulong messageId, string emoji, CancellationToken cancellationToken = default) =>
            ChangeOwnReactionAsync(HttpMethod.Delete, channelId, messageId, emoji, cancellationToken);

        private async Task ChangeOwnReactionAsync(HttpMethod method, ulong channelId, ulong messageId, string emoji, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(emoji);
            using var response = await SendAsync(method,
                $"channels/{channelId}/messages/{messageId}/reactions/{Uri.EscapeDataString(emoji)}/@me",
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        #region Messaging & Channels

        /// <summary>
        /// Dispatches a POST request to the channel messages endpoint,
        /// transmitting a plain-text message body to the specified channel.
        ///
        /// <para>
        /// This overload is the minimal-allocation fast path for text-only
        /// messages.  Consumers requiring embeds, attachments, or interactive
        /// components should use <see cref="SendMessageAsync(ulong,DiscordEmbed,CancellationToken)"/>
        /// or <see cref="SendComplexMessageAsync(ulong,DiscordMessageBuilder,CancellationToken)"/>
        /// respectively.
        /// </para>
        /// </summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="content">
        /// Plain-text message body.  Must be non-null and non-whitespace;
        /// Discord imposes a maximum length of 2 000 characters.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The materialised <see cref="DiscordMessage"/> as returned by the API.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="content"/> is <see langword="null"/>,
        /// empty, or consists exclusively of whitespace characters.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordMessage?> SendMessageAsync(
            ulong channelId,
            string content,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(content))
                throw new ArgumentException(
                    "Message content cannot be null, empty, or whitespace.", nameof(content));

            var payload = new { content };
            return await SendAndDeserializeAsync<DiscordMessage>(
                    HttpMethod.Post, $"channels/{channelId}/messages", payload,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the channel messages endpoint,
        /// transmitting a Discord embed object to the specified channel.
        ///
        /// <para>
        /// This overload exists to preserve backward compatibility with
        /// consumer code that passes a <see cref="DiscordEmbed"/> directly
        /// without a text caption.  It delegates to
        /// <see cref="SendEmbedAsync(ulong,DiscordEmbed,string?,CancellationToken)"/>.
        /// </para>
        /// </summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="embed">Embed object to transmit.  Must be non-null.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>A completed task; the return value of the API call is discarded.</returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="embed"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task SendMessageAsync(
            ulong channelId,
            DiscordEmbed embed,
            CancellationToken cancellationToken = default)
        {
            await SendEmbedAsync(channelId, embed, null, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the channel messages endpoint using a
        /// fully materialised <see cref="DiscordMessageBuilder"/> payload
        /// envelope, supporting rich message composition including embeds,
        /// interactive components, and file attachments.
        ///
        /// <para>
        /// When the builder's <c>Files</c> collection is non-empty, the
        /// operation is routed through a <see cref="MultipartFormDataContent"/>
        /// envelope in compliance with the Discord Attachments API structural
        /// schema boundary.  All <see cref="ByteArrayContent"/> parts are
        /// disposed after the response is consumed to prevent LOH pressure
        /// under burst media workloads.
        /// </para>
        ///
        /// <para>
        /// When no file attachments are present, the payload is dispatched as a
        /// standard <c>application/json</c> body through the unified transport
        /// matrix, benefiting from full rate-limit back-off and audit-log header
        /// injection.
        /// </para>
        /// </summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="builder">
        /// A fully configured <see cref="DiscordMessageBuilder"/> instance.
        /// Must be non-null.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// The materialised <see cref="DiscordMessage"/> as returned by the
        /// Discord API, or <see langword="null"/> on an empty response body.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="builder"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordMessage?> SendComplexMessageAsync(
            ulong channelId,
            DiscordMessageBuilder builder,
            CancellationToken cancellationToken = default)
        {
            return await SendBuiltMessageAsync(HttpMethod.Post, $"channels/{channelId}/messages", builder, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the channel messages endpoint,
        /// transmitting a rich embed payload optionally accompanied by a
        /// plain-text caption.
        ///
        /// <para>
        /// This method represents the primary embed dispatch path.  The embed
        /// is wrapped in a one-element array as required by the Discord API v10
        /// message schema; the optional <paramref name="content"/> field is
        /// included only when non-null, in compliance with the
        /// <c>WhenWritingNull</c> schema boundary contract.
        /// </para>
        /// </summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="embed">
        /// <see cref="DiscordEmbed"/> object to transmit.  Must be non-null.
        /// </param>
        /// <param name="content">
        /// Optional plain-text caption rendered above the embed in the Discord
        /// client.  Pass <see langword="null"/> to omit.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// The materialised <see cref="DiscordMessage"/> as returned by the
        /// Discord API, or <see langword="null"/> on an empty response body.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="embed"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordMessage?> SendEmbedAsync(
            ulong channelId,
            DiscordEmbed embed,
            string? content = null,
            CancellationToken cancellationToken = default)
        {
            if (embed is null)
                throw new ArgumentNullException(nameof(embed));

            var payload = new { content, embeds = new[] { embed } };
            return await SendAndDeserializeAsync<DiscordMessage>(
                    HttpMethod.Post, $"channels/{channelId}/messages", payload,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to the channel message endpoint,
        /// selectively mutating the content, embed, or suppression flags of a
        /// previously materialised message.
        ///
        /// <para>
        /// Only fields supplied with non-null values are included in the
        /// outbound payload.  The <c>WhenWritingNull</c> schema boundary
        /// contract ensures that omitted parameters do not overwrite existing
        /// message properties on the Discord side.
        /// </para>
        /// </summary>
        /// <param name="channelId">Snowflake ID of the channel containing the target message.</param>
        /// <param name="messageId">Snowflake ID of the message to mutate.</param>
        /// <param name="content">Replacement plain-text content, or <see langword="null"/> to leave unchanged.</param>
        /// <param name="embed">Replacement embed object, or <see langword="null"/> to leave unchanged.</param>
        /// <param name="flags">Replacement message-flag bitfield, or <see langword="null"/> to leave unchanged.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// The updated <see cref="DiscordMessage"/> reflecting the applied mutations.
        /// </returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordMessage?> EditMessageAsync(
            ulong channelId,
            ulong messageId,
            string? content = null,
            DiscordEmbed? embed = null,
            int? flags = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new
            {
                content,
                embeds = embed is not null ? new[] { embed } : null,
                flags
            };

            return await SendAndDeserializeAsync<DiscordMessage>(
                    HttpMethod.Patch,
                    $"channels/{channelId}/messages/{messageId}",
                    payload,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to the channel message endpoint,
        /// permanently removing the specified message from the Discord
        /// message history.
        /// </summary>
        /// <param name="channelId">Snowflake ID of the channel containing the target message.</param>
        /// <param name="messageId">Snowflake ID of the message to delete.</param>
        /// <param name="reason">
        /// Optional human-readable string recorded in the guild audit log.
        /// Silently ignored when <see langword="null"/> or whitespace.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task DeleteMessageAsync(
            ulong channelId,
            ulong messageId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete,
                    $"channels/{channelId}/messages/{messageId}",
                    null,
                    reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the bulk-delete endpoint, atomically
        /// removing between 2 and 100 messages from the target channel in a
        /// single API round-trip.
        ///
        /// <para>
        /// Discord imposes a structural constraint that target messages must
        /// not predate the current timestamp by more than 14 days.
        /// </para>
        /// </summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="messageIds">
        /// Collection of message Snowflake IDs to delete.
        /// Must contain between 2 and 100 elements.
        /// </param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when fewer than 2 or more than 100 IDs are supplied.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task BulkDeleteMessagesAsync(
            ulong channelId,
            IEnumerable<ulong>? messageIds,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var ids = messageIds?.ToList() ?? new List<ulong>();

            if (ids.Count is < 2 or > 100)
                throw new ArgumentOutOfRangeException(
                    nameof(messageIds),
                    "Between 2 and 100 message Snowflake IDs must be provided.");

            var payload = new { messages = ids.Select(id => id.ToString()).ToArray() };

            using var response = await SendAsync(
                    HttpMethod.Post,
                    $"channels/{channelId}/messages/bulk-delete",
                    payload,
                    reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a GET request to the channel messages endpoint,
        /// retrieving a single paginated slice of message history filtered by
        /// optional positional Snowflake anchors.
        ///
        /// <para>
        /// For automatic cursor-driven enumeration of all messages up to a
        /// caller-defined maximum, use
        /// <see cref="GetChannelMessagesStreamAsync"/> instead.
        /// </para>
        /// </summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="limit">Number of messages to retrieve (1–100). Defaults to 50.</param>
        /// <param name="before">Restricts results to messages before this Snowflake ID.</param>
        /// <param name="after">Restricts results to messages after this Snowflake ID.</param>
        /// <param name="around">Retrieves messages centred on this Snowflake ID.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// An ordered list of <see cref="DiscordMessage"/> objects, or
        /// <see langword="null"/> on an empty response body.
        /// </returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<DiscordMessage>?> GetChannelMessagesAsync(
            ulong channelId,
            int limit = 50,
            ulong? before = null,
            ulong? after = null,
            ulong? around = null,
            CancellationToken cancellationToken = default)
        {
            if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));
            if (before.HasValue && after.HasValue || around.HasValue && (before.HasValue || after.HasValue))
                throw new ArgumentException("Select at most one of before, after and around.");
            var query = new List<string> { $"limit={limit}" };
            if (before.HasValue) query.Add($"before={before.Value}");
            if (after.HasValue) query.Add($"after={after.Value}");
            if (around.HasValue) query.Add($"around={around.Value}");

            return await SendAndDeserializeAsync<List<DiscordMessage>>(
                    HttpMethod.Get,
                    $"channels/{channelId}/messages?{string.Join("&", query)}",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Returns a reactive async stream of <see cref="DiscordMessage"/>
        /// objects from the target channel, automatically advancing the
        /// <c>before</c> cursor on each page until <paramref name="maxMessages"/>
        /// have been yielded or the channel's history is exhausted.
        ///
        /// <para>
        /// Pagination is handled transparently behind the stream; consumers
        /// iterate with <c>await foreach</c> and receive a continuous sequence
        /// without managing cursors themselves.
        /// </para>
        ///
        /// <para>
        /// The <paramref name="pageSize"/> parameter controls how many messages
        /// are fetched per API round-trip (1–100).  Larger page sizes reduce
        /// the number of API requests required for deep history traversal.
        /// </para>
        /// </summary>
        /// <param name="channelId">Target channel Snowflake ID.</param>
        /// <param name="maxMessages">
        /// Maximum total number of messages to yield across all pages.
        /// Pass <see cref="int.MaxValue"/> to enumerate the full channel history.
        /// </param>
        /// <param name="before">
        /// Optional starting cursor; only messages with Snowflake IDs less than
        /// this value are returned.  Defaults to the most recent message.
        /// </param>
        /// <param name="pageSize">
        /// Number of messages to fetch per API request (1–100). Defaults to 100.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// An <see cref="IAsyncEnumerable{T}"/> of <see cref="DiscordMessage"/>
        /// objects ordered from newest to oldest.
        /// </returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async IAsyncEnumerable<DiscordMessage> GetChannelMessagesStreamAsync(
            ulong channelId,
            int maxMessages = int.MaxValue,
            ulong? before = null,
            int pageSize = 100,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            pageSize = Math.Clamp(pageSize, 1, 100);
            int yielded = 0;
            ulong? cursor = before;

            while (yielded < maxMessages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int fetchCount = Math.Min(pageSize, maxMessages - yielded);
                List<DiscordMessage>? page = await GetChannelMessagesAsync(
                    channelId,
                    limit: fetchCount,
                    before: cursor,
                    cancellationToken: cancellationToken).ConfigureAwait(false);

                if (page is null || page.Count == 0)
                    yield break;

                foreach (DiscordMessage msg in page)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (yielded >= maxMessages)
                        yield break;

                    yield return msg;
                    yielded++;
                }

                // Advance the cursor to the smallest Snowflake ID seen in this
                // page to retrieve older messages on the next iteration.
                ulong next = page.Min(m => m.Id);
                if (next == 0 || cursor.HasValue && next >= cursor.Value) throw new InvalidDataException("Message cursor did not advance.");
                cursor = next;

                // If we received fewer messages than requested, we have reached
                // the beginning of the channel history.
                if (page.Count < fetchCount)
                    yield break;
            }
        }

        /// <summary>
        /// Dispatches a PUT request to the channel pins endpoint, promoting
        /// the specified message to the channel's pinned-messages collection.
        /// </summary>
        /// <param name="channelId">Snowflake ID of the channel containing the target message.</param>
        /// <param name="messageId">Snowflake ID of the message to pin.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task PinMessageAsync(
            ulong channelId,
            ulong messageId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Put,
                    $"channels/{channelId}/messages/pins/{messageId}",
                    null,
                    reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to the channel pins endpoint, removing
        /// the specified message from the channel's pinned-messages collection.
        /// The message itself is not deleted.
        /// </summary>
        /// <param name="channelId">Snowflake ID of the channel containing the target message.</param>
        /// <param name="messageId">Snowflake ID of the message to unpin.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task UnpinMessageAsync(
            ulong channelId,
            ulong messageId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete,
                    $"channels/{channelId}/messages/pins/{messageId}",
                    null,
                    reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the guild channels endpoint, creating
        /// a new channel within the specified guild and returning the
        /// materialised channel model.
        ///
        /// <para>
        /// Voice-specific parameters (<paramref name="userLimit"/>,
        /// <paramref name="bitrate"/>) are silently ignored by the Discord API
        /// when applied to non-voice channel types.
        /// </para>
        /// </summary>
        /// <param name="guildId">Target guild Snowflake ID.</param>
        /// <param name="name">Channel display name.</param>
        /// <param name="type">Discord channel-type integer.</param>
        /// <param name="position">Optional zero-based sort position.</param>
        /// <param name="userLimit">Optional concurrent-user cap for voice channels.</param>
        /// <param name="bitrate">Optional audio bitrate for voice channels.</param>
        /// <param name="parentId">Optional Snowflake ID of the parent category.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The newly created <see cref="DiscordChannel"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordChannel?> CreateChannelAsync(
            ulong guildId,
            string name,
            int type,
            int? position = null,
            int? userLimit = null,
            int? bitrate = null,
            ulong? parentId = null,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new
            {
                name,
                type,
                position,
                user_limit = userLimit,
                bitrate,
                parent_id = parentId
            };

            return await SendAndDeserializeAsync<DiscordChannel>(
                    HttpMethod.Post, $"guilds/{guildId}/channels", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to the channel endpoint, selectively
        /// mutating the specified channel's structural properties.
        /// </summary>
        /// <param name="channelId">Snowflake ID of the channel to modify.</param>
        /// <param name="name">Optional new display name.</param>
        /// <param name="topic">Optional new topic text.</param>
        /// <param name="rateLimitPerUser">Optional slowmode interval in seconds.</param>
        /// <param name="parentId">Optional new parent category Snowflake ID.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The updated <see cref="DiscordChannel"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordChannel?> ModifyChannelAsync(
            ulong channelId,
            string? name = null,
            string? topic = null,
            int? rateLimitPerUser = null,
            ulong? parentId = null,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new
            {
                name,
                topic,
                rate_limit_per_user = rateLimitPerUser,
                parent_id = parentId
            };

            return await SendAndDeserializeAsync<DiscordChannel>(
                    HttpMethod.Patch, $"channels/{channelId}", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to the channel endpoint, permanently
        /// removing the specified channel or category from the guild.
        /// </summary>
        /// <param name="channelId">Snowflake ID of the channel to delete.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task DeleteChannelAsync(
            ulong channelId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete, $"channels/{channelId}", null, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the channel invites endpoint,
        /// generating a new invite link with the given expiry and usage
        /// constraints.
        /// </summary>
        /// <param name="channelId">Snowflake ID of the channel.</param>
        /// <param name="maxAgeSeconds">Invite validity duration in seconds. 0 = non-expiring.</param>
        /// <param name="maxUses">Maximum redemptions. 0 = unlimited.</param>
        /// <param name="temporary">When true, grants only temporary membership.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The materialised <see cref="DiscordInvite"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordInvite?> CreateChannelInviteAsync(
            ulong channelId,
            int maxAgeSeconds = 86400,
            int maxUses = 0,
            bool temporary = false,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new { max_age = maxAgeSeconds, max_uses = maxUses, temporary };
            return await SendAndDeserializeAsync<DiscordInvite>(
                    HttpMethod.Post, $"channels/{channelId}/invites", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion
    }
}
