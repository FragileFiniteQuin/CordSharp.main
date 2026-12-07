using System.Text.Json.Serialization;

namespace CordSharp.Core.Gateway
{
    public class GatewayHello
    {
        [JsonPropertyName("heartbeat_interval")]
        public int HeartbeatInterval { get; set; }
    }
}