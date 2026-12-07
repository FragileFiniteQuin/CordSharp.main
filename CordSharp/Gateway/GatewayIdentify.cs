using System.Text.Json.Serialization;

namespace CordSharp.Core.Gateway
{
    public class GatewayIdentify
    {
        [JsonPropertyName("token")]
        public string Token { get; set; } = string.Empty;

        [JsonPropertyName("properties")]
        public IdentifyProperties Properties { get; set; } = new();

        [JsonPropertyName("intents")]
        public int Intents { get; set; }
    }

    public class IdentifyProperties
    {
        [JsonPropertyName("os")]
        public string Os { get; set; } = "windows";

        [JsonPropertyName("browser")]
        public string Browser { get; set; } = "CordSharp";

        [JsonPropertyName("device")]
        public string Device { get; set; } = "CordSharp";
    }
}