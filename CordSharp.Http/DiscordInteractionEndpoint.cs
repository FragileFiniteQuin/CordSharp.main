using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using CordSharp.Core.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace CordSharp.Http;

public sealed record DiscordInteractionResponse(int Type, object? Data = null);

public static class DiscordInteractionEndpoint
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public static IEndpointConventionBuilder MapDiscordInteractions(this IEndpointRouteBuilder routes, string pattern,
        string publicKey, Func<DiscordInteraction, CancellationToken, Task<DiscordInteractionResponse>> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var key = new Ed25519PublicKeyParameters(Convert.FromHexString(publicKey));
        var endpoint = new Receiver(key, handler);
        return routes.MapPost(pattern, endpoint.HandleAsync);
    }

    private sealed class Receiver(Ed25519PublicKeyParameters publicKey,
        Func<DiscordInteraction, CancellationToken, Task<DiscordInteractionResponse>> handler)
    {
        private const int MaxLength = 1024 * 1024;

        public async Task<IResult> HandleAsync(HttpRequest request)
        {
            string timestamp = request.Headers["X-Signature-Timestamp"].ToString();
            string signatureHex = request.Headers["X-Signature-Ed25519"].ToString();
            if (signatureHex.Length != 128 || timestamp.Length > 20 ||
                !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out long signedAt))
                return Results.Unauthorized();

            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (signedAt < now - 300 || signedAt > now + 300) return Results.Unauthorized();
            byte[] signature;
            try { signature = Convert.FromHexString(signatureHex); }
            catch (FormatException) { return Results.Unauthorized(); }
            if (request.ContentLength > MaxLength) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

            using var body = new MemoryStream();
            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
            try
            {
                while (true)
                {
                    int bytes = await request.Body.ReadAsync(buffer.AsMemory(), request.HttpContext.RequestAborted).ConfigureAwait(false);
                    if (bytes == 0) break;
                    if (body.Length + bytes > MaxLength) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
                    body.Write(buffer, 0, bytes);
                }
            }
            finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }

            var verifier = new Ed25519Signer();
            verifier.Init(false, publicKey);
            byte[] prefix = Encoding.ASCII.GetBytes(timestamp);
            verifier.BlockUpdate(prefix, 0, prefix.Length);
            verifier.BlockUpdate(body.GetBuffer(), 0, (int)body.Length);
            if (!verifier.VerifySignature(signature)) return Results.Unauthorized();

            DiscordInteraction? interaction;
            try { interaction = JsonSerializer.Deserialize<DiscordInteraction>(body.GetBuffer().AsSpan(0, (int)body.Length), JsonOptions); }
            catch (JsonException) { return Results.BadRequest(); }
            if (interaction is null) return Results.BadRequest();
            if (interaction.Type == 1) return Results.Json(new DiscordInteractionResponse(1), JsonOptions);
            var response = await handler(interaction, request.HttpContext.RequestAborted).ConfigureAwait(false);
            return Results.Json(response, JsonOptions);
        }
    }
}
