namespace OllamaLib.Models
{
    /// <summary>
    /// ローカルにあるモデルの情報（<c>GET /api/tags</c> の 1 要素）。
    /// </summary>
    /// <param name="Name">モデル名（例: <c>gemma3:12b</c>）</param>
    /// <param name="Size">サイズ（バイト）</param>
    /// <param name="ModifiedAt">最終更新日時</param>
    public sealed record OllamaModelInfo(string Name, long Size, DateTimeOffset? ModifiedAt);
}
