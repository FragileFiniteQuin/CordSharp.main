using System.Text.RegularExpressions;

namespace CordSharp.Core;

/// <summary>A bot-accessible operation in Discord's published v10 OpenAPI specification.</summary>
public sealed class DiscordApiOperation
{
    public HttpMethod Method { get; }
    public string Route { get; }
    internal DiscordApiOperation(HttpMethod method, string route) => (Method, Route) = (method, route);

    internal string Bind(IReadOnlyDictionary<string, string>? path, IEnumerable<KeyValuePair<string, string>>? query)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        var route = Regex.Replace(Route, @"\{(\w+)\}", match =>
        {
            string name = match.Groups[1].Value;
            if (path == null || !path.TryGetValue(name, out var value) || string.IsNullOrEmpty(value) ||
                value is "." or ".." || value.Any(char.IsControl))
                throw new ArgumentException($"Missing or invalid path parameter '{name}'.", nameof(path));
            used.Add(name);
            return Uri.EscapeDataString(value);
        });
        if (path != null && path.Count != used.Count)
            throw new ArgumentException("Unexpected path parameter.", nameof(path));
        if (query == null) return route;
        var suffix = string.Join("&", query.Select(pair =>
            Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
        return suffix.Length == 0 ? route : route + "?" + suffix;
    }
}

public sealed partial class CordSharpClient
{
    /// <summary>Executes a JSON catalog operation and deserializes the result into the supplied response model.</summary>
    public Task<T?> ExecuteApiAsync<T>(DiscordApiOperation operation,
        IReadOnlyDictionary<string, string>? path = null, IEnumerable<KeyValuePair<string, string>>? query = null,
        object? body = null, string? auditReason = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return SendAndDeserializeAsync<T>(operation.Method, operation.Bind(path, query), body, auditReason, cancellationToken);
    }

    /// <summary>Executes a catalog operation using the shared REST transport. Dispose the returned response.
    /// Supply a serializable JSON payload or MultipartFormDataContent, and read JSON, text, or binary content as documented for the route.</summary>
    public Task<HttpResponseMessage> ExecuteApiAsync(DiscordApiOperation operation,
        IReadOnlyDictionary<string, string>? path = null, IEnumerable<KeyValuePair<string, string>>? query = null,
        object? body = null, string? auditReason = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return SendAsync(operation.Method, operation.Bind(path, query), body, auditReason, cancellationToken);
    }
}
