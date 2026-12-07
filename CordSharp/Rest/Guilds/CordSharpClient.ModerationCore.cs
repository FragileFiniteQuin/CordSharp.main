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
        #region Moderation Core

        /// <summary>
        /// Dispatches a PUT request to the guild bans endpoint, placing a
        /// permanent ban on the specified user.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the user to ban.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task BanUserAsync(
            ulong guildId,
            ulong userId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Put, $"guilds/{guildId}/bans/{userId}", null, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to the guild bans endpoint, lifting
        /// an existing ban for the specified user.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the user to unban.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task UnbanUserAsync(
            ulong guildId,
            ulong userId,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete, $"guilds/{guildId}/bans/{userId}",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to the guild members endpoint,
        /// forcibly removing the specified user from the guild.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the user to remove.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task KickUserAsync(
            ulong guildId,
            ulong userId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete, $"guilds/{guildId}/members/{userId}", null, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to the guild member endpoint, applying a
        /// communication timeout to the specified member for the given duration.
        ///
        /// <para>
        /// Discord enforces a maximum timeout duration of 40 320 minutes (28 days).
        /// </para>
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the member to time out.</param>
        /// <param name="durationInMinutes">Duration in minutes.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task MuteUserAsync(
            ulong guildId,
            ulong userId,
            int durationInMinutes,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            if (durationInMinutes is <= 0 or > 40320)
                throw new ArgumentOutOfRangeException(nameof(durationInMinutes));

            string timeoutUntil = DateTime.UtcNow
                .AddMinutes(durationInMinutes)
                .ToString("yyyy-MM-ddTHH:mm:ss.fffZ");

            var payload = new { communication_disabled_until = timeoutUntil };
            using var response = await SendAsync(
                    HttpMethod.Patch, $"guilds/{guildId}/members/{userId}", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to the guild member endpoint with a
        /// null <c>communication_disabled_until</c> value, immediately clearing
        /// any active communication timeout.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the member to unmute.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task UnmuteUserAsync(
            ulong guildId,
            ulong userId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new Dictionary<string, object?> { ["communication_disabled_until"] = null };
            using var response = await SendAsync(
                    HttpMethod.Patch, $"guilds/{guildId}/members/{userId}", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PUT request to the guild bans endpoint with a
        /// <c>delete_message_seconds</c> field, atomically banning the
        /// specified user and purging a configurable window of their recent
        /// message history.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the user to ban.</param>
        /// <param name="deleteMessageDays">Days of history to purge (0–7).</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="deleteMessageDays"/> falls outside [0, 7].
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task BanUserWithDaysAsync(
            ulong guildId,
            ulong userId,
            int deleteMessageDays,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            if (deleteMessageDays is < 0 or > 7)
                throw new ArgumentOutOfRangeException(
                    nameof(deleteMessageDays),
                    "Message-deletion window must be between 0 and 7 days inclusive.");

            var payload = new { delete_message_seconds = deleteMessageDays * 86_400 };
            using var response = await SendAsync(
                    HttpMethod.Put, $"guilds/{guildId}/bans/{userId}", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a GET request to the guild bans endpoint and returns
        /// the full set of active ban records.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>A list of <see cref="DiscordBan"/> records.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<DiscordBan>?> GetGuildBansAsync(
            ulong guildId,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<List<DiscordBan>>(
                    HttpMethod.Get, $"guilds/{guildId}/bans",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a GET request to the guild bans endpoint for a specific
        /// user, returning the ban record when one exists.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the user to query.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The <see cref="DiscordBan"/> record, or <see langword="null"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordBan?> GetGuildBanAsync(
            ulong guildId,
            ulong userId,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<DiscordBan>(
                    HttpMethod.Get, $"guilds/{guildId}/bans/{userId}",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion
    }
}
