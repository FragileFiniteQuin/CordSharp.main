using System;
using System.Buffers;
using System.Linq;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using CordSharp.Core.Models;

namespace CordSharp.Core.Gateway
{
    /// <summary>
    /// Represents the severity level of an emitted gateway log payload.
    /// </summary>
    public enum LogSeverity
    {
        Info,
        Warning,
        Error,
        Critical
    }

    /// <summary>
    /// High-performance, low-allocation asynchronous WebSocket listener for the Discord Gateway v10.
    /// </summary>
    public sealed partial class CordSharpGatewayClient : IAsyncDisposable
    {
        // GATEWAY OPCODES & CONSTANTS
        private const int OpDispatch = 0;
        private const int OpHeartbeat = 1;
        private const int OpIdentify = 2;
        private const int OpResume = 6;
        private const int OpReconnect = 7;
        private const int OpInvalidSession = 9;
        private const int OpHello = 10;
        private const int OpHeartbeatAck = 11;

        private const int InitialReceiveBufferSize = 8 * 1024;
        private const int MaxChannelCapacity = 4096;


        // INFRASTRUCTURE FIELDS
        private readonly string _token;
        private readonly Uri _gatewayUri;
        private Uri? _resumeUri;
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Completion => _completion.Task;
        public CordSharpClient RestClient { get; }
        public string Prefix { get; internal set; } = "!";
        private readonly CordSharpCache _cache;

        private readonly Channel<GatewaySocketFrame> _inboundChannel = Channel.CreateBounded<GatewaySocketFrame>(
            new BoundedChannelOptions(MaxChannelCapacity)
            {
                SingleWriter = true,
                SingleReader = true,
                FullMode = BoundedChannelFullMode.Wait
            });

        private readonly SemaphoreSlim _sendLock = new(1, 1);
        private readonly SemaphoreSlim _connectionLifecycleLock = new(1, 1);
        private readonly CancellationTokenSource _disposalCts = new();

        private ClientWebSocket _webSocket;
        private CancellationTokenSource? _heartbeatCts;
        private Task? _consumerTask;
        private readonly Channel<Func<Task>> _callbacks = Channel.CreateBounded<Func<Task>>(
            new BoundedChannelOptions(MaxChannelCapacity) { SingleWriter = true, SingleReader = true });
        private Task? _callbackTask;
        private Task? _producerTask;

        private volatile string? _sessionId;
        private long _lastSequence = -1;
        private int _heartbeatAckPending;
        private int _reconnectInProgress;
        private volatile bool _disposed;

        // UNIFIED ENTERPRISE EVENT MATRIX SURFACE & TERMINAL DESIGN

        /// <summary>Emitted when the Gateway engine records a diagnostic telemetry packet.</summary>
        public event Action<string, LogSeverity>? Logged;
        private static void ConsoleLogger(string message, LogSeverity severity)
        {
            Console.ResetColor();
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write($"[{DateTime.Now:HH:mm:ss}] ");

            switch (severity)
            {
                case LogSeverity.Info:
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.Write("INFO ");
                    break;
                case LogSeverity.Warning:
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.Write("WARN ");
                    break;
                case LogSeverity.Error:
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.Write("FAIL ");
                    break;
                case LogSeverity.Critical:
                    Console.BackgroundColor = ConsoleColor.Red;
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.Write("CRIT ");
                    break;
                default:
                    Console.ForegroundColor = ConsoleColor.Gray;
                    Console.Write("MISC ");
                    break;
            }

            Console.ResetColor();
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write(" | ");
            Console.ForegroundColor = ConsoleColor.White;
            Console.WriteLine(message);
            Console.ResetColor();
        }

        public event Func<DiscordUser, Task>? Ready;
        public event Func<GatewayDispatch, Task>? DispatchReceived;
        public event Func<DiscordPollVote, bool, Task>? PollVoteChanged;
        public event Func<DiscordMessage, Task>? MessageCreated;
        public event Func<DiscordMessage, Task>? MessageUpdated;
        public event Func<ulong, ulong, Task>? MessageDeleted;
        public event Func<DiscordInteraction, Task>? InteractionCreated;
        public event Func<ulong, DiscordGuildMember, Task>? GuildMemberAdded;
        public event Func<ulong, ulong, Task>? GuildMemberRemoved;
        public event Func<ulong, DiscordGuildMember, Task>? GuildMemberUpdated;
        public event Func<DiscordGuild, Task>? GuildUpdated;
        public event Func<ulong, bool, Task>? GuildDeleted;
        public event Func<ulong, IReadOnlyList<ulong>, Task>? MessagesBulkDeleted;

        // YENİ EKLENEN EVENTLER
        public event Func<DiscordChannel, string, Task>? ChannelStateUpdated;
        public event Func<JsonElement, Task>? VoiceStateUpdated;
        public event Func<DiscordVoiceServerUpdate, Task>? VoiceServerUpdated;
        public event Func<ulong, DiscordRole, string, Task>? GuildRoleUpdated;

        // NEW EVENTS
        public event Func<DiscordThread, string, Task>? ThreadStateUpdated;
        public event Func<DiscordInvite, string, Task>? InviteStateUpdated;
        public event Func<DiscordReaction, string, Task>? MessageReactionUpdated;
        public event Func<JsonElement, Task>? PresenceUpdated;
        public event Func<JsonElement, Task>? TypingStarted;

        public CordSharpCache Cache => _cache;
        public int[] Shard { get; set; } = new[] { 0, 1 };

        // SABİT INTENT HATASI DÜZELTİLDİ: Artık dışarıdan değiştirilebilir
        public int Intents { get; set; } = 1;

        // CONSTRUCTOR

        public CordSharpGatewayClient(string token) : this(token, true) { }

        internal CordSharpGatewayClient(string token, bool defaultLogging, int messageCacheSize = 1000)
        {
            if (string.IsNullOrWhiteSpace(token))
                throw new ArgumentException("Token cannot be null or empty.", nameof(token));

            _cache = new CordSharpCache(messageCacheSize);
            _token = token;
            RestClient = new CordSharpClient(token);
            if (defaultLogging) Logged += ConsoleLogger;
            _webSocket = CreateSocket();
            _gatewayUri = new Uri("wss://gateway.discord.gg/?v=10&encoding=json");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ClientWebSocket CreateSocket()
        {
            var socket = new ClientWebSocket();
            socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(30);
            return socket;
        }

        // CONNECTION LIFECYCLE MANAGEMENT

        public void UsePrefixCommands(CordSharp.Core.Commands.CommandService commands, IServiceProvider? services = null)
        {
            ArgumentNullException.ThrowIfNull(commands);
            MessageCreated += message => message.Author?.IsBot == true ? Task.CompletedTask :
                commands.ExecuteAsync(new CommandContext(message, RestClient), Prefix, services);
        }

        public async Task ConnectAsync()
        {
            ThrowIfDisposed();
            await _connectionLifecycleLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_producerTask != null) throw new InvalidOperationException("Gateway already started.");
                await OpenSocketAsync().ConfigureAwait(false);

                _callbackTask = Task.Run(() => DispatchCallbacksAsync(_disposalCts.Token));
                _consumerTask = Task.Run(() => ConsumeChannelAsync(_disposalCts.Token));
                StartProducer();
            }
            finally
            {
                _connectionLifecycleLock.Release();
            }
        }

        private async Task OpenSocketAsync()
        {
            using var connectTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(_disposalCts.Token);
            connectTimeoutCts.CancelAfter(TimeSpan.FromSeconds(10));

            try
            {
                await _webSocket.ConnectAsync(_sessionId is null ? _gatewayUri : _resumeUri ?? _gatewayUri, connectTimeoutCts.Token).ConfigureAwait(false);
                Logged?.Invoke("WS OPEN", LogSeverity.Info);
            }
            catch (Exception ex)
            {
                Logged?.Invoke($"WS FAIL | {ex.Message}", LogSeverity.Error);
                throw;
            }
        }

        // I/O PIPELINE & INGESTION

        private void StartProducer()
        {
            var socket = _webSocket;
            _producerTask = Task.Run(() => StartListeningAsync(socket, _disposalCts.Token));
        }

        private async Task StartListeningAsync(ClientWebSocket socket, CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested && socket.State == WebSocketState.Open)
                {
                    GatewaySocketFrame frame = default;
                    bool frameQueued = false;

                    try
                    {
                        frame = await ReceiveFullMessageAsync(socket, cancellationToken).ConfigureAwait(false);

                        if (!ReferenceEquals(socket, _webSocket)) return;
                        if (frame.Length == 0)
                        {
                            Logged?.Invoke($"WS CLOSED | Status: {socket.CloseStatus} | Reason: {socket.CloseStatusDescription}", LogSeverity.Warning);
                            var closeCode = (int?)socket.CloseStatus;
                            if (closeCode is 4004 or 4010 or 4011 or 4012 or 4013 or 4014)
                            {
                                _heartbeatCts?.Cancel();
                                _completion.TrySetException(new InvalidOperationException($"Discord Gateway closed ({closeCode}). Check credentials, intents and shard configuration."));
                                return;
                            }
                            if (closeCode is 4007 or 4009)
                            {
                                _sessionId = null;
                                Interlocked.Exchange(ref _lastSequence, -1);
                            }
                            break;
                        }

                        await _inboundChannel.Writer.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
                        frameQueued = true;
                    }
                    finally
                    {
                        if (!frameQueued && frame.Buffer is not null)
                        {
                            ArrayPool<byte>.Shared.Return(frame.Buffer);
                        }
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (_disposed || !ReferenceEquals(socket, _webSocket)) return;
                Logged?.Invoke($"STREAM CRASH | {ex.Message}", LogSeverity.Error);
                _ = TriggerReconnectAsync(preferResume: true);
                return;
            }

            if (!_disposed && ReferenceEquals(socket, _webSocket))
            {
                _ = TriggerReconnectAsync(preferResume: true);
            }
        }

        private static async Task<GatewaySocketFrame> ReceiveFullMessageAsync(ClientWebSocket socket, CancellationToken cancellationToken)
        {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(InitialReceiveBufferSize);
            int totalBytes = 0;

            try
            {
                while (true)
                {
                    if (totalBytes == buffer.Length) GrowBuffer(ref buffer);

                    var segment = buffer.AsMemory(totalBytes);
                    ValueWebSocketReceiveResult result = await socket.ReceiveAsync(segment, cancellationToken).ConfigureAwait(false);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        ArrayPool<byte>.Shared.Return(buffer);
                        return new GatewaySocketFrame(socket, null, 0);
                    }

                    totalBytes += result.Count;

                    if (result.EndOfMessage) return new GatewaySocketFrame(socket, buffer, totalBytes);
                }
            }
            catch
            {
                ArrayPool<byte>.Shared.Return(buffer);
                throw;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void GrowBuffer(ref byte[] buffer)
        {
            byte[] bigger = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
            Buffer.BlockCopy(buffer, 0, bigger, 0, buffer.Length);
            ArrayPool<byte>.Shared.Return(buffer);
            buffer = bigger;
        }

        private async Task ConsumeChannelAsync(CancellationToken cancellationToken)
        {
            var reader = _inboundChannel.Reader;
            try
            {
                while (await reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    while (reader.TryRead(out GatewaySocketFrame frame))
                    {
                        try
                        {
                            if (frame.Length > 0 && ReferenceEquals(frame.Socket, _webSocket))
                                await ProcessFrameAsync(frame).ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            Logged?.Invoke($"CONSUMER ERR | {ex.Message}", LogSeverity.Error);
                        }
                        finally
                        {
                            if (frame.Buffer is not null)
                                ArrayPool<byte>.Shared.Return(frame.Buffer);
                        }
                    }
                }
            }
            catch (OperationCanceledException) { }
        }

        // OPCODE DISPATCH & STATE ROUTING

        private async ValueTask ProcessFrameAsync(GatewaySocketFrame frame)
        {
            using JsonDocument document = JsonDocument.Parse(frame.Memory);
            JsonElement root = document.RootElement;

            int opcode = root.GetProperty("op"u8).GetInt32();

            if (root.TryGetProperty("s"u8, out JsonElement sequenceElement) && sequenceElement.ValueKind == JsonValueKind.Number)
            {
                UpdateLastSequence(sequenceElement.GetInt64());
            }

            switch (opcode)
            {
                case OpHello:
                    await HandleHelloAsync(root).ConfigureAwait(false);
                    break;
                case OpDispatch:
                    await HandleDispatchAsync(root).ConfigureAwait(false);
                    break;
                case OpHeartbeatAck:
                    Interlocked.Exchange(ref _heartbeatAckPending, 0);
                    break;
                case OpHeartbeat:
                    await SendHeartbeatAsync().ConfigureAwait(false);
                    break;
                case OpReconnect:
                    Logged?.Invoke("OP7 RECONNECT", LogSeverity.Info);
                    _ = TriggerReconnectAsync(preferResume: true);
                    break;
                case OpInvalidSession:
                    bool resumable = root.TryGetProperty("d"u8, out JsonElement dElement) && dElement.ValueKind == JsonValueKind.True;
                    if (!resumable)
                    {
                        Logged?.Invoke("OP9 INVALID", LogSeverity.Warning);
                        _sessionId = null;
                        Interlocked.Exchange(ref _lastSequence, -1);
                    }
                    _ = TriggerReconnectAsync(preferResume: resumable);
                    break;
            }
        }

        private void UpdateLastSequence(long newSequence)
        {
            long observed;
            do
            {
                observed = Interlocked.Read(ref _lastSequence);
                if (newSequence <= observed) return;
            }
            while (Interlocked.CompareExchange(ref _lastSequence, newSequence, observed) != observed);
        }

        private async Task HandleHelloAsync(JsonElement root)
        {
            JsonElement data = root.GetProperty("d"u8);
            int heartbeatIntervalMs = data.GetProperty("heartbeat_interval"u8).GetInt32();

            Interlocked.Exchange(ref _heartbeatAckPending, 0);
            StartHeartbeatLoop(heartbeatIntervalMs);

            if (_sessionId is not null && Interlocked.Read(ref _lastSequence) >= 0)
            {
                Logged?.Invoke("RESUME", LogSeverity.Info);
                await SendResumeAsync().ConfigureAwait(false);
            }
            else
            {
                Logged?.Invoke("IDENTIFY", LogSeverity.Info);
                _ = IdentifyWhenAvailableAsync(_webSocket, _heartbeatCts!.Token);
            }
        }


        private static readonly JsonSerializerOptions SnakeCaseOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static T? DeserializeElement<T>(JsonElement element, JsonSerializerOptions? options = null)
        {
            return element.Deserialize<T>(options);
        }

        // HEARTBEAT & CONNECTION HEALTH

        private void StartHeartbeatLoop(int intervalMilliseconds)
        {
            _heartbeatCts?.Cancel();
            _heartbeatCts?.Dispose();
            var cts = CancellationTokenSource.CreateLinkedTokenSource(_disposalCts.Token);
            _heartbeatCts = cts;

            double jitter = Random.Shared.NextDouble();
            int firstDelay = (int)(intervalMilliseconds * jitter);

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(firstDelay, cts.Token).ConfigureAwait(false);

                    while (!cts.Token.IsCancellationRequested && _webSocket.State == WebSocketState.Open)
                    {
                        if (Interlocked.Exchange(ref _heartbeatAckPending, 1) == 1)
                        {
                            Logged?.Invoke("ZOMBIE CONN", LogSeverity.Warning);
                            _ = TriggerReconnectAsync(preferResume: true);
                            return;
                        }

                        await SendHeartbeatAsync().ConfigureAwait(false);
                        await Task.Delay(intervalMilliseconds, cts.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    Logged?.Invoke($"HB ERR | {ex.Message}", LogSeverity.Error);
                }
            }, cts.Token);
        }

        private async Task SendHeartbeatAsync()
        {
            long? sequence = Interlocked.Read(ref _lastSequence) is >= 0 and var seq ? seq : null;
            var payload = new GatewayPayload
            {
                Opcode = OpHeartbeat,
                Data = sequence
            };

            await SendJsonAsync(payload).ConfigureAwait(false);
        }

        internal Func<CancellationToken, Task>? BeforeIdentify { get; init; }

        private async Task IdentifyWhenAvailableAsync(ClientWebSocket connection, CancellationToken cancellationToken)
        {
            try { await SendIdentifyAsync(connection, cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (ReferenceEquals(connection, _webSocket)) _completion.TrySetException(ex);
            }
        }

        private async Task SendIdentifyAsync(ClientWebSocket connection, CancellationToken cancellationToken)
        {
            if (BeforeIdentify != null) await BeforeIdentify(cancellationToken).ConfigureAwait(false);
            var payload = new GatewayPayload
            {
                Opcode = OpIdentify,
                Data = new
                {
                    token = _token,
                    intents = Intents,
                    properties = new
                    {
                        os = Environment.OSVersion.Platform.ToString(),
                        browser = "CordSharp",
                        device = "CordSharp"
                    },
                    shard = Shard
                }
            };

            await SendJsonAsync(payload, connection, cancellationToken).ConfigureAwait(false);
        }

        private async Task SendResumeAsync()
        {
            var payload = new GatewayPayload
            {
                Opcode = OpResume,
                Data = new GatewayResumeData
                {
                    Token = _token,
                    SessionId = _sessionId!,
                    Sequence = Interlocked.Read(ref _lastSequence)
                }
            };

            await SendJsonAsync(payload).ConfigureAwait(false);
        }

        public Task UpdateVoiceStateAsync(ulong guildId, ulong? channelId, bool selfMute = false,
            bool selfDeaf = false, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            if (_webSocket.State != WebSocketState.Open) throw new InvalidOperationException("The Gateway is disconnected.");
            return SendJsonAsync(new
            {
                op = 4,
                d = new { guild_id = guildId.ToString(), channel_id = channelId?.ToString(), self_mute = selfMute, self_deaf = selfDeaf }
            }, cancellationToken: cancellationToken);
        }

        private async Task SendJsonAsync<T>(T payload, ClientWebSocket? expectedSocket = null, CancellationToken cancellationToken = default)
        {
            var bufferWriter = new ArrayBufferWriter<byte>(1024);
            using (var writer = new Utf8JsonWriter(bufferWriter))
            {
                JsonSerializer.Serialize(writer, payload, SnakeCaseOptions);
            }

            await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if ((expectedSocket == null || ReferenceEquals(_webSocket, expectedSocket)) && _webSocket.State == WebSocketState.Open)
                {
                    await _webSocket.SendAsync(bufferWriter.WrittenMemory, WebSocketMessageType.Text, true, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                _sendLock.Release();
            }
        }

        private async Task TriggerReconnectAsync(bool preferResume)
        {
            if (_disposed || _completion.Task.IsCompleted) return;
            if (Interlocked.CompareExchange(ref _reconnectInProgress, 1, 0) != 0) return;

            try
            {
                await _connectionLifecycleLock.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (_disposed) return;
                    _heartbeatCts?.Cancel();
                    if (!preferResume)
                    {
                        _sessionId = null;
                        Interlocked.Exchange(ref _lastSequence, -1);
                    }
                    SafeAbortSocket(_webSocket);
                    _webSocket.Dispose();
                    _webSocket = CreateSocket();

                    const int maxAttempts = 8;
                    for (int attempt = 1; attempt <= maxAttempts; attempt++)
                    {
                        try
                        {
                            await OpenSocketAsync().ConfigureAwait(false);
                            break;
                        }
                        catch (Exception) when (attempt < maxAttempts)
                        {
                            int delaySeconds = Math.Min(30, (int)Math.Pow(2, attempt));
                            double jitterMs = new Random().NextDouble() * 500;
                            Logged?.Invoke($"RETRY {attempt}/{maxAttempts} | {delaySeconds}s", LogSeverity.Warning);
                            await Task.Delay(TimeSpan.FromSeconds(delaySeconds) + TimeSpan.FromMilliseconds(jitterMs), _disposalCts.Token).ConfigureAwait(false);

                            _webSocket.Dispose();
                            _webSocket = CreateSocket();
                        }

                    }

                    StartProducer();
                }
                finally
                {
                    _connectionLifecycleLock.Release();
                }
            }
            catch (OperationCanceledException) when (_disposed) { }
            catch (Exception ex) { _completion.TrySetException(ex); }
            finally
            {
                Interlocked.Exchange(ref _reconnectInProgress, 0);
            }
        }

        private static void SafeAbortSocket(ClientWebSocket socket)
        {
            try { socket.Abort(); } catch { }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CordSharpGatewayClient));
        }

        private readonly struct GatewaySocketFrame
        {
            public GatewaySocketFrame(ClientWebSocket socket, byte[]? buffer, int length)
            {
                Socket = socket;
                Buffer = buffer;
                Length = length;
            }

            public ClientWebSocket Socket { get; }
            public byte[]? Buffer { get; }
            public int Length { get; }
            public ReadOnlyMemory<byte> Memory => Buffer is null ? ReadOnlyMemory<byte>.Empty : Buffer.AsMemory(0, Length);
        }

        // DISPOSAL & CLEANUP

        public async ValueTask DisposeAsync()
        {
            if (_disposed) return;

            _disposed = true;
            _completion.TrySetResult();
            _disposalCts.Cancel();
            await _connectionLifecycleLock.WaitAsync().ConfigureAwait(false);
            _connectionLifecycleLock.Release();
            _heartbeatCts?.Cancel();
            _inboundChannel.Writer.TryComplete();
            _callbacks.Writer.TryComplete();

            try
            {
                if (_producerTask is not null) await _producerTask.ConfigureAwait(false);
                if (_consumerTask is not null) await _consumerTask.ConfigureAwait(false);
                if (_callbackTask is not null) await _callbackTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logged?.Invoke($"DISPOSE ERR | {ex.Message}", LogSeverity.Error);
            }

            while (_inboundChannel.Reader.TryRead(out var frame))
                if (frame.Buffer is not null) ArrayPool<byte>.Shared.Return(frame.Buffer);
            SafeAbortSocket(_webSocket);
            _webSocket.Dispose();
            _disposalCts.Dispose();
            _heartbeatCts?.Dispose();
            RestClient.Dispose();
            _sendLock.Dispose();
            _connectionLifecycleLock.Dispose();

            Logged?.Invoke("TERMINATED", LogSeverity.Info);
        }
    }
}
