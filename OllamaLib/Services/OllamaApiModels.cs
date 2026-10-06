using System.Text.Json.Serialization;

namespace OllamaLib.Services
{
    // Ollama REST API の JSON に対応する内部用の型。公開 API には出さない。

    /// <summary><c>POST /api/chat</c> のリクエスト。</summary>
    internal sealed class ChatRequestDto
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("messages")]
        public List<MessageDto> Messages { get; set; } = new List<MessageDto>();

        [JsonPropertyName("stream")]
        public bool Stream { get; set; }
    }

    /// <summary>メッセージ（リクエスト・レスポンス共通）。</summary>
    internal sealed class MessageDto
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string? Content { get; set; }

        /// <summary>思考部分（受信はするが使わない）。</summary>
        [JsonPropertyName("thinking")]
        public string? Thinking { get; set; }
    }

    /// <summary><c>POST /api/chat</c> のレスポンス（ストリーミングなし）。</summary>
    internal sealed class ChatResponseDto
    {
        [JsonPropertyName("model")]
        public string? Model { get; set; }

        [JsonPropertyName("message")]
        public MessageDto? Message { get; set; }
    }

    /// <summary><c>GET /api/tags</c> のレスポンス。</summary>
    internal sealed class TagsResponseDto
    {
        [JsonPropertyName("models")]
        public List<ModelDto>? Models { get; set; }
    }

    /// <summary><c>GET /api/tags</c> のモデル 1 件。</summary>
    internal sealed class ModelDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("size")]
        public long Size { get; set; }

        [JsonPropertyName("modified_at")]
        public DateTimeOffset? ModifiedAt { get; set; }
    }

    /// <summary>エラー時のレスポンス（<c>{"error": "..."}</c>）。</summary>
    internal sealed class ErrorResponseDto
    {
        [JsonPropertyName("error")]
        public string? Error { get; set; }
    }
}
