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
        #region Roles & Permissions

        /// <summary>
        /// Dispatches a POST request to create a new guild role.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="name">Role display name.</param>
        /// <param name="color">RGB color integer. 0 = default.</param>
        /// <param name="hoist">Whether the role is hoisted in the sidebar.</param>
        /// <param name="permissions">Permissions bitfield string.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The newly created <see cref="DiscordRole"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordRole?> CreateGuildRoleAsync(
            ulong guildId,
            string name,
            int color = 0,
            bool hoist = false,
            string permissions = "0",
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new { name, color, hoist, permissions };
            return await SendAndDeserializeAsync<DiscordRole>(
                    HttpMethod.Post, $"guilds/{guildId}/roles", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to mutate a guild role's properties.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="roleId">Snowflake ID of the role to modify.</param>
        /// <param name="name">Optional new display name.</param>
        /// <param name="color">Optional new RGB color integer.</param>
        /// <param name="hoist">Optional new hoist flag.</param>
        /// <param name="permissions">Optional new permissions bitfield string.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The updated <see cref="DiscordRole"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordRole?> ModifyGuildRoleAsync(
            ulong guildId,
            ulong roleId,
            string? name = null,
            int? color = null,
            bool? hoist = null,
            string? permissions = null,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new { name, color, hoist, permissions };
            return await SendAndDeserializeAsync<DiscordRole>(
                    HttpMethod.Patch, $"guilds/{guildId}/roles/{roleId}", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to permanently remove a guild role.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="roleId">Snowflake ID of the role to delete.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task DeleteGuildRoleAsync(
            ulong guildId,
            ulong roleId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete, $"guilds/{guildId}/roles/{roleId}", null, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PUT request to create or replace a channel permission overwrite.
        /// </summary>
        /// <param name="channelId">Snowflake ID of the target channel.</param>
        /// <param name="overwriteId">Snowflake ID of the user or role.</param>
        /// <param name="type">Overwrite type: 0 = role, 1 = member.</param>
        /// <param name="allow">Bitfield string of permissions to allow.</param>
        /// <param name="deny">Bitfield string of permissions to deny.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task ModifyChannelPermissionsAsync(
            ulong channelId,
            ulong overwriteId,
            int type,
            string allow = "0",
            string deny = "0",
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new { type, allow, deny };
            using var response = await SendAsync(
                    HttpMethod.Put,
                    $"channels/{channelId}/permissions/{overwriteId}",
                    payload,
                    reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to remove a channel permission overwrite.
        /// </summary>
        /// <param name="channelId">Snowflake ID of the target channel.</param>
        /// <param name="overwriteId">Snowflake ID of the user or role.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task DeleteChannelPermissionAsync(
            ulong channelId,
            ulong overwriteId,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete,
                    $"channels/{channelId}/permissions/{overwriteId}",
                    null,
                    reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion
    }
}
