using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CordSharp.Core.Models;

namespace CordSharp.Core.OAuth;

public sealed class DiscordOAuthClient : IDisposable
{
    private const string Api = "https://discord.com/api/v10/";
    private readonly ulong _clientId;
    private readonly string? _clientSecret;
    private readonly HttpClient _http;

    public DiscordOAuthClient(ulong clientId, string? clientSecret = null, HttpMessageHandler? handler = null)
    {
        if (clientId == 0) throw new ArgumentOutOfRangeException(nameof(clientId));
        _clientId = clientId;
        _clientSecret = clientSecret;
        _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false });
    }

    public DiscordOAuthAuthorization BeginAuthorization(Uri redirectUri, IEnumerable<string> scopes)
    {
        ArgumentNullException.ThrowIfNull(redirectUri);
        ArgumentNullException.ThrowIfNull(scopes);
        bool secureRedirect = redirectUri.IsAbsoluteUri &&
            (redirectUri.Scheme == "https" || (redirectUri.Scheme == "http" && redirectUri.IsLoopback));
        if (!secureRedirect || redirectUri.Fragment.Length != 0 || redirectUri.UserInfo.Length != 0)
            throw new ArgumentException("Use an HTTPS or loopback HTTP redirect URI without a fragment or user information.", nameof(redirectUri));
        string scope = string.Join(" ", scopes.Distinct(StringComparer.Ordinal));
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        string state = RandomUrlToken();
        string verifier = RandomUrlToken();
        string challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        string url = $"https://discord.com/oauth2/authorize?client_id={_clientId}&response_type=code" +
            $"&redirect_uri={Uri.EscapeDataString(redirectUri.AbsoluteUri)}&scope={Uri.EscapeDataString(scope)}" +
            $"&state={state}&code_challenge={challenge}&code_challenge_method=S256";
        return new DiscordOAuthAuthorization(new Uri(url), redirectUri, state, verifier, _clientId);
    }

    /// <summary>Pass the one-time authorization stored for this user session and the callback fields.</summary>
    public Task<DiscordOAuthToken> CompleteAuthorizationAsync(DiscordOAuthAuthorization authorization,
        string code, string state, string issuer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (authorization.ClientId != _clientId || issuer != "https://discord.com" || !authorization.TryConsume(state))
            throw new ArgumentException("Invalid, expired or previously used OAuth authorization.");
        return SendTokenRequestAsync("oauth2/token", new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = authorization.RedirectUri.AbsoluteUri,
            ["code_verifier"] = authorization.Verifier
        }, cancellationToken);
    }

    public Task<DiscordOAuthToken> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);
        return SendTokenRequestAsync("oauth2/token", new()
        {
            ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken
        }, cancellationToken);
    }

    public async Task RevokeAsync(string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        using var response = await SendFormAsync("oauth2/token/revoke", new() { ["token"] = token }, cancellationToken).ConfigureAwait(false);
    }

    public Task<DiscordUser> GetCurrentUserAsync(string accessToken, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<DiscordUser>("users/@me", accessToken, cancellationToken);

    public Task<List<DiscordGuild>> GetCurrentGuildsAsync(string accessToken, ulong? after = null, CancellationToken cancellationToken = default) =>
        GetAuthorizedAsync<List<DiscordGuild>>("users/@me/guilds?limit=200" + (after.HasValue ? $"&after={after}" : ""), accessToken, cancellationToken);

    private async Task<T> GetAuthorizedAsync<T>(string route, string accessToken, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, Api + route);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        return await ReadAsync<T>(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DiscordOAuthToken> SendTokenRequestAsync(string route, Dictionary<string, string> fields, CancellationToken ct)
    {
        using var response = await SendFormAsync(route, fields, ct).ConfigureAwait(false);
        return await ReadAsync<DiscordOAuthToken>(response, ct).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> SendFormAsync(string route, Dictionary<string, string> fields, CancellationToken ct)
    {
        fields.Add("client_id", _clientId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (_clientSecret != null) fields.Add("client_secret", _clientSecret);
        using var request = new HttpRequestMessage(HttpMethod.Post, Api + route) { Content = new FormUrlEncodedContent(fields) };
        return await SendAsync(request, ct).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        request.Headers.UserAgent.ParseAdd("DiscordBot (https://github.com/FragileFiniteQuin/CordSharp.main, 1.0.0)");
        var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (response.IsSuccessStatusCode) return response;
        var status = response.StatusCode;
        response.Dispose();
        throw new HttpRequestException($"Discord OAuth request failed ({(int)status}).", null, status);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct) =>
        await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct).ConfigureAwait(false) ??
        throw new JsonException("Discord OAuth returned an empty response.");

    private static string RandomUrlToken() => Base64Url(RandomNumberGenerator.GetBytes(32));
    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    public void Dispose() => _http.Dispose();
}

public sealed class DiscordOAuthAuthorization
{
    private int _consumed;
    private readonly long _issuedAt = Environment.TickCount64;
    public Uri AuthorizationUri { get; }
    public Uri RedirectUri { get; }
    public string State { get; }
    internal string Verifier { get; }
    internal ulong ClientId { get; }

    internal DiscordOAuthAuthorization(Uri authorizationUri, Uri redirectUri, string state, string verifier, ulong clientId) =>
        (AuthorizationUri, RedirectUri, State, Verifier, ClientId) = (authorizationUri, redirectUri, state, verifier, clientId);

    internal bool TryConsume(string state) =>
        state?.Length == State.Length && Environment.TickCount64 - _issuedAt <= 600_000 &&
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(state), Encoding.ASCII.GetBytes(State)) &&
        Interlocked.Exchange(ref _consumed, 1) == 0;
}

public sealed class DiscordOAuthToken
{
    [JsonPropertyName("access_token")] public required string AccessToken { get; init; }
    [JsonPropertyName("refresh_token")] public string? RefreshToken { get; init; }
    [JsonPropertyName("token_type")] public string? TokenType { get; init; }
    [JsonPropertyName("expires_in")] public int ExpiresInSeconds { get; init; }
    [JsonPropertyName("scope")] public string? Scope { get; init; }
}
