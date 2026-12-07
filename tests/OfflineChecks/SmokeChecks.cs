using System.Net;
using System.Text.Json;
using CordSharp.Core;
using CordSharp.Core.Gateway;
using CordSharp.Core.Models;

internal static class SmokeChecks
{
    internal static async Task RunAsync(InteractionService commands)
    {
        var handler = new StubHandler();
        using var rest = new CordSharpClient("offline-test", handler);
        var schema = JsonSerializer.SerializeToElement(commands.ExportApplicationCommandSchemas().Single());
        Check(schema.GetProperty("options")[0].GetProperty("type").GetInt32() == 4, "integer option schema");
        var interaction = JsonSerializer.Deserialize<DiscordInteraction>(
            """{"id":"1","application_id":"2","type":2,"token":"offline-callback","data":{"name":"cordsharp-ping","options":[{"name":"number","type":4,"value":42}]}}""")!;
        var context = new CommandContext(interaction, rest);
        await commands.ExecuteInteractionAsync(context, interaction.Data!.Name);
        Check(context.HasResponded && handler.LastPath == "/api/v10/interactions/1/offline-callback/callback", "interaction acknowledgement");
        Check(handler.LastBody.GetProperty("data").GetProperty("content").GetString() == "Pong! 42", "typed command response");
        Check(handler.LastBody.GetProperty("data").GetProperty("flags").GetInt32() == 64, "ephemeral response");
        commands.RegisterModule<PermissionProbe>();
        var gated = new DiscordInteraction
        {
            Id = 9, ApplicationId = 2, Token = "offline", Type = 2, GuildId = 7,
            Member = new DiscordGuildMember { Permissions = "16" }, AppPermissions = 16,
            Data = new InteractionData { Name = "permission-test" }
        };
        var allowed = new CommandContext(gated, rest);
        await commands.ExecuteInteractionAsync(allowed, gated.Data.Name);
        Check(allowed.HasResponded, "guild member and app permissions");
        gated.AppPermissions = 0;
        var denied = new CommandContext(gated, rest);
        await commands.ExecuteInteractionAsync(denied, gated.Data.Name);
        Check(!denied.HasResponded, "missing bot permission blocked");
        gated.AppPermissions = 16;
        gated.Member.Permissions = "0";
        denied = new CommandContext(gated, rest);
        await commands.ExecuteInteractionAsync(denied, gated.Data.Name);
        Check(!denied.HasResponded, "missing member permission blocked");
        commands.RegisterModule<CommandProbe>();
        var memberMenu = JsonSerializer.Deserialize<DiscordInteraction>(
            """{"id":"4","type":2,"token":"offline","data":{"name":"Inspect","type":2,"target_id":"12","resolved":{"users":{"12":{"id":"12","username":"test-user"}}}}}""")!;
        await commands.ExecuteInteractionAsync(new CommandContext(memberMenu, rest), "Inspect");
        Check(handler.LastBody.GetProperty("data").GetProperty("content").GetString() == "test-user", "user context menu");
        var query = JsonSerializer.Deserialize<DiscordInteraction>(
            """{"id":"5","type":4,"token":"offline","data":{"name":"lookup","options":[{"type":3,"name":"word","value":"pi","focused":true}]}}""")!;
        commands.AutocompleteAsync = (_, _, option) => Task.FromResult<IReadOnlyList<CordSharp.Core.Commands.CommandChoice>>(
            new[] { new CordSharp.Core.Commands.CommandChoice("ping", option.Value.GetString()!) });
        await commands.ExecuteInteractionAsync(new CommandContext(query, rest), "lookup");
        Check(handler.LastBody.GetProperty("type").GetInt32() == 8 &&
            handler.LastBody.GetProperty("data").GetProperty("choices")[0].GetProperty("value").GetString() == "pi", "autocomplete callback");
        var deferred = new CommandContext(memberMenu, rest);
        await deferred.DeferAsync(true);
        Check(handler.LastBody.GetProperty("type").GetInt32() == 5, "deferred acknowledgement");
        try { await deferred.RespondAsync("again"); throw new Exception("Expected duplicate acknowledgement rejection."); }
        catch (InvalidOperationException) { Check(deferred.HasResponded, "duplicate acknowledgement rejected"); }

        await rest.UnmuteUserAsync(10, 20);
        Check(handler.LastBody.GetProperty("communication_disabled_until").ValueKind == JsonValueKind.Null, "timeout removal");
        handler.Fail = true;
        try
        {
            await rest.SendInteractionResponseAsync(1, "offline-callback", 4, "test");
            throw new InvalidOperationException("Expected HTTP failure.");
        }
        catch (CordSharpRestException ex)
        {
            Check(ex.StatusCode == HttpStatusCode.Forbidden && !ex.Message.Contains("offline-callback"), "redacted REST error");
        }
        handler.Fail = false;
        handler.RetryOnce = true;
        await rest.SendMessageAsync(1, "retry");
        Check(!handler.RetryOnce && handler.LastBody.GetProperty("content").GetString() == "retry", "429 retry");
        var builder = new DiscordMessageBuilder().WithAllowedMentions(DiscordAllowedMentions.None)
            .AddActionRow(new DiscordActionRow().AddButton(new DiscordButton { Style = 1, Label = "OK", CustomId = "ok" }));
        await rest.SendComplexMessageAsync(1, builder);
        var button = handler.LastBody.GetProperty("components")[0].GetProperty("components")[0];
        Check(button.GetProperty("custom_id").GetString() == "ok" && !button.TryGetProperty("$type", out _), "Discord button wire format");
        Check(handler.LastBody.GetProperty("allowed_mentions").GetProperty("parse").GetArrayLength() == 0, "mention suppression");
        var cache = new CordSharpCache(2);
        foreach (string id in new[] { "1", "1", "2" }) cache.AddMessage(new DiscordMessage { IdString = id });
        Check(cache.TryGetMessage(1, out _), "edited message retention");
        cache.AddMessage(new DiscordMessage { IdString = "3" });
        Check(!cache.TryGetMessage(1, out _) && cache.TryGetMessage(3, out _), "bounded FIFO eviction");
        await CheckRecentApiAsync(rest, handler);
        handler.NextJson = """{"audit_log_entries":[{"id":"12","action_type":72,"user_id":"8"}],"users":[]}""";
        var log = await rest.GetGuildAuditLogAsync(7, before: 13, actionType: 72);
        Check(log?.AuditLogEntries.Single().Id == "12" && handler.LastUri!.Query == "?limit=50&before=13&action_type=72", "typed audit log");
        handler.NextJson = """{"id":"19","type":1,"token":"webhook-test-secret"}""";
        var webhook = await rest.CreateWebhookAsync(5, "Test");
        Check(webhook?.Id == "19" && !webhook.ToString().Contains("webhook-test-secret"), "typed webhook and masked display");
        handler.NextJson = """{"id":"50","guild_id":"7","name":"Example","entity_type":3}""";
        await rest.CreateExternalScheduledEventAsync(7, "Example", "Online", DateTimeOffset.UtcNow.AddHours(1), DateTimeOffset.UtcNow.AddHours(2));
        Check(handler.LastBody.GetProperty("entity_metadata").GetProperty("location").GetString() == "Online" &&
            handler.LastBody.GetProperty("privacy_level").GetInt32() == 2, "external scheduled event payload");
        handler.NextJson = """{"threads":[{"id":"52"}],"members":[],"has_more":false}""";
        var threads = await rest.GetArchivedThreadsAsync(5, privateThreads: true);
        Check(threads?.Threads.Single().Id == "52" && handler.LastPath!.EndsWith("/threads/archived/private"), "typed archived threads");
        handler.ExhaustNextMessageBucket = true;
        await rest.SendMessageAsync(100, "first");
        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
        await rest.SendMessageAsync(101, "other channel", deadline.Token);
        try
        {
            await rest.SendMessageAsync(100, "same channel", deadline.Token);
            throw new Exception("Expected the exhausted channel to wait.");
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            Check(handler.LastPath!.EndsWith("/channels/101/messages"), "rate limits isolated by major resource");
        }
        Console.WriteLine("Offline bot checks passed.");
    }

    private static async Task CheckRecentApiAsync(CordSharpClient rest, StubHandler handler)
    {
        handler.NextJson = """{"permissions":"4503599627370496"}""";
        var bits = await rest.GetChannelMemberPermissionsAsync(5, 6, applyImplicit: false);
        Check(bits == 1UL << 52 && handler.LastUri!.PathAndQuery.EndsWith("/channels/5/permissions/member/6?implicit=false"), "Discord-computed permissions");
        var layout = new DiscordMessageBuilder().WithLayout(new DiscordContainer
        {
            Components = new DiscordComponent[] { new DiscordTextDisplay { Content = "Hello V2" }, new DiscordSeparator() }
        });
        await rest.SendComplexMessageAsync(5, layout);
        Check(handler.LastBody.GetProperty("flags").GetInt32() == 32768 &&
            handler.LastBody.GetProperty("components")[0].GetProperty("components")[0].GetProperty("content").GetString() == "Hello V2",
            "Components V2 layout and flag");
        var interaction = new DiscordInteraction { Id = 8, Token = "offline" };
        await new CommandContext(interaction, rest).RespondAsync(layout, ephemeral: true);
        Check(handler.LastBody.GetProperty("data").GetProperty("flags").GetInt32() == 32832, "ephemeral Components V2 callback");
        try { layout.WithContent("legacy").BuildPayload(); throw new Exception("Expected mixed-layout rejection."); }
        catch (InvalidOperationException) { Check(true, "mixed layout rejected"); }

        var context = new CommandContext(interaction, rest);
        await context.ShowModalAsync("feedback", "Feedback", new DiscordLabel
        {
            Label = "Add a file",
            Component = new DiscordFileUpload { CustomId = "files", FileTypes = new[] { ".pdf" } }
        });
        var upload = handler.LastBody.GetProperty("data").GetProperty("components")[0].GetProperty("component");
        Check(upload.GetProperty("type").GetInt32() == 19 && upload.GetProperty("file_types")[0].GetString() == ".pdf", "modal file upload payload");
        var submitted = JsonSerializer.Deserialize<InteractionData>(
            """{"components":[{"type":18,"component":{"type":19,"custom_id":"files","values":["123"]}}]}""")!;
        Check(submitted.TryGetModalField("files", out var field) &&
            field.GetProperty("values")[0].GetString() == "123", "modal submission field lookup");

        handler.NextJson = """{"users":[{"id":"123","username":"voter"}]}""";
        var voters = await rest.GetPollAnswerVotersAsync(5, 7, 1, after: 100);
        Check(voters.Single().Id == 123 && handler.LastUri!.Query == "?limit=25&after=100", "poll voter pagination");
        handler.NextJson = """{"items":[{"pinned_at":"2026-12-06T10:00:00Z","message":{"id":"7"}}],"has_more":true}""";
        var pins = await rest.GetChannelPinsAsync(5);
        Check(pins is { HasMore: true } && pins.Items.Single().Message.Id == 7, "current pins response");
        await rest.AddInviteTargetUsersAsync("code", new[] { 123UL });
        Check(handler.LastPath!.EndsWith("/invites/code/target-users/bulk-add") &&
            handler.LastBody.GetProperty("user_ids")[0].GetString() == "123", "targeted invite updates");
        using var response = await rest.ExecuteApiAsync(DiscordApi.InviteResolve,
            new Dictionary<string, string> { ["code"] = "slash/value" },
            new Dictionary<string, string> { ["guild_scheduled_event_id"] = "a&b" });
        Check(handler.LastUri!.PathAndQuery.EndsWith("/invites/slash%2Fvalue?guild_scheduled_event_id=a%26b"), "catalog path and query encoding");
        try
        {
            using var unexpected = await rest.ExecuteApiAsync(DiscordApi.InviteResolve, new Dictionary<string, string> { ["code"] = ".." });
            throw new Exception("Expected invalid path rejection.");
        }
        catch (ArgumentException) { Check(true, "catalog rejects dot segments"); }

        var message = JsonSerializer.Deserialize<DiscordMessage>(
            """{"id":"7","actor":{"id":"4"},"embeds":[{"type":"audio","audio":{"url":"https://example.test/audio.ogg"},"flags":16}],"attachments":[{"id":"9","flags":64}]}""")!;
        Check(message.Actor?.Id == 4 && message.Embeds[0].Audio?.Url != null &&
            message.Attachments[0].Flags.HasFlag(DiscordMediaFlags.ContainsGoreContent), "message actor and media flags");
        Check(JsonSerializer.Deserialize<DiscordChannel>("""{"flags":131072}""")!.IsObfuscated, "obfuscated channel flag");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException($"Failed: {name}");
        Console.WriteLine($"PASS {name}");
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public Uri? LastUri { get; private set; }
        public string? LastPath => LastUri?.AbsolutePath;
        public string? NextJson { get; set; }
        public JsonElement LastBody { get; private set; }
        public bool Fail { get; set; }
        public bool RetryOnce { get; set; }
        public bool ExhaustNextMessageBucket { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastUri = request.RequestUri;
            if (request.Content != null)
                LastBody = JsonSerializer.Deserialize<JsonElement>(await request.Content.ReadAsStringAsync(cancellationToken));
            if (RetryOnce)
            {
                RetryOnce = false;
                return new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                {
                    Content = new StringContent("""{"retry_after":0.01,"global":true}""")
                };
            }
            if (NextJson is { } json)
            {
                NextJson = null;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };
            }
            var response = new HttpResponseMessage(Fail ? HttpStatusCode.Forbidden : HttpStatusCode.NoContent);
            if (ExhaustNextMessageBucket)
            {
                ExhaustNextMessageBucket = false;
                response.Headers.Add("X-RateLimit-Bucket", "message-bucket");
                response.Headers.Add("X-RateLimit-Remaining", "0");
                response.Headers.Add("X-RateLimit-Reset-After", "30");
            }
            return response;
        }
    }
}

public sealed class PermissionProbe : CordSharp.Core.Commands.ModuleBase
{
    [CordSharp.Core.Commands.SlashCommand("permission-test", "Offline permission check")]
    [CordSharp.Core.Preconditions.RequireUserPermission(CordSharp.Core.Preconditions.DiscordPermission.ManageChannels)]
    [CordSharp.Core.Preconditions.RequireBotPermission(CordSharp.Core.Preconditions.DiscordPermission.ManageChannels)]
    public Task ExecuteAsync() => Context.RespondAsync("Allowed");
}

public sealed class CommandProbe : CordSharp.Core.Commands.ModuleBase
{
    [CordSharp.Core.Commands.ContextMenu("Inspect", CordSharp.Core.Commands.ContextMenuType.User)]
    public Task InspectAsync(DiscordUser user) => Context.RespondAsync(user.Username);

    [CordSharp.Core.Commands.SlashCommand("lookup", "Offline autocomplete")]
    public Task LookupAsync([CordSharp.Core.Commands.Autocomplete] string word) => Context.RespondAsync(word);
}
