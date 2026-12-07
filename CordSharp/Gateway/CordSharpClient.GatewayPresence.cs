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
        #region Gateway Presence

        /// <summary>
        /// Constructs and transmits an Opcode 3 (Presence Update) payload over
        /// the active Gateway WebSocket connection, updating the bot's visible
        /// online status and activity.
        ///
        /// <para>
        /// This method does not participate in the HTTP transport matrix; it
        /// generates a JSON string conforming to the Gateway Presence Update
        /// schema and delegates transmission to the
        /// <paramref name="sendGatewayPayload"/> delegate, which must be wired
        /// to the active WebSocket send pipeline by the consumer.
        /// </para>
        ///
        /// <para>
        /// The payload is serialised using <see cref="_jsonOptions"/> to enforce
        /// the snake_case structural schema boundary expected by the Discord
        /// Gateway API.
        /// </para>
        /// </summary>
        /// <param name="sendGatewayPayload">
        /// An asynchronous delegate that transmits a raw JSON string over the
        /// active WebSocket connection.  Must not be <see langword="null"/>.
        /// </param>
        /// <param name="status">
        /// Presence status string.  Accepted values:
        /// <c>"online"</c>, <c>"idle"</c>, <c>"dnd"</c>,
        /// <c>"invisible"</c>.
        /// </param>
        /// <param name="activityName">
        /// Optional activity display name rendered in the bot's profile.
        /// </param>
        /// <param name="activityType">
        /// Activity type integer: 0 = Playing, 1 = Streaming, 2 = Listening,
        /// 3 = Watching, 5 = Competing.  Defaults to 0.
        /// </param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="sendGatewayPayload"/> is <see langword="null"/>.
        /// </exception>
        public async Task UpdateBotPresenceAsync(
            Func<string, Task> sendGatewayPayload,
            string status,
            string? activityName = null,
            int activityType = 0,
            CancellationToken cancellationToken = default)
        {
            if (sendGatewayPayload is null)
                throw new ArgumentNullException(
                    nameof(sendGatewayPayload),
                    "An active Gateway WebSocket dispatch delegate is required.");

            var payload = new
            {
                op = 3,
                d = new
                {
                    since = (long?)null,
                    activities = activityName is not null
                        ? new[] { new { name = activityName, type = activityType } }
                        : Array.Empty<object>(),
                    status,
                    afk = false
                }
            };

            string jsonPayload = JsonSerializer.Serialize(payload, _jsonOptions);

            // Chain the cancellation token into the delegate invocation via
            // a WithCancellation guard pattern; the delegate itself is not
            // required to honour the token, but callers can wrap it to do so.
            cancellationToken.ThrowIfCancellationRequested();
            await sendGatewayPayload(jsonPayload).ConfigureAwait(false);
        }

        #endregion
    }
}
