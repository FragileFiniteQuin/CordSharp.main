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
        #region Guild Members

        /// <summary>
        /// Dispatches a GET request to the guild member endpoint.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the target member.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The <see cref="DiscordGuildMember"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordGuildMember?> GetGuildMemberAsync(
            ulong guildId,
            ulong userId,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<DiscordGuildMember>(
                    HttpMethod.Get, $"guilds/{guildId}/members/{userId}",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a GET request to the guild members list endpoint.
        ///
        /// <para>
        /// For automatic cursor-driven enumeration of all members, use
        /// <see cref="GetGuildMembersStreamAsync"/> instead.
        /// </para>
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="limit">Maximum members per page (1–1000). Defaults to 100.</param>
        /// <param name="after">Cursor Snowflake ID for forward pagination.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>A list of <see cref="DiscordGuildMember"/> objects.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<DiscordGuildMember>?> ListGuildMembersAsync(
            ulong guildId,
            int limit = 100,
            ulong? after = null,
            CancellationToken cancellationToken = default)
        {
            if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
            string endpoint = $"guilds/{guildId}/members?limit={limit}";
            if (after.HasValue) endpoint += $"&after={after.Value}";

            return await SendAndDeserializeAsync<List<DiscordGuildMember>>(
                    HttpMethod.Get, endpoint,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Returns a reactive async stream of <see cref="DiscordGuildMember"/>
        /// objects, automatically advancing the <c>after</c> cursor on each
        /// page until <paramref name="maxMembers"/> have been yielded or the
        /// full roster has been enumerated.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="maxMembers">Maximum total members to yield.</param>
        /// <param name="pageSize">Members per page (1–1000). Defaults to 1000.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>An <see cref="IAsyncEnumerable{T}"/> of <see cref="DiscordGuildMember"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async IAsyncEnumerable<DiscordGuildMember> GetGuildMembersStreamAsync(
            ulong guildId,
            int maxMembers = int.MaxValue,
            int pageSize = 1000,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            pageSize = Math.Clamp(pageSize, 1, 1000);
            int yielded = 0;
            ulong? cursor = null;

            while (yielded < maxMembers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int fetchCount = Math.Min(pageSize, maxMembers - yielded);
                List<DiscordGuildMember>? page = await ListGuildMembersAsync(
                    guildId, fetchCount, cursor, cancellationToken).ConfigureAwait(false);

                if (page is null || page.Count == 0)
                    yield break;

                foreach (DiscordGuildMember member in page)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (yielded >= maxMembers)
                        yield break;

                    yield return member;
                    yielded++;
                }

                ulong next = page.Max(m => m.User?.Id ?? 0UL);
                if (next <= (cursor ?? 0UL)) throw new InvalidDataException("Member page cursor did not advance.");
                cursor = next;

                if (page.Count < fetchCount)
                    yield break;
            }
        }

        /// <summary>
        /// Dispatches a GET request to the guild members search endpoint.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="query">Prefix string matched against usernames and nicknames.</param>
        /// <param name="limit">Maximum matching members (1–1000). Defaults to 10.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>A list of matching <see cref="DiscordGuildMember"/> objects.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<DiscordGuildMember>?> SearchGuildMembersAsync(
            ulong guildId,
            string query,
            int limit = 10,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(query);
            if (limit is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(limit));
            string endpoint =
                $"guilds/{guildId}/members/search" +
                $"?query={Uri.EscapeDataString(query)}&limit={limit}";

            return await SendAndDeserializeAsync<List<DiscordGuildMember>>(
                    HttpMethod.Get, endpoint,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to the guild member endpoint, selectively
        /// mutating roles, nickname, or voice-channel state.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the member to modify.</param>
        /// <param name="roleIds">Complete replacement list of role Snowflake IDs.</param>
        /// <param name="nickname">New nickname. Empty string clears it.</param>
        /// <param name="mute">Server-mute override.</param>
        /// <param name="deaf">Server-deafen override.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The updated <see cref="DiscordGuildMember"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordGuildMember?> ModifyGuildMemberAsync(
            ulong guildId,
            ulong userId,
            List<ulong>? roleIds = null,
            string? nickname = null,
            bool? mute = null,
            bool? deaf = null,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new
            {
                roles = roleIds?.Select(r => r.ToString()).ToArray(),
                nick = nickname,
                mute,
                deaf
            };

            return await SendAndDeserializeAsync<DiscordGuildMember>(
                    HttpMethod.Patch, $"guilds/{guildId}/members/{userId}", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to set the display nickname for the
        /// specified member without altering any other properties.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the target member.</param>
        /// <param name="nickname">New nickname. Empty string clears it.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The updated <see cref="DiscordGuildMember"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordGuildMember?> SetMemberNicknameAsync(
            ulong guildId,
            ulong userId,
            string? nickname,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new Dictionary<string, object?> { ["nick"] = string.IsNullOrEmpty(nickname) ? null : nickname };
            return await SendAndDeserializeAsync<DiscordGuildMember>(
                    HttpMethod.Patch, $"guilds/{guildId}/members/{userId}", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PUT request to append a role to a member's role set.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the target member.</param>
        /// <param name="roleId">Snowflake ID of the role to assign.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task AddRoleToMemberAsync(
            ulong guildId,
            ulong userId,
            ulong roleId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Put,
                    $"guilds/{guildId}/members/{userId}/roles/{roleId}",
                    null,
                    reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to remove a role from a member's role set.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="userId">Snowflake ID of the target member.</param>
        /// <param name="roleId">Snowflake ID of the role to revoke.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task RemoveRoleFromMemberAsync(
            ulong guildId,
            ulong userId,
            ulong roleId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete,
                    $"guilds/{guildId}/members/{userId}/roles/{roleId}",
                    null,
                    reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion
    }
}
