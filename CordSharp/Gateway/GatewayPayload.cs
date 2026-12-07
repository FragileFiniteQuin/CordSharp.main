// =============================================================================
//  GatewayPayload.cs — Structural Infrastructure Payload Models for CordSharp
//  Target Runtime  : .NET 8 / .NET 9
//  Namespace       : CordSharp.Core.Gateway
//  Author          : CordSharp Architecture Team
//  Version         : 2.5.3
// =============================================================================

using System;
using System.Text.Json.Serialization;

namespace CordSharp.Core.Gateway
{
    /// <summary>
    /// Represents a generic inbound or outbound Gateway transaction object layout.
    /// </summary>
    public class GatewayPayload
    {
        [JsonPropertyName("op")]
        public int Opcode { get; set; }

        [JsonPropertyName("d")]
        public object? Data { get; set; }

        [JsonPropertyName("s")]
        public int? SequenceNumber { get; set; }

        [JsonPropertyName("t")]
        public string? EventName { get; set; }
    }

    /// <summary>
    /// High-performance internal layout representing a managed raw socket frame chunk.
    /// </summary>
    public readonly struct GatewayFrame
    {
        /// <summary>
        /// Gets the rented underlying array memory pool buffer pointer context.
        /// </summary>
        public byte[]? Buffer { get; }

        /// <summary>
        /// Gets the logical valid payload size length ceiling bound constraint.
        /// </summary>
        public int Length { get; }

        /// <summary>
        /// Initializes a new high-performance data packet tracking abstraction element.
        /// </summary>
        public GatewayFrame(byte[]? buffer, int length)
        {
            Buffer = buffer;
            Length = length;
        }

        /// <summary>
        /// Provides a zero-allocation sliced memory viewport over the underlying pooled track context.
        /// </summary>
        public ReadOnlyMemory<byte> Memory => Buffer is null ? ReadOnlyMemory<byte>.Empty : Buffer.AsMemory(0, Length);
    }

    /// <summary>
    /// Concrete structural model mapping configurations required to execute a session state resume trigger.
    /// </summary>
    public sealed class GatewayResumeData
    {
        [JsonPropertyName("token")]
        public string Token { get; set; } = string.Empty;

        [JsonPropertyName("session_id")]
        public string SessionId { get; set; } = string.Empty;

        [JsonPropertyName("seq")]
        public long Sequence { get; set; }
    }
}