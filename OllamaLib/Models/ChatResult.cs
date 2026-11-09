namespace OllamaLib.Models
{
    /// <summary>
    /// チャットの応答結果。
    /// </summary>
    /// <param name="Content">
    /// 応答本文（思考部分を取り除き、前後の空白を除いたもの）。
    /// ツールの呼び出しがない場合は空にならない。ツールの呼び出しがある場合は空のことがある
    /// </param>
    /// <param name="Model">応答したモデル名</param>
    public sealed record ChatResult(string Content, string Model)
    {
        /// <summary>モデルが要求したツールの呼び出し（要求がなければ空）。</summary>
        public IReadOnlyList<ToolCall> ToolCalls { get; init; } = Array.Empty<ToolCall>();

        /// <summary>モデルがツールの呼び出しを要求したかどうか。</summary>
        public bool HasToolCalls => ToolCalls.Count > 0;
    }
}
