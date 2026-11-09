using System.Text.Json;

namespace OllamaLib.Models
{
    /// <summary>
    /// モデルが要求したツールの呼び出し（応答の <c>message.tool_calls</c> の 1 要素）。
    /// </summary>
    /// <param name="Name">呼び出すツールの名前</param>
    /// <param name="Arguments">引数（JSON のオブジェクト。モデルが引数を付けなかった場合は空のオブジェクト）</param>
    public sealed record ToolCall(string Name, JsonElement Arguments)
    {
        /// <summary>
        /// 呼び出しの ID（応答の <c>tool_calls[].id</c>。Ollama が付けない場合は null）。
        /// 実行結果を <see cref="ChatMessage.ToolResult(ToolCall, string)"/> で返すときに、どの呼び出しの結果かを示すために使う。
        /// </summary>
        public string? Id { get; init; }
    }
}
