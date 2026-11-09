using System.Text.Json;
using OllamaLib.Helpers;

namespace OllamaLibTests.Helpers
{
    public class ToolJsonTests
    {
        private static JsonElement Json(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }

        [Fact]
        public void NormalizeParameters_Undefined_ReturnsEmptyObjectSchema()
        {
            JsonElement result = ToolJson.NormalizeParameters(default);

            Assert.Equal("""{"type":"object","properties":{}}""", result.GetRawText());
        }

        [Fact]
        public void NormalizeParameters_Null_ReturnsEmptyObjectSchema()
        {
            JsonElement result = ToolJson.NormalizeParameters(Json("null"));

            Assert.Equal("object", result.GetProperty("type").GetString());
        }

        [Fact]
        public void NormalizeParameters_Schema_ReturnsAsIs()
        {
            string schema = """{"type":"object","properties":{"city":{"type":"string"}},"required":["city"]}""";

            Assert.Equal(schema, ToolJson.NormalizeParameters(Json(schema)).GetRawText());
        }

        [Fact]
        public void NormalizeArguments_Object_ReturnsAsIs()
        {
            Assert.Equal("""{"city":"東京"}""", ToolJson.NormalizeArguments(Json("""{"city":"東京"}""")).GetRawText());
        }

        [Fact]
        public void NormalizeArguments_StringContainingObject_ReturnsParsedObject()
        {
            JsonElement result = ToolJson.NormalizeArguments(Json("\"{\\\"city\\\":\\\"Tokyo\\\"}\""));

            Assert.Equal(JsonValueKind.Object, result.ValueKind);
            Assert.Equal("Tokyo", result.GetProperty("city").GetString());
        }

        [Theory]
        [InlineData("\"not json\"")]
        [InlineData("\"[1,2]\"")]
        [InlineData("null")]
        [InlineData("[1,2]")]
        [InlineData("42")]
        public void NormalizeArguments_NotObject_ReturnsEmptyObject(string json)
        {
            JsonElement result = ToolJson.NormalizeArguments(Json(json));

            Assert.Equal(JsonValueKind.Object, result.ValueKind);
            Assert.Empty(result.EnumerateObject());
        }

        [Fact]
        public void NormalizeArguments_Undefined_ReturnsEmptyObject()
        {
            Assert.Equal("{}", ToolJson.NormalizeArguments(default).GetRawText());
        }
    }
}
