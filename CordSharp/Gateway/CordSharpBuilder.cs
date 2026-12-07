// =============================================================================
//  CordSharpBuilder.cs — Enterprise Fluent Configuration Engine
//  Target Runtime  : .NET 8 / .NET 9
//  Namespace       : CordSharp.Core
// =============================================================================

using System;
using CordSharp.Core.Gateway;

namespace CordSharp.Core
{
    /// <summary>
    /// Encapsulates the configuration logic and dependency initialization pipeline for CordSharp.
    /// </summary>
    public sealed class CordSharpBuilder
    {
        private readonly CordSharpOptions _options = new();

        /// <summary>
        /// Supplies the authentication credentials required to interface with the Discord cloud.
        /// </summary>
        public CordSharpBuilder WithToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                throw new ArgumentException("Discord token allocation boundary cannot be null or white space.", nameof(token));

            _options.Token = token.Trim();
            return this;
        }

        /// <summary>
        /// Registers the specific prefix pattern used to intercept modular text commands.
        /// </summary>
        public CordSharpBuilder WithPrefix(string prefix)
        {
            if (string.IsNullOrWhiteSpace(prefix))
                throw new ArgumentException("Command prefix trigger rule cannot be empty.", nameof(prefix));

            _options.Prefix = prefix;
            return this;
        }

        /// <summary>
        /// Enables discrete cluster division to horizontally scale packet distribution streams.
        /// </summary>
        public CordSharpBuilder WithSharding(int shardId, int totalShards)
        {
            if (shardId < 0 || totalShards <= 0 || shardId >= totalShards)
                throw new ArgumentOutOfRangeException(nameof(shardId), "Invalid cluster scaling metrics assigned to current shard state.");

            _options.Shard = new[] { shardId, totalShards };
            return this;
        }

        /// <summary>
        /// Dictates whether the framework's native zero-allocation console draw telemetry stays online.
        /// </summary>
        public CordSharpBuilder ToggleDefaultLogging(bool enabled)
        {
            _options.EnableDefaultLogging = enabled;
            return this;
        }

        /// <summary>
        /// Validates structural integrity metrics and materializes a fully configured operational gateway instance.
        /// </summary>
        public CordSharpBuilder WithMessageCacheSize(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _options.MessageCacheSize = capacity;
            return this;
        }

        public CordSharpBuilder WithIntents(GatewayIntents intents) => WithIntents((int)intents);

        public CordSharpBuilder WithIntents(int intents)
        {
            if (intents < 0) throw new ArgumentOutOfRangeException(nameof(intents));
            _options.Intents = intents;
            return this;
        }

        public CordSharpGatewayClient Build()
        {
            if (string.IsNullOrWhiteSpace(_options.Token))
                throw new InvalidOperationException("Failed to compile infrastructure context: Token matrix state was never assigned.");

            var gateway = new CordSharpGatewayClient(_options.Token, _options.EnableDefaultLogging, _options.MessageCacheSize);
            gateway.Prefix = _options.Prefix;
            gateway.Intents = _options.Intents;
            gateway.Shard = _options.Shard;

            return gateway;
        }

        /// <summary>
        /// Inner configuration state container to avoid cross-namespace reference fragmentation.
        /// </summary>
        private sealed class CordSharpOptions
        {
            public int MessageCacheSize { get; set; } = 1000;
            public int Intents { get; set; } = 1;
            public string Token { get; set; } = string.Empty;
            public string Prefix { get; set; } = "!";
            public int[] Shard { get; set; } = new[] { 0, 1 };
            public bool EnableDefaultLogging { get; set; } = true;
        }
    }
}
