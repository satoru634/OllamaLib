namespace OllamaLib.Models
{
    /// <summary>
    /// モデルの機能（<c>POST /api/show</c> の <c>capabilities</c>）。
    /// </summary>
    /// <param name="Model">モデル名</param>
    /// <param name="Capabilities">
    /// 機能の名前の一覧（例: <c>completion</c>・<c>tools</c>・<c>vision</c>・<c>thinking</c>）。
    /// 機能の一覧を返さない古い Ollama の場合は空
    /// </param>
    public sealed record OllamaModelCapabilities(string Model, IReadOnlyList<string> Capabilities)
    {
        /// <summary>ツールに対応していることを表す機能の名前。</summary>
        public const string ToolsCapability = "tools";

        /// <summary>モデルがツールに対応しているかどうか。</summary>
        public bool SupportsTools => Has(ToolsCapability);

        /// <summary>
        /// 指定した機能を持つかどうかを返す（大文字・小文字を区別しない）。
        /// </summary>
        /// <param name="capability">機能の名前</param>
        public bool Has(string capability)
        {
            return Capabilities.Contains(capability, StringComparer.OrdinalIgnoreCase);
        }
    }
}
