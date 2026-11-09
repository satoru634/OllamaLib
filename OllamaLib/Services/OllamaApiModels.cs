using System.Text.Json;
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

        /// <summary>モデルに渡すツール（渡さない場合は null にして送らない）。</summary>
        [JsonPropertyName("tools")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<ToolDto>? Tools { get; set; }
    }

    /// <summary>ツールの定義（<c>tools</c> の 1 要素）。</summary>
    internal sealed class ToolDto
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "function";

        [JsonPropertyName("function")]
        public ToolFunctionDto Function { get; set; } = new ToolFunctionDto();
    }

    /// <summary>ツールの関数の定義。</summary>
    internal sealed class ToolFunctionDto
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string Description { get; set; } = string.Empty;

        /// <summary>引数の型（JSON Schema）。</summary>
        [JsonPropertyName("parameters")]
        public JsonElement Parameters { get; set; }
    }

    /// <summary>ツールの呼び出し（<c>message.tool_calls</c> の 1 要素。リクエスト・レスポンス共通）。</summary>
    internal sealed class ToolCallDto
    {
        /// <summary>呼び出しの ID（Ollama が付けない場合・ない場合は送らない）。</summary>
        [JsonPropertyName("id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Id { get; set; }

        [JsonPropertyName("function")]
        public ToolCallFunctionDto? Function { get; set; }
    }

    /// <summary>呼び出す関数と引数。</summary>
    internal sealed class ToolCallFunctionDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        /// <summary>引数（JSON のオブジェクト）。</summary>
        [JsonPropertyName("arguments")]
        public JsonElement Arguments { get; set; }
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

        /// <summary>ツールの呼び出し（assistant のみ。ない場合は送らない）。</summary>
        [JsonPropertyName("tool_calls")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<ToolCallDto>? ToolCalls { get; set; }

        /// <summary>実行したツールの名前（tool のみ。ない場合は送らない）。</summary>
        [JsonPropertyName("tool_name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ToolName { get; set; }

        /// <summary>実行結果を返す呼び出しの ID（tool のみ。ない場合は送らない）。</summary>
        [JsonPropertyName("tool_call_id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ToolCallId { get; set; }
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

    /// <summary><c>POST /api/show</c> のリクエスト。</summary>
    internal sealed class ShowRequestDto
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;
    }

    /// <summary><c>POST /api/show</c> のレスポンス（使う項目のみ）。</summary>
    internal sealed class ShowResponseDto
    {
        /// <summary>モデルの機能（古い Ollama では返らない）。</summary>
        [JsonPropertyName("capabilities")]
        public List<string?>? Capabilities { get; set; }
    }

    /// <summary>エラー時のレスポンス（<c>{"error": "..."}</c>）。</summary>
    internal sealed class ErrorResponseDto
    {
        [JsonPropertyName("error")]
        public string? Error { get; set; }
    }
}
