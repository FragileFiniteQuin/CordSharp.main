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
        public Task<JsonElement> RegisterApplicationCommandAsync(ulong applicationId, object command, ulong? guildId = null, CancellationToken cancellationToken = default)
        {
            string route = guildId.HasValue ? $"applications/{applicationId}/guilds/{guildId}/commands" : $"applications/{applicationId}/commands";
            return SendAndDeserializeAsync<JsonElement>(HttpMethod.Post, route, command, cancellationToken: cancellationToken);
        }

        #region Interactions & Slash Commands

        /// <summary>
        /// Dispatches a PUT request to the global application commands endpoint,
        /// performing a bulk-overwrite of all globally registered slash commands.
        ///
        /// <para>
        /// Global command updates propagate across all guilds within up to one
        /// hour.  For zero-latency registration during development, prefer
        /// <see cref="RegisterGuildSlashCommandsAsync"/>.
        /// </para>
        /// </summary>
        /// <param name="applicationId">Snowflake ID of the target application.</param>
        /// <param name="commandsPayload">Array or list of command definition objects.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>A list of registered command objects as raw <see cref="JsonElement"/> values.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<JsonElement>?> RegisterGlobalSlashCommandsAsync(
            ulong applicationId,
            object commandsPayload,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<List<JsonElement>>(
                    HttpMethod.Put,
                    $"applications/{applicationId}/commands",
                    commandsPayload,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a GET request to retrieve all globally registered
        /// application commands for the specified application.
        ///
        /// <para>
        /// This completes the full command lifecycle management surface
        /// alongside <see cref="RegisterGlobalSlashCommandsAsync"/> and
        /// <see cref="DeleteGlobalApplicationCommandAsync"/>.
        /// </para>
        /// </summary>
        /// <param name="applicationId">Snowflake ID of the target application.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// A list of global application command objects as raw
        /// <see cref="JsonElement"/> values preserving all API-assigned fields.
        /// </returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<JsonElement>?> GetGlobalApplicationCommandsAsync(
            ulong applicationId,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<List<JsonElement>>(
                    HttpMethod.Get,
                    $"applications/{applicationId}/commands",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a DELETE request to permanently remove a single globally
        /// registered application command by its Snowflake ID.
        ///
        /// <para>
        /// Together with <see cref="GetGlobalApplicationCommandsAsync"/> and
        /// <see cref="RegisterGlobalSlashCommandsAsync"/>, this method provides
        /// full programmatic command lifecycle management.
        /// </para>
        /// </summary>
        /// <param name="applicationId">Snowflake ID of the target application.</param>
        /// <param name="commandId">Snowflake ID of the command to delete.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task DeleteGlobalApplicationCommandAsync(
            ulong applicationId,
            ulong commandId,
            CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(
                    HttpMethod.Delete,
                    $"applications/{applicationId}/commands/{commandId}",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PUT request to the guild application commands endpoint,
        /// performing a bulk-overwrite of slash commands scoped to the specified guild.
        ///
        /// <para>Guild-scoped commands propagate immediately with no delay.</para>
        /// </summary>
        /// <param name="applicationId">Snowflake ID of the target application.</param>
        /// <param name="guildId">Snowflake ID of the target guild.</param>
        /// <param name="commandsPayload">Array or list of command definition objects.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>A list of registered command objects as raw <see cref="JsonElement"/> values.</returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<List<JsonElement>?> RegisterGuildSlashCommandsAsync(
            ulong applicationId,
            ulong guildId,
            object commandsPayload,
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<List<JsonElement>>(
                    HttpMethod.Put,
                    $"applications/{applicationId}/guilds/{guildId}/commands",
                    commandsPayload,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the interaction callback endpoint,
        /// transmitting a typed callback response to an incoming Gateway
        /// interaction event.
        ///
        /// <para>
        /// When <paramref name="data"/> is a plain <see cref="string"/>, it is
        /// automatically promoted to a <c>{ "content": "…" }</c> envelope.
        /// Structured objects are passed through directly.
        /// </para>
        /// </summary>
        /// <param name="interactionId">Interaction Snowflake ID from the Gateway event.</param>
        /// <param name="interactionToken">Interaction token. Valid for 15 minutes.</param>
        /// <param name="type">
        /// Interaction callback type:
        /// 4 = channel message with source,
        /// 5 = deferred channel message with source,
        /// 6 = deferred update message (component only),
        /// 7 = update message (component only),
        /// 8 = application command autocomplete result,
        /// 9 = modal (see <see cref="SendModalResponseAsync"/>).
        /// </param>
        /// <param name="data">Optional callback data object.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task SendInteractionResponseAsync(
            ulong interactionId,
            string interactionToken,
            int type,
            object? data = null,
            CancellationToken cancellationToken = default)
        {
            object? normalisedData = data is string strContent
                ? new { content = strContent }
                : data;

            var payload = new { type, data = normalisedData };

            using var response = await SendAsync(
                    HttpMethod.Post,
                    $"interactions/{interactionId}/{interactionToken}/callback",
                    payload,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the interaction callback endpoint,
        /// transmitting a rich embed payload as the callback response.
        /// </summary>
        /// <param name="interactionId">Interaction Snowflake ID from the Gateway event.</param>
        /// <param name="interactionToken">Interaction token. Valid for 15 minutes.</param>
        /// <param name="type">Interaction callback type integer.</param>
        /// <param name="embed"><see cref="DiscordEmbed"/> to include. Must be non-null.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task SendInteractionResponseAsync(
            ulong interactionId,
            string interactionToken,
            int type,
            DiscordEmbed embed,
            CancellationToken cancellationToken = default)
        {
            var payload = new
            {
                type,
                data = new { embeds = new[] { embed } }
            };

            using var response = await SendAsync(
                    HttpMethod.Post,
                    $"interactions/{interactionId}/{interactionToken}/callback",
                    payload,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the interaction callback endpoint
        /// with a Type 9 (Modal) response, presenting an interactive modal
        /// popup to the user without requiring dynamic casting.
        ///
        /// <para>
        /// Modal responses carry a <c>custom_id</c> contract that identifies
        /// the modal submission event on the Gateway, a display <c>title</c>,
        /// and an ordered list of <c>components</c> (typically Action Rows
        /// containing Text Input components of type 4).
        /// </para>
        /// </summary>
        /// <param name="interactionId">Interaction Snowflake ID from the Gateway event.</param>
        /// <param name="interactionToken">Interaction token. Valid for 15 minutes.</param>
        /// <param name="customId">
        /// Stable identifier for this modal; matched against the
        /// <c>custom_id</c> field in the subsequent modal-submit Gateway event.
        /// </param>
        /// <param name="title">
        /// Title string displayed in the modal header (1–45 characters).
        /// </param>
        /// <param name="components">
        /// Ordered list of Action Row component objects.  Each Action Row must
        /// wrap exactly one Text Input component for modal contexts.  Callers
        /// should construct these as anonymous or typed objects conforming to
        /// the Discord Component schema.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="customId"/> or <paramref name="title"/>
        /// is null or whitespace.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task SendModalResponseAsync(
            ulong interactionId,
            string interactionToken,
            string customId,
            string title,
            IEnumerable<object> components,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(customId))
                throw new ArgumentException(
                    "Modal custom_id cannot be null or whitespace.", nameof(customId));

            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException(
                    "Modal title cannot be null or whitespace.", nameof(title));

            // Type 9 = MODAL per the Discord Interaction Callback Type enum.
            var payload = new
            {
                type = 9,
                data = new
                {
                    custom_id = customId,
                    title,
                    components = components.ToArray()
                }
            };

            using var response = await SendAsync(
                    HttpMethod.Post,
                    $"interactions/{interactionId}/{interactionToken}/callback",
                    payload,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a PATCH request to the interaction original response
        /// endpoint (<c>webhooks/{applicationId}/{interactionToken}/messages/@original</c>),
        /// editing the original response message after deferral or after an
        /// initial channel-message-with-source callback.
        ///
        /// <para>
        /// This is the primary mechanism for completing deferred interactions
        /// (type 5) without triggering an "Interaction Failed" boundary.
        /// The <paramref name="builder"/> payload is fully serialised through
        /// the <see cref="_jsonOptions"/> schema boundary, supporting embeds,
        /// components, and content mutations.
        /// </para>
        /// </summary>
        /// <param name="applicationId">Snowflake ID of the bot application.</param>
        /// <param name="interactionToken">Interaction token. Valid for 15 minutes.</param>
        /// <param name="builder">
        /// A fully configured <see cref="DiscordMessageBuilder"/> whose payload
        /// replaces the original interaction response.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// The updated <see cref="DiscordMessage"/> as returned by the
        /// webhook endpoint.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="builder"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordMessage?> EditInteractionResponseAsync(
            ulong applicationId,
            string interactionToken,
            DiscordMessageBuilder builder,
            CancellationToken cancellationToken = default)
        {
            return await SendBuiltMessageAsync(HttpMethod.Patch, $"webhooks/{applicationId}/{interactionToken}/messages/@original", builder, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a POST request to the interaction followup endpoint
        /// (<c>webhooks/{applicationId}/{interactionToken}</c>), creating a
        /// new follow-up message after the original interaction response has
        /// been acknowledged.
        ///
        /// <para>
        /// Follow-up messages can be sent at any point within the 15-minute
        /// interaction token window.  They support the full
        /// <see cref="DiscordMessageBuilder"/> feature surface including
        /// embeds, components, and file attachments.  When the builder
        /// carries files, the request is automatically routed through a
        /// <see cref="MultipartFormDataContent"/> envelope with explicit
        /// part disposal to shield the LOH from burst media pressure.
        /// </para>
        /// </summary>
        /// <param name="applicationId">Snowflake ID of the bot application.</param>
        /// <param name="interactionToken">Interaction token. Valid for 15 minutes.</param>
        /// <param name="builder">
        /// A fully configured <see cref="DiscordMessageBuilder"/> instance.
        /// Must be non-null.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// The materialised follow-up <see cref="DiscordMessage"/> as returned
        /// by the webhook endpoint.
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="builder"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordMessage?> CreateFollowupMessageAsync(
            ulong applicationId,
            string interactionToken,
            DiscordMessageBuilder builder,
            CancellationToken cancellationToken = default)
        {
            return await SendBuiltMessageAsync(HttpMethod.Post, $"webhooks/{applicationId}/{interactionToken}", builder, cancellationToken).ConfigureAwait(false);
        }

        #endregion
    }
}
