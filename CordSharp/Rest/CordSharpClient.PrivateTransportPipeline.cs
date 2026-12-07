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
        #region Private Transport Pipeline

        /// <summary>
        /// Proactive rate-limit gatekeeper.  Before each outbound request is
        /// dispatched, this method looks up the target endpoint's known bucket
        /// in <see cref="_rateLimitBuckets"/>.  When the bucket's
        /// <c>Remaining</c> counter is zero, execution is suspended via
        /// <see cref="Task"/> until the bucket's reset epoch elapses,
        /// preventing the request from hitting the API gateway and triggering
        /// a reactive 429 interception cycle.
        ///
        /// <para>
        /// The route key is derived from the HTTP method and relative endpoint
        /// path string; the mapping from route key to bucket identifier is
        /// maintained in <see cref="_endpointBucketMap"/> and is populated
        /// lazily from response headers on the first request to each route.
        /// </para>
        /// </summary>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <param name="routeKey">Normalized method and route.</param>
        /// <param name="resource">Major resource identifier.</param>
        private async Task WaitForRateLimitAsync(string routeKey, string resource, CancellationToken cancellationToken)
        {

            if (!_endpointBucketMap.TryGetValue(routeKey, out string? bucketId))
                return;

            if (!_rateLimitBuckets.TryGetValue($"{resource}:{bucketId}", out RateLimitBucket? bucket))
                return;

            if (bucket.Remaining > 0)
                return;

            DateTimeOffset now = DateTimeOffset.UtcNow;
            if (bucket.ResetAt > now)
            {
                TimeSpan wait = bucket.ResetAt - now;
                // Add a small safety margin to avoid reset-epoch edge races.
                int delayMs = (int)Math.Min(int.MaxValue, Math.Ceiling(wait.TotalMilliseconds) + 50);
                await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Parses the <c>X-RateLimit-Bucket</c>, <c>X-RateLimit-Remaining</c>,
        /// and <c>X-RateLimit-Reset</c> response headers from a successful
        /// response and updates <see cref="_rateLimitBuckets"/> and
        /// <see cref="_endpointBucketMap"/> accordingly so that the proactive
        /// gatekeeper has accurate bucket state for subsequent requests to the
        /// same route.
        /// </summary>
        /// <param name="response">
        /// The <see cref="HttpResponseMessage"/> whose rate-limit headers
        /// should be ingested.
        /// </param>
        /// <param name="routeKey">Normalized method and route.</param>
        /// <param name="resource">Major resource identifier.</param>
        private void UpdateRateLimitState(HttpResponseMessage response, string routeKey, string resource)
        {
            if (!response.Headers.TryGetValues("X-RateLimit-Bucket", out var bucketValues))
                return;

            string bucketId = bucketValues.FirstOrDefault() ?? string.Empty;
            if (string.IsNullOrEmpty(bucketId))
                return;

            // Map the route key → bucket identifier for proactive lookup.
            _endpointBucketMap[routeKey] = bucketId;

            // Parse remaining count.
            int remaining = 1;
            if (response.Headers.TryGetValues("X-RateLimit-Remaining", out var remValues)
                && int.TryParse(remValues.FirstOrDefault(), out int parsedRemaining))
            {
                remaining = parsedRemaining;
            }

            // Parse reset epoch (Unix timestamp in seconds, may be fractional).
            DateTimeOffset resetAt = DateTimeOffset.UtcNow.AddSeconds(1);
            if (response.Headers.TryGetValues("X-RateLimit-Reset", out var resetValues)
                && double.TryParse(
                    resetValues.FirstOrDefault(),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out double resetEpoch))
            {
                resetAt = DateTimeOffset.FromUnixTimeMilliseconds(
                    (long)(resetEpoch * 1_000.0));
            }

            if (response.Headers.TryGetValues("X-RateLimit-Reset-After", out var relative) &&
                double.TryParse(relative.FirstOrDefault(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var seconds) &&
                seconds >= 0 && seconds <= int.MaxValue)
                resetAt = DateTimeOffset.UtcNow.AddSeconds(seconds);
            _rateLimitBuckets[$"{resource}:{bucketId}"] = new RateLimitBucket(remaining, resetAt);
        }

        /// <summary>
        /// Core asynchronous HTTP dispatch method constituting the innermost
        /// layer of the transport matrix.
        ///
        /// <para>
        /// Responsibilities of this method encompass: proactive rate-limit
        /// gating via <see cref="WaitForRateLimitAsync"/>; materialisation of
        /// the optional request payload into a zero-copy UTF-8 byte array via
        /// the structural schema boundary (<see cref="_jsonOptions"/>);
        /// per-request construction of a single-use
        /// <see cref="HttpRequestMessage"/> whose header collection is private
        /// and therefore safe under concurrent access; bucket-state refresh via
        /// <see cref="UpdateRateLimitState"/> on every 2xx response; transparent
        /// HTTP 429 back-off via a globally serialised
        /// <see cref="_routeGates"/> SemaphoreSlim and a bounded retry loop
        /// of up to <see cref="MaxRateLimitRetries"/> iterations; and
        /// surface-level error propagation for all non-2xx, non-429 status
        /// codes.
        /// </para>
        ///
        /// <para>
        /// When the supplied <paramref name="payload"/> is a
        /// <see cref="MultipartFormDataContent"/> instance (i.e., a file-upload
        /// boundary), it bypasses the JSON materialisation step and is attached
        /// to the request content slot directly, preserving the multipart/
        /// form-data structural boundary required by the Discord Attachments API.
        /// </para>
        /// </summary>
        /// <param name="method">
        /// HTTP verb governing the semantic intent of the operation
        /// (GET, POST, PATCH, PUT, DELETE).
        /// </param>
        /// <param name="endpoint">
        /// Relative endpoint path with no leading slash
        /// (e.g., <c>channels/123456789/messages</c>).  Must not contain
        /// the base address; the <see cref="HttpClient.BaseAddress"/> is
        /// applied automatically by the underlying transport.
        /// </param>
        /// <param name="payload">
        /// Optional request body object.  Serialised to a UTF-8 byte array
        /// via <see cref="System.Text.Json.JsonSerializer"/> using
        /// <see cref="_jsonOptions"/>.  Pass <see langword="null"/> for
        /// body-less operations (GET, DELETE).
        /// When a <see cref="MultipartFormDataContent"/> instance is supplied,
        /// it is attached to the request directly without JSON conversion.
        /// </param>
        /// <param name="auditReason">
        /// Optional human-readable string written to the
        /// <c>X-Audit-Log-Reason</c> request header.  Automatically
        /// percent-encoded via <see cref="Uri.EscapeDataString(string)"/> to survive
        /// non-ASCII characters and prevent header-injection via embedded CRLF
        /// sequences.  Silently ignored when <see langword="null"/> or whitespace.
        /// </param>
        /// <param name="cancellationToken">
        /// Optional cancellation signal that is chained into the underlying
        /// <see cref="HttpClient"/> call, <see cref="Task"/>
        /// gates, and stream readers.
        /// </param>
        /// <returns>
        /// The successful <see cref="HttpResponseMessage"/> after all retry
        /// attempts have been resolved or a 2xx status code is received.
        /// The caller is responsible for reading and disposing the response.
        /// </returns>
        /// <exception cref="HttpRequestException">
        /// Thrown when the Discord API returns a non-2xx, non-429 status code,
        /// or when an HTTP 429 condition persists beyond
        /// <see cref="MaxRateLimitRetries"/> retry attempts.
        /// </exception>
        private async Task<HttpResponseMessage> SendAsync(
            HttpMethod method,
            string endpoint,
            object? payload = null,
            string? auditReason = null,
            CancellationToken cancellationToken = default)
        {
            string route = NormalizeRoute(endpoint);
            string resource = MajorResource(endpoint);
            string routeKey = $"{method.Method}:{route}";
            int stripe = (StringComparer.Ordinal.GetHashCode(resource) & int.MaxValue) % _routeGates.Length;
            SemaphoreSlim gate = _routeGates[stripe];
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                byte[]? bytes = payload is null or MultipartFormDataContent
                    ? null : JsonSerializer.SerializeToUtf8Bytes(payload, _jsonOptions);
                for (int attempt = 1; ; attempt++)
                {
                    await WaitForRateLimitAsync(routeKey, resource, cancellationToken).ConfigureAwait(false);
                    while (Interlocked.Read(ref _globalRetryUntil) - Environment.TickCount64 is > 0 and var wait)
                        await Task.Delay(TimeSpan.FromMilliseconds(wait), cancellationToken).ConfigureAwait(false);

                    using var request = BuildRequest(method, endpoint, bytes, auditReason);
                    var multipart = payload as MultipartFormDataContent;
                    if (multipart != null) request.Content = multipart;
                    HttpResponseMessage response;
                    try
                    {
                        response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                    }
                    finally
                    {
                        if (multipart != null) request.Content = null; // Caller owns reusable upload content.
                    }
                    if (response.IsSuccessStatusCode)
                    {
                        UpdateRateLimitState(response, routeKey, resource);
                        return response;
                    }

                    int delay;
                    using (response)
                    {
                        if (response.StatusCode != HttpStatusCode.TooManyRequests)
                        {
                            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                            throw new CordSharpRestException(response.StatusCode, method.Method, route, body);
                        }
                        var retry = await ReadRetryInfoAsync(response, cancellationToken).ConfigureAwait(false);
                        delay = retry.Delay;
                        if (retry.Global)
                        {
                            long until = Environment.TickCount64 + delay;
                            long previous;
                            do
                            {
                                previous = Interlocked.Read(ref _globalRetryUntil);
                                if (previous >= until) break;
                            } while (Interlocked.CompareExchange(ref _globalRetryUntil, until, previous) != previous);
                        }
                        if (attempt >= MaxRateLimitRetries)
                            throw new CordSharpRestException(response.StatusCode, method.Method, route, "Rate limit retry budget exhausted.");
                    }
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                }
            }
            finally { gate.Release(); }
        }

        private static string MajorResource(string endpoint)
        {
            var parts = endpoint.Split('?', 2)[0].Split('/', 3);
            return parts.Length >= 2 && parts[0] is "channels" or "guilds" or "webhooks"
                ? $"{parts[0]}/{parts[1]}" : parts[0];
        }

        private static string NormalizeRoute(string endpoint)
        {
            string[] parts = endpoint.Split('?', 2)[0].Split('/');
            for (int i = 1; i < parts.Length; i++)
            {
                if (i == 2 && parts[0] is "webhooks" or "interactions") parts[i] = "{token}";
                else if (ulong.TryParse(parts[i], out _)) parts[i] = "{id}";
            }
            return string.Join('/', parts);
        }

        /// <summary>
        /// Asynchronous transport matrix convenience wrapper that extends
        /// <see cref="SendAsync"/> with strongly-typed response deserialisation.
        ///
        /// <para>
        /// The response body is consumed as a raw byte array to avoid an
        /// intermediate managed-string allocation during deserialisation.
        /// When the response carries no body (e.g., HTTP 204 No Content),
        /// the method returns <see langword="default"/> for the type parameter
        /// rather than throwing.
        /// </para>
        /// </summary>
        /// <typeparam name="T">
        /// Target CLR type into which the response body is deserialised.
        /// Must be compatible with the JSON schema returned by the Discord
        /// API endpoint being addressed.
        /// </typeparam>
        /// <param name="method">HTTP verb for the operation.</param>
        /// <param name="endpoint">Relative endpoint path (no leading slash).</param>
        /// <param name="payload">Optional request body object.</param>
        /// <param name="auditReason">Optional audit-log reason header value.</param>
        /// <param name="cancellationToken">Propagated cancellation signal.</param>
        /// <returns>
        /// A strongly-typed instance of <typeparamref name="T"/> deserialised
        /// from the response body, or <see langword="default"/> when the
        /// response body is absent.
        /// </returns>
        /// <exception cref="HttpRequestException">
        /// Propagated from <see cref="SendAsync"/> on non-2xx terminal errors
        /// or rate-limit budget exhaustion.
        /// </exception>
        private async Task<T?> SendAndDeserializeAsync<T>(
            HttpMethod method,
            string endpoint,
            object? payload = null,
            string? auditReason = null,
            CancellationToken cancellationToken = default)
        {
            using HttpResponseMessage response =
                await SendAsync(method, endpoint, payload, auditReason, cancellationToken)
                    .ConfigureAwait(false);

            // Consume the response body as a raw byte array to feed the JSON
            // deserialiser directly, bypassing the managed-string interning
            // heap on the deserialisation path.
            byte[] responseBytes = await response.Content
                .ReadAsByteArrayAsync(cancellationToken)
                .ConfigureAwait(false);

            if (responseBytes.Length == 0)
                return default;

            return JsonSerializer.Deserialize<T>(responseBytes, _jsonOptions);
        }

        // ─────────────────────────────────────────────────────────────────────
        // Private helpers
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Constructs a single-use <see cref="HttpRequestMessage"/> with a
        /// zero-copy <see cref="ByteArrayContent"/> body and all per-request
        /// headers applied in a thread-safe manner.
        ///
        /// <para>
        /// Per-request headers are written to <c>request.Headers</c>, which is
        /// an instance-private collection on the <see cref="HttpRequestMessage"/>
        /// object.  This is inherently thread-safe even when multiple concurrent
        /// callers share the same <see cref="HttpClient"/> instance, because
        /// each message's header collection is never shared across message
        /// boundaries.
        /// </para>
        /// </summary>
        /// <param name="method">HTTP verb for the operation.</param>
        /// <param name="endpoint">Relative endpoint path (no leading slash).</param>
        /// <param name="payloadBytes">
        /// Pre-materialised UTF-8 byte array for the request body, or
        /// <see langword="null"/> for body-less operations.
        /// </param>
        /// <param name="auditReason">
        /// Optional percent-encoded audit-log reason string to attach as
        /// <c>X-Audit-Log-Reason</c>.
        /// </param>
        /// <returns>
        /// A fully configured, single-use <see cref="HttpRequestMessage"/>
        /// ready for dispatch via <see cref="HttpClient.SendAsync(HttpRequestMessage,HttpCompletionOption,CancellationToken)"/>.
        /// </returns>
        private static HttpRequestMessage BuildRequest(
            HttpMethod method,
            string endpoint,
            byte[]? payloadBytes,
            string? auditReason)
        {
            var request = new HttpRequestMessage(method, endpoint);

            if (!string.IsNullOrWhiteSpace(auditReason))
            {
                // Percent-encode to neutralise non-ASCII characters and prevent
                // HTTP header-injection via embedded CRLF sequences before
                // writing to the per-request header collection.
                request.Headers.TryAddWithoutValidation(
                    "X-Audit-Log-Reason",
                    Uri.EscapeDataString(auditReason));
            }

            if (payloadBytes is not null)
            {
                // ByteArrayContent wraps the pre-allocated byte array without
                // any additional copy or encoding step, yielding the minimum
                // possible per-request allocation on the content materialisation
                // path.
                var bodyContent = new ByteArrayContent(payloadBytes);
                bodyContent.Headers.ContentType =
                    new MediaTypeHeaderValue(JsonMediaType);
                request.Content = bodyContent;
            }

            return request;
        }

        /// <summary>
        /// Extracts the required back-off duration in milliseconds from an
        /// HTTP 429 response, applying a three-tier extraction strategy to
        /// maximise compatibility with both standard and Discord-specific
        /// rate-limit signalling mechanisms.
        ///
        /// <para>
        /// The extraction priority order is:
        /// <list type="number">
        ///   <item>
        ///     <description>
        ///       Parse the <c>Retry-After</c> HTTP response header as a
        ///       fractional-second delta or an absolute UTC date and
        ///       ceiling-convert to whole milliseconds.
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       When the header is absent, read the response body via a
        ///       heap-minimal byte-array pass and parse the
        ///       <c>retry_after</c> JSON field (a floating-point number of
        ///       seconds) that Discord embeds in global rate-limit bodies.
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       Fall back to a conservative 1-second delay when neither
        ///       source yields a parseable value.
        ///     </description>
        ///   </item>
        /// </list>
        /// </para>
        /// </summary>
        /// <param name="response">
        /// The HTTP 429 <see cref="HttpResponseMessage"/> whose headers and
        /// body will be inspected to determine the required back-off interval.
        /// </param>
        /// <returns>
        /// The back-off duration in whole milliseconds, ceiling-rounded to
        /// ensure the delay interval is never shorter than the server's
        /// specified window.
        /// </returns>
        /// <param name="cancellationToken">Cancels reading the response.</param>
        private static async Task<(int Delay, bool Global)> ReadRetryInfoAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            bool global = response.Headers.Contains("X-RateLimit-Global") ||
                response.Headers.TryGetValues("X-RateLimit-Scope", out var scopes) && scopes.Contains("global");
            double? seconds = response.Headers.RetryAfter?.Delta?.TotalSeconds;
            if (seconds == null && response.Headers.RetryAfter?.Date is DateTimeOffset date)
                seconds = (date - DateTimeOffset.UtcNow).TotalSeconds;
            try
            {
                byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                if (bytes.Length > 0)
                {
                    using var json = JsonDocument.Parse(bytes);
                    if (json.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (json.RootElement.TryGetProperty("global", out var flag))
                            global |= flag.ValueKind == JsonValueKind.True;
                        if (seconds == null && json.RootElement.TryGetProperty("retry_after", out var retry) &&
                            double.TryParse(retry.ToString(), System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out var value) && double.IsFinite(value))
                            seconds = value;
                    }
                }
            }
            catch (JsonException) { }
            return ((int)Math.Clamp(Math.Ceiling((seconds ?? 1) * 1000), 0, int.MaxValue), global);
        }

        #endregion
    }
}
