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
        #region Threading

        /// <summary>
        /// Dispatches a POST request to start a new thread from an existing
        /// channel, optionally anchoring it to a specific message.
        ///
        /// <para>
        /// When <paramref name="messageId"/> is supplied, a
        /// <c>POST channels/{channelId}/messages/{messageId}/threads</c>
        /// request is dispatched, creating a thread attached to that message.
        /// When omitted, a channel-level thread is created via
        /// <c>POST channels/{channelId}/threads</c>.
        /// </para>
        /// </summary>
        /// <param name="channelId">Snowflake ID of the parent channel.</param>
        /// <param name="name">Display name of the new thread (1–100 characters).</param>
        /// <param name="autoArchiveDuration">
        /// Duration in minutes after which the thread auto-archives when
        /// inactive.  Supported values: 60, 1440, 4320, 10080.
        /// </param>
        /// <param name="messageId">
        /// Optional Snowflake ID of the message to attach the thread to.
        /// Omit to create a standalone thread.
        /// </param>
        /// <param name="type">
        /// Thread type integer.  Defaults to 11 (PUBLIC_THREAD).
        /// Pass 12 for PRIVATE_THREAD.
        /// </param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// The newly created <see cref="DiscordChannel"/> representing the
        /// thread, or <see langword="null"/> on an empty response body.
        /// </returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordChannel?> StartThreadAsync(
            ulong channelId,
            string name,
            int autoArchiveDuration = 1440,
            ulong? messageId = null,
            int type = 11,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            string endpoint = messageId.HasValue
                ? $"channels/{channelId}/messages/{messageId.Value}/threads"
                : $"channels/{channelId}/threads";

            var payload = new
            {
                name,
                auto_archive_duration = autoArchiveDuration,
                type
            };

            return await SendAndDeserializeAsync<DiscordChannel>(
                    HttpMethod.Post, endpoint, payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PUT request to the thread members endpoint, adding the
        /// current bot user to the specified thread.
        ///
        /// <para>
        /// The bot must have <c>VIEW_CHANNEL</c> permission in the parent
        /// channel and the thread must not be archived.
        /// </para>
        /// </summary>
        /// <param name="threadId">Snowflake ID of the thread to join.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task JoinThreadAsync(
            ulong threadId,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Put,
                    $"channels/{threadId}/thread-members/@me",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to the thread members endpoint, removing
        /// the current bot user from the specified thread.
        /// </summary>
        /// <param name="threadId">Snowflake ID of the thread to leave.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task LeaveThreadAsync(
            ulong threadId,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete,
                    $"channels/{threadId}/thread-members/@me",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion
    }
}
