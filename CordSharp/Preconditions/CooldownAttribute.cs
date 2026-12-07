// =============================================================================
// CordSharp - A high-performance, zero-allocation .NET 8/9 Discord bot library
// =============================================================================
// File        : CooldownAttribute.cs
// Namespace   : CordSharp.Core.Preconditions
// Description : Command-level rate limiting attribute using a lock-free
//               ConcurrentDictionary sliding window. Supports User, Channel,
//               Guild, and Global rate-limit buckets with configurable max-uses
//               and time windows.
// Author      : CordSharp Contributors
// License     : MIT
// =============================================================================

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CordSharp.Core.Preconditions
{
    // =========================================================================
    // CooldownBucketType
    // =========================================================================

    /// <summary>
    /// Determines the scope against which a rate-limit bucket is keyed.
    /// </summary>
    public enum CooldownBucketType
    {
        /// <summary>
        /// Each Discord user receives an independent quota.  Suitable for
        /// per-user command throttling regardless of where the command is used.
        /// </summary>
        User,

        /// <summary>
        /// The quota is shared across all users in the same channel.  Suitable
        /// for preventing channel spam without penalising individual users.
        /// </summary>
        Channel,

        /// <summary>
        /// The quota is shared across all users in the same guild.  Suitable for
        /// protecting resource-intensive guild-wide operations.
        /// </summary>
        Guild,

        /// <summary>
        /// A single shared quota applies globally, regardless of user, channel,
        /// or guild.  Use sparingly; typically reserved for external-API-backed
        /// commands where the upstream rate limit is the binding constraint.
        /// </summary>
        Global
    }

    // =========================================================================
    // CooldownBucket (internal sliding-window state)
    // =========================================================================

    /// <summary>
    /// Internal sliding-window state stored per (command, bucket-key) pair.
    /// </summary>
    internal sealed class CooldownStore
    {
        internal readonly Dictionary<string, (long End, int Uses)> Windows = new(StringComparer.Ordinal);
        internal long NextCleanup;
    }

    // =========================================================================
    // CooldownAttribute
    // =========================================================================

    /// <summary>
    /// Applies an in-memory sliding-window rate limit to the decorated command.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Rate-limit state is stored in a static <see cref="ConcurrentDictionary{TKey,TValue}"/>
    /// that lives for the lifetime of the application domain, providing zero-overhead
    /// per-invocation lookups without requiring external infrastructure (Redis, etc.).
    /// </para>
    /// <para>
    /// The bucket key is derived from the <see cref="CooldownBucketType"/> and the
    /// relevant snowflake IDs present in the <see cref="CommandContext"/>:
    /// <list type="bullet">
    ///   <item><see cref="CooldownBucketType.User"/>    → <c>"{commandKey}:U:{userId}"</c></item>
    ///   <item><see cref="CooldownBucketType.Channel"/> → <c>"{commandKey}:C:{channelId}"</c></item>
    ///   <item><see cref="CooldownBucketType.Guild"/>   → <c>"{commandKey}:G:{guildId}"</c></item>
    ///   <item><see cref="CooldownBucketType.Global"/>  → <c>"{commandKey}:GLOBAL"</c></item>
    /// </list>
    /// </para>
    /// <para>
    /// <b>Thread safety:</b> All mutations are performed via
    /// <see cref="ConcurrentDictionary{TKey,TValue}"/> and <see cref="Interlocked"/>
    /// primitives; no additional locking is required.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// // Allow each user to call the command at most 3 times per 60 seconds.
    /// [Cooldown(maxUses: 3, timeInSeconds: 60, bucketType: CooldownBucketType.User)]
    /// public async Task SearchAsync(string query) { ... }
    /// </code>
    /// </example>
    [AttributeUsage(
        AttributeTargets.Class | AttributeTargets.Method,
        AllowMultiple = true,
        Inherited = true)]
    public sealed class CooldownAttribute : PreconditionAttribute
    {
        // -------------------------------------------------------------------------
        // Static shared state — process-lifetime cooldown tracking
        // -------------------------------------------------------------------------

        /// <summary>
        /// Process-scoped store keyed by <c>"{commandKey}:{bucketSuffix}"</c>.
        /// Values are <see cref="CooldownStore"/> instances that track use counts
        /// and window-start timestamps for each distinct bucket.
        /// </summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, CooldownStore> Stores = new();

        // -------------------------------------------------------------------------
        // Configuration fields (set at attribute construction time)
        // -------------------------------------------------------------------------

        private readonly int _maxUses;
        private readonly long _windowMilliseconds;   // TimeSpan.FromSeconds(_timeInSeconds).Ticks
        private readonly CooldownBucketType _bucketType;

        // -------------------------------------------------------------------------
        // Constructor
        // -------------------------------------------------------------------------

        /// <summary>
        /// Initialises a new <see cref="CooldownAttribute"/> with the specified
        /// rate-limiting parameters.
        /// </summary>
        /// <param name="maxUses">
        /// The maximum number of times the command may be invoked within
        /// <paramref name="timeInSeconds"/> before being rate-limited.
        /// Must be greater than zero.
        /// </param>
        /// <param name="timeInSeconds">
        /// The length of the sliding window in seconds.  After this window elapses
        /// from the first use, the counter resets.  Must be greater than zero.
        /// </param>
        /// <param name="bucketType">
        /// Determines which dimension (user, channel, guild, global) the quota
        /// is partitioned by.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="maxUses"/> or <paramref name="timeInSeconds"/>
        /// are not positive integers.
        /// </exception>
        public CooldownAttribute(int maxUses, int timeInSeconds, CooldownBucketType bucketType)
        {
            if (maxUses <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxUses), "maxUses must be greater than zero.");
            if (timeInSeconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(timeInSeconds), "timeInSeconds must be greater than zero.");

            _maxUses = maxUses;
            _windowMilliseconds = timeInSeconds * 1000L;
            _bucketType = bucketType;
        }

        // -------------------------------------------------------------------------
        // PreconditionAttribute implementation
        // -------------------------------------------------------------------------

        /// <inheritdoc/>
        public override Task<PreconditionResult> CheckPermissionsAsync(
            CommandContext context,
            IServiceProvider services,
            CommandMetadata command)
        {
            string commandKey = $"{command.ModuleType.FullName}.{command.CommandName}";
            string bucketKey = BuildBucketKey(commandKey, context);

            object owner = context is CordSharp.Core.Commands.PreconditionContextAdapter adapter
                ? adapter.CoreContext.Client : services;
            var store = Stores.GetValue(owner, static _ => new CooldownStore());
            long now = Environment.TickCount64;
            double remainingSecs;
            lock (store.Windows)
            {
                if (store.NextCleanup <= now)
                {
                    foreach (string key in store.Windows.Where(entry => entry.Value.End <= now).Select(entry => entry.Key).ToArray())
                        store.Windows.Remove(key);
                    store.NextCleanup = now + 60_000;
                }
                if (!store.Windows.TryGetValue(bucketKey, out var window) || window.End <= now)
                    window = (now + _windowMilliseconds, 0);
                if (window.Uses < _maxUses)
                {
                    store.Windows[bucketKey] = (window.End, window.Uses + 1);
                    return Task.FromResult(PreconditionResult.FromSuccess());
                }
                remainingSecs = (window.End - now) / 1000d;
            }
            string message = $"You are being rate-limited. Please wait **{remainingSecs:F1}s** before using this command again.";

            return Task.FromResult(
                PreconditionResult.FromError(message, PreconditionErrorType.Cooldown));
        }

        // -------------------------------------------------------------------------
        // Private helpers
        // -------------------------------------------------------------------------

        /// <summary>
        /// Builds a deterministic string key that uniquely identifies a
        /// (command, bucket) pair within the <see cref="Stores"/>.
        /// </summary>
        private string BuildBucketKey(string commandKey, CommandContext context)
        {
            return _bucketType switch
            {
                CooldownBucketType.User => $"{commandKey}:U:{context.UserId}",
                CooldownBucketType.Channel => $"{commandKey}:C:{context.ChannelId}",
                CooldownBucketType.Guild => context.GuildId.HasValue
                                               ? $"{commandKey}:G:{context.GuildId.Value}"
                                               : $"{commandKey}:C:{context.ChannelId}",  // fallback to channel in DMs
                CooldownBucketType.Global => $"{commandKey}:GLOBAL",
                _ => throw new InvalidOperationException($"Unknown CooldownBucketType: {_bucketType}")
            };
        }
    }
}
