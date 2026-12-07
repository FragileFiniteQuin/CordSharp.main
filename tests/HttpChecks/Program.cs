using System.Net;
using System.Text;
using CordSharp.Core.OAuth;
using CordSharp.Http;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

var builder = WebApplication.CreateSlimBuilder(args);
builder.WebHost.UseUrls("http://127.0.0.1:0");
await using var app = builder.Build();
var privateKey = new Ed25519PrivateKeyParameters(new SecureRandom());
int calls = 0;
app.MapDiscordInteractions("/interactions", Convert.ToHexString(privateKey.GeneratePublicKey().GetEncoded()), (interaction, _) =>
{
    calls++;
    return Task.FromResult(new DiscordInteractionResponse(4, new { content = interaction.Data?.Name }));
});
await app.StartAsync();
using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
await CheckRequest("""{"type":1}""", HttpStatusCode.OK, "\"type\":1");
await CheckRequest("""{"type":2,"data":{"name":"ping"}}""", HttpStatusCode.OK, "\"content\":\"ping\"");
await CheckRequest("""{"type":2}""", HttpStatusCode.Unauthorized, tamper: true);
await CheckRequest("""{"type":2}""", HttpStatusCode.Unauthorized, stale: true);
await CheckRequest("{", HttpStatusCode.BadRequest);
Require(calls == 1, "verified dispatch only");

var oauthStub = new OAuthStub();
using var oauth = new DiscordOAuthClient(42, "private-secret", oauthStub);
var authorization = oauth.BeginAuthorization(new Uri("https://example.test/oauth"), new[] { "identify" });
Require(authorization.AuthorizationUri.Query.Contains("code_challenge_method=S256"), "PKCE challenge");
try
{
    await oauth.CompleteAuthorizationAsync(authorization, "code", authorization.State, "https://example.test");
    throw new Exception("Unexpected issuer accepted.");
}
catch (ArgumentException) { }

var token = await oauth.CompleteAuthorizationAsync(authorization, "code", authorization.State, "https://discord.com");
Require(token.AccessToken == "sample" && oauthStub.Form?.Contains("code_verifier=") == true, "OAuth exchange");
try
{
    await oauth.CompleteAuthorizationAsync(authorization, "code", authorization.State, "https://discord.com");
    throw new Exception("Authorization was reused.");
}
catch (ArgumentException) { }
await oauth.RefreshAsync("refresh");
Require(oauthStub.Form?.Contains("grant_type=refresh_token") == true, "OAuth refresh");
await oauth.RevokeAsync("sample");
Require(oauthStub.Path?.EndsWith("/oauth2/token/revoke") == true, "OAuth revocation");
Console.WriteLine("Signed HTTP and OAuth integration checks passed.");

async Task CheckRequest(string body, HttpStatusCode expected, string? fragment = null, bool tamper = false, bool stale = false)
{
    string timestamp = DateTimeOffset.UtcNow.AddMinutes(stale ? -10 : 0).ToUnixTimeSeconds().ToString();
    byte[] data = Encoding.UTF8.GetBytes(timestamp + body);
    var signer = new Ed25519Signer();
    signer.Init(true, privateKey);
    signer.BlockUpdate(data, 0, data.Length);
    using var request = new HttpRequestMessage(HttpMethod.Post, "/interactions")
    {
        Content = new StringContent(tamper ? body + " " : body, Encoding.UTF8, "application/json")
    };
    request.Headers.Add("X-Signature-Timestamp", timestamp);
    request.Headers.Add("X-Signature-Ed25519", Convert.ToHexString(signer.GenerateSignature()));
    using var response = await client.SendAsync(request);
    Require(response.StatusCode == expected, $"signed HTTP status {expected}");
    if (fragment != null) Require((await response.Content.ReadAsStringAsync()).Contains(fragment), "callback response");
}

static void Require(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Check failed: {name}");
}

sealed class OAuthStub : HttpMessageHandler
{
    public string? Form { get; private set; }
    public string? Path { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Path = request.RequestUri!.AbsolutePath;
        Form = await request.Content!.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"access_token":"sample","refresh_token":"refresh","expires_in":3600}""", Encoding.UTF8, "application/json")
        };
    }
}
