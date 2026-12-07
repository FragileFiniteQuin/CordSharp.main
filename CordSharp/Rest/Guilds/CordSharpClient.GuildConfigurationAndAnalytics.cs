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
        #region Guild Configuration & Analytics

        /// <summary>
        /// Dispatches a GET request to the guild endpoint and deserialises the
        /// response into a <see cref="DiscordGuild"/> model.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="withCounts">
        /// When <see langword="true"/>, approximate member and presence counts
        /// are appended to the response.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The <see cref="DiscordGuild"/> model.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordGuild?> GetGuildAsync(
            ulong guildId,
            bool withCounts = true,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<DiscordGuild>(
                    HttpMethod.Get,
                    $"guilds/{guildId}?with_counts={withCounts.ToString().ToLowerInvariant()}",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to mutate a guild's top-level configuration.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="name">Optional new guild name.</param>
        /// <param name="icon">Optional new icon as a Data URI string.</param>
        /// <param name="systemChannelId">Optional new system channel Snowflake ID.</param>
        /// <param name="verificationLevel">Optional new verification level (0–4).</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The updated <see cref="DiscordGuild"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordGuild?> ModifyGuildAsync(
            ulong guildId,
            string? name = null,
            string? icon = null,
            ulong? systemChannelId = null,
            int? verificationLevel = null,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new
            {
                name,
                icon,
                system_channel_id = systemChannelId,
                verification_level = verificationLevel
            };

            return await SendAndDeserializeAsync<DiscordGuild>(
                    HttpMethod.Patch, $"guilds/{guildId}", payload, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a GET request to the guild invites endpoint.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>A list of <see cref="DiscordInvite"/> objects.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<DiscordInvite>?> GetGuildInvitesAsync(
            ulong guildId,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<List<DiscordInvite>>(
                    HttpMethod.Get, $"guilds/{guildId}/invites",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a GET request to compute the projected prune count
        /// (dry-run; no members are removed).
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="days">Inactivity threshold in days. Defaults to 7.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The projected number of members that would be removed.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<int> GetGuildPruneCountAsync(
            ulong guildId,
            int days = 7,
            CancellationToken cancellationToken = default)
        {
            var result = await SendAndDeserializeAsync<JsonElement>(
                    HttpMethod.Get, $"guilds/{guildId}/prune?days={days}",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            return result.GetProperty("pruned").GetInt32();
        }

        /// <summary>
        /// Dispatches a POST request to initiate a guild prune operation.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="days">Inactivity threshold in days. Defaults to 7.</param>
        /// <param name="reason">Optional audit-log reason.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>The number of members removed, or <see langword="null"/>.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<int?> BeginGuildPruneAsync(
            ulong guildId,
            int days = 7,
            string? reason = null,
            CancellationToken cancellationToken = default)
        {
            var payload = new { days };
            var result = await SendAndDeserializeAsync<JsonElement>(
                    HttpMethod.Post, $"guilds/{guildId}/prune", payload, reason, cancellationToken)
                .ConfigureAwait(false);

            if (result.TryGetProperty("pruned", out JsonElement pruned)
                && pruned.ValueKind != JsonValueKind.Null)
                return pruned.GetInt32();

            return null;
        }

        /// <summary>
        /// Dispatches a GET request to the guild voice regions endpoint.
        /// </summary>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>A list of <see cref="DiscordVoiceRegion"/> objects.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<DiscordVoiceRegion>?> GetGuildVoiceRegionsAsync(
            ulong guildId,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<List<DiscordVoiceRegion>>(
                    HttpMethod.Get, $"guilds/{guildId}/regions",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion
    }
}
