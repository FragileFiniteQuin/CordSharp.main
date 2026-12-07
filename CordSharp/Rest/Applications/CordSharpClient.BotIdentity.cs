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
        #region Bot Identity

        /// <summary>
        /// Dispatches a GET request to the <c>users/@me</c> endpoint and
        /// returns the raw JSON response body as a managed string.
        ///
        /// <para>
        /// This overload is intended for diagnostic introspection and
        /// low-level tooling scenarios where the consumer requires the raw
        /// API response rather than a deserialised model.  All production
        /// consumers should prefer <see cref="GetCurrentBotUserAsync"/>.
        /// </para>
        /// </summary>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// Raw JSON string representing the authenticated bot's Discord user
        /// object as defined by the Discord API v10 schema.
        /// </returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<string> GetCurrentBotUserRawAsync(
            CancellationToken cancellationToken = default)
        {
            using HttpResponseMessage response =
                await SendAsync(HttpMethod.Get, "users/@me",
                    cancellationToken: cancellationToken)
                    .ConfigureAwait(false);

            return await response.Content
                .ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Dispatches a GET request to the <c>users/@me</c> endpoint and
        /// deserialises the response into a strongly-typed
        /// <see cref="DiscordUser"/> model.
        ///
        /// <para>
        /// The response body is consumed as a raw byte array and passed
        /// directly to the JSON deserialiser, eliminating the intermediate
        /// managed-string allocation that would arise from
        /// <c>ReadAsStringAsync</c>.
        /// </para>
        /// </summary>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// The authenticated bot's <see cref="DiscordUser"/> representation,
        /// or <see langword="null"/> when the API returns an empty body.
        /// </returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from the transport matrix on non-2xx terminal errors.
        /// </exception>
        public async Task<DiscordUser?> GetCurrentBotUserAsync(
            CancellationToken cancellationToken = default)
        {
            return await SendAndDeserializeAsync<DiscordUser>(
                    HttpMethod.Get, "users/@me",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        #endregion
    }
}
