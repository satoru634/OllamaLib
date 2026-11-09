using System.Text.Json;

namespace OllamaLib.Models
{
    /// <summary>
    /// モデルに渡すツールの定義（<c>POST /api/chat</c> の <c>tools</c> の 1 要素。種類は <c>function</c>）。
    /// </summary>
    /// <param name="Name">ツールの名前（モデルはこの名前で呼び出す）</param>
    /// <param name="Description">ツールの説明（モデルがツールを使うかどうかの判断に使う）</param>
    /// <param name="Parameters">
    /// 引数の型（JSON Schema のオブジェクト）。未設定（<see cref="JsonValueKind.Undefined"/>）または null の場合は、引数のないツールとして送る
    /// </param>
    public sealed record ToolDefinition(string Name, string Description, JsonElement Parameters = default);
}
