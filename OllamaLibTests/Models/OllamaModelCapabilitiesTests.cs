using OllamaLib.Models;

namespace OllamaLibTests.Models
{
    public class OllamaModelCapabilitiesTests
    {
        [Fact]
        public void SupportsTools_WithTools_ReturnsTrue()
        {
            OllamaModelCapabilities capabilities = new OllamaModelCapabilities("qwen3", new[] { "completion", "tools", "thinking" });

            Assert.True(capabilities.SupportsTools);
            Assert.True(capabilities.Has("THINKING"));
            Assert.False(capabilities.Has("vision"));
        }

        [Fact]
        public void SupportsTools_WithoutTools_ReturnsFalse()
        {
            Assert.False(new OllamaModelCapabilities("gemma3:12b", new[] { "completion", "vision" }).SupportsTools);
            Assert.False(new OllamaModelCapabilities("old", Array.Empty<string>()).SupportsTools);
        }
    }
}
