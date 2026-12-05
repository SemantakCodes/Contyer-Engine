using System.Text.Json.Serialization;

namespace Contyer.CLI
{
    public sealed class SceneModel
    {
        [JsonPropertyName("scene")]
        public string Scene { get; set; } = "projectile";

        [JsonPropertyName("width")]
        public int Width { get; set; } = 1280;

        [JsonPropertyName("height")]
        public int Height { get; set; } = 720;

        [JsonPropertyName("fps")]
        public int Fps { get; set; } = 30;

        [JsonPropertyName("durationSec")]
        public double DurationSec { get; set; } = 6.0;

        [JsonPropertyName("params")]
        public Dictionary<string, double> Params { get; set; } = new Dictionary<string, double>();

        public int TotalFrames => (int)Math.Round(DurationSec * Fps);
    }
}
