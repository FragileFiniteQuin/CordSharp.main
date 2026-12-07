using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CordSharp.Core.Models;

namespace CordSharp.Core.Gateway
{
    /// <summary>
    /// High-performance orchestrator for managing multiple Gateway connections (Shards)
    /// required for large-scale Discord bots (2,500+ servers).
    /// </summary>
    public sealed class CordSharpShardedClient : IAsyncDisposable
    {
        private readonly string _token;
        private readonly SemaphoreSlim _identifyLock = new(1, 1);
        private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false });
        private readonly Dictionary<int, long> _nextIdentify = new();
        private int _remaining;
        private int _concurrency;
        private long _resetAt;
        private int _started;
        private readonly int _intents;
        private CordSharpGatewayClient[]? _shards;
        
        // Unified Event Surface
        public event Action<int, string, LogSeverity>? Logged;
        public event Func<int, DiscordUser, Task>? Ready;
        public event Func<DiscordMessage, Task>? MessageCreated;
        public event Func<int, GatewayDispatch, Task>? DispatchReceived;
        public event Func<DiscordPollVote, bool, Task>? PollVoteChanged;
        public event Func<DiscordMessage, Task>? MessageUpdated;
        public event Func<ulong, ulong, Task>? MessageDeleted;
        public event Func<DiscordInteraction, Task>? InteractionCreated;
        public event Func<ulong, DiscordGuildMember, Task>? GuildMemberAdded;
        public event Func<ulong, ulong, Task>? GuildMemberRemoved;
        public event Func<DiscordChannel, string, Task>? ChannelStateUpdated;
        public event Func<JsonElement, Task>? VoiceStateUpdated;
        public event Func<DiscordVoiceServerUpdate, Task>? VoiceServerUpdated;
        public event Func<ulong, DiscordRole, string, Task>? GuildRoleUpdated;
        public event Func<DiscordThread, string, Task>? ThreadStateUpdated;
        public event Func<DiscordInvite, string, Task>? InviteStateUpdated;
        public event Func<DiscordReaction, string, Task>? MessageReactionUpdated;
        public event Func<JsonElement, Task>? PresenceUpdated;
        public event Func<JsonElement, Task>? TypingStarted;
        public event Func<ulong, DiscordGuildMember, Task>? GuildMemberUpdated;
        public event Func<DiscordGuild, Task>? GuildUpdated;
        public event Func<ulong, bool, Task>? GuildDeleted;
        public event Func<ulong, IReadOnlyList<ulong>, Task>? MessagesBulkDeleted;

        public IReadOnlyCollection<CordSharpGatewayClient> Shards => _shards ?? Array.Empty<CordSharpGatewayClient>();

        public CordSharpShardedClient(string token, int intents = 1)
        {
            if (string.IsNullOrWhiteSpace(token))
                throw new ArgumentException("Token cannot be null or empty.", nameof(token));
            _token = token;
            _intents = intents;
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bot", token);
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("DiscordBot (https://github.com/FragileFiniteQuin/CordSharp.main, 1.0.0)");
        }

        /// <summary>
        /// Starts the Sharded Client. If shardCount is null, it automatically fetches
        /// the recommended shard count from the /gateway/bot endpoint.
        /// </summary>
        public async Task StartAsync(int? shardCount = null)
        {
            if (Interlocked.Exchange(ref _started, 1) != 0) throw new InvalidOperationException("Shard client already started.");
            try { await StartShardsAsync(shardCount).ConfigureAwait(false); }
            catch
            {
                if (_shards != null)
                {
                    foreach (var shard in _shards)
                        if (shard != null) await shard.DisposeAsync().ConfigureAwait(false);
                    _shards = null;
                }
                Volatile.Write(ref _started, 0);
                throw;
            }
        }

        private async Task StartShardsAsync(int? shardCount)
        {
            int recommended = await RefreshSessionLimitAsync(CancellationToken.None).ConfigureAwait(false);
            int totalShards = shardCount ?? recommended;
            
            // Discord API requires a minimum of 1 shard, obviously.
            if (totalShards < 1) totalShards = 1;

            _shards = new CordSharpGatewayClient[totalShards];

            Logged?.Invoke(-1, $"Starting orchestrator with {totalShards} total shards.", LogSeverity.Info);

            for (int i = 0; i < totalShards; i++)
            {
                int shardId = i;
                var shard = new CordSharpGatewayClient(_token)
                {
                    Shard = new[] { i, totalShards },
                    Intents = _intents,
                    BeforeIdentify = cancellationToken => ReserveIdentifyAsync(shardId, cancellationToken)
                };

                // Bind shard events to the unified orchestrator events
                shard.Logged += (msg, sev) => Logged?.Invoke(shardId, msg, sev);
                shard.Ready += (user) => NotifyAsync(Ready, subscriber => subscriber(shardId, user));
                shard.MessageCreated += (msg) => NotifyAsync(MessageCreated, subscriber => subscriber(msg));
                shard.MessageUpdated += (msg) => NotifyAsync(MessageUpdated, subscriber => subscriber(msg));
                shard.MessageDeleted += (cid, mid) => NotifyAsync(MessageDeleted, subscriber => subscriber(cid, mid));
                shard.InteractionCreated += (inter) => NotifyAsync(InteractionCreated, subscriber => subscriber(inter));
                shard.GuildMemberAdded += (gid, mem) => NotifyAsync(GuildMemberAdded, subscriber => subscriber(gid, mem));
                shard.GuildMemberRemoved += (gid, uid) => NotifyAsync(GuildMemberRemoved, subscriber => subscriber(gid, uid));
                shard.ChannelStateUpdated += (chan, state) => NotifyAsync(ChannelStateUpdated, subscriber => subscriber(chan, state));
                shard.VoiceStateUpdated += (v) => NotifyAsync(VoiceStateUpdated, subscriber => subscriber(v));
                shard.VoiceServerUpdated += update => NotifyAsync(VoiceServerUpdated, subscriber => subscriber(update));
                shard.GuildRoleUpdated += (gid, r, s) => NotifyAsync(GuildRoleUpdated, subscriber => subscriber(gid, r, s));
                shard.ThreadStateUpdated += (t, a) => NotifyAsync(ThreadStateUpdated, subscriber => subscriber(t, a));
                shard.InviteStateUpdated += (i, a) => NotifyAsync(InviteStateUpdated, subscriber => subscriber(i, a));
                shard.MessageReactionUpdated += (mr, a) => NotifyAsync(MessageReactionUpdated, subscriber => subscriber(mr, a));
                shard.PresenceUpdated += (p) => NotifyAsync(PresenceUpdated, subscriber => subscriber(p));
                shard.TypingStarted += (ts) => NotifyAsync(TypingStarted, subscriber => subscriber(ts));

                shard.GuildMemberUpdated += (guild, member) => NotifyAsync(GuildMemberUpdated, subscriber => subscriber(guild, member));
                shard.GuildUpdated += guild => NotifyAsync(GuildUpdated, subscriber => subscriber(guild));
                shard.GuildDeleted += (guild, unavailable) => NotifyAsync(GuildDeleted, subscriber => subscriber(guild, unavailable));
                shard.MessagesBulkDeleted += (channel, ids) => NotifyAsync(MessagesBulkDeleted, subscriber => subscriber(channel, ids));
                if (DispatchReceived != null)
                    shard.DispatchReceived += dispatch => NotifyAsync(DispatchReceived, subscriber => subscriber(shardId, dispatch));
                shard.PollVoteChanged += (vote, added) => NotifyAsync(PollVoteChanged, subscriber => subscriber(vote, added));
                _shards[i] = shard;
            }

            // Discord has a strict connection rate limit per max_concurrency 
            // (usually 1 per 5 seconds for normal bots).
            // This is a naive but extremely safe startup loop.
            for (int i = 0; i < _shards.Length; i++)
            {
                Logged?.Invoke(i, "Connecting shard...", LogSeverity.Info);
                await _shards[i].ConnectAsync().ConfigureAwait(false);
                
            }
        }

        private async Task NotifyAsync<T>(T? handlers, Func<T, Task> invoke) where T : Delegate
        {
            if (handlers == null) return;
            foreach (T handler in handlers.GetInvocationList())
            {
                try { await invoke(handler).ConfigureAwait(false); }
                catch (Exception ex) { Logged?.Invoke(-1, $"Shard event handler failed: {ex.Message}", LogSeverity.Error); }
            }
        }

        private async Task<int> RefreshSessionLimitAsync(CancellationToken cancellationToken)
        {
            using var response = await _http.GetAsync("https://discord.com/api/v10/gateway/bot", cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false));
            var limit = doc.RootElement.GetProperty("session_start_limit");
            _remaining = limit.GetProperty("remaining").GetInt32();
            _concurrency = Math.Max(1, limit.GetProperty("max_concurrency").GetInt32());
            _resetAt = Environment.TickCount64 + Math.Max(1000L, limit.GetProperty("reset_after").GetInt64());
            return doc.RootElement.GetProperty("shards").GetInt32();
        }

        private async Task ReserveIdentifyAsync(int shardId, CancellationToken cancellationToken)
        {
            while (true)
            {
                long delay;
                await _identifyLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    if (Environment.TickCount64 >= _resetAt)
                        await RefreshSessionLimitAsync(cancellationToken).ConfigureAwait(false);
                    int bucket = shardId % _concurrency;
                    long now = Environment.TickCount64;
                    _nextIdentify.TryGetValue(bucket, out long next);
                    delay = (_remaining == 0 ? _resetAt : next) - now;
                    if (delay <= 0 && _remaining > 0)
                    {
                        _remaining--;
                        _nextIdentify[bucket] = now + 5100;
                        return;
                    }
                }
                finally { _identifyLock.Release(); }
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Max(1, delay)), cancellationToken).ConfigureAwait(false);
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_shards != null)
            {
                foreach (var shard in _shards)
                {
                    if (shard != null) await shard.DisposeAsync().ConfigureAwait(false);
                }
            }
            _http.Dispose();
        }
    }
}
