namespace OllamaLib.Models
{
    /// <summary>
    /// チャットの応答結果。
    /// </summary>
    /// <param name="Content">応答本文（思考部分を取り除き、前後の空白を除いたもの。空にはならない）</param>
    /// <param name="Model">応答したモデル名</param>
    public sealed record ChatResult(string Content, string Model);
}
