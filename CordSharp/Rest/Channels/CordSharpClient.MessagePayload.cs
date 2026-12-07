using System.Net.Http.Headers;
using System.Text.Json;
using CordSharp.Core.Models;

namespace CordSharp.Core;

public sealed partial class CordSharpClient
{
    internal async Task<DiscordMessage?> SendBuiltMessageAsync(HttpMethod method, string route, DiscordMessageBuilder builder,
        CancellationToken cancellationToken, bool interactionCallback = false, bool ephemeral = false)
    {
        ArgumentNullException.ThrowIfNull(builder);
        object payload = builder.BuildPayload(ephemeral ? 64 : 0);
        if (interactionCallback) payload = new { type = 4, data = payload };
        if (builder.Files.Count == 0)
            return await SendAndDeserializeAsync<DiscordMessage>(method, route, payload, cancellationToken: cancellationToken).ConfigureAwait(false);

        using var multipart = new MultipartFormDataContent();
        multipart.Add(new StringContent(JsonSerializer.Serialize(payload, _jsonOptions), System.Text.Encoding.UTF8, "application/json"), "payload_json");
        int index = 0;
        foreach (var (name, bytes) in builder.Files)
        {
            var part = new ByteArrayContent(bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            multipart.Add(part, $"files[{index++}]", name);
        }
        return await SendAndDeserializeAsync<DiscordMessage>(method, route, multipart, cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
