namespace OllamaLib.Models
{
    /// <summary>
    /// チャットメッセージの役割。
    /// </summary>
    public enum ChatRole
    {
        /// <summary>システムプロンプト。</summary>
        System,

        /// <summary>ユーザーの発言。</summary>
        User,

        /// <summary>モデル（アシスタント）の応答。</summary>
        Assistant,

        /// <summary>ツールの実行結果（<see cref="ChatMessage.ToolName"/> に実行したツールの名前を入れる）。</summary>
        Tool,
    }

    /// <summary>
    /// チャットの 1 メッセージ（<c>POST /api/chat</c> の <c>messages</c> の 1 要素）。
    /// </summary>
    /// <param name="Role">役割</param>
    /// <param name="Content">本文</param>
    public sealed record ChatMessage(ChatRole Role, string Content)
    {
        /// <summary>
        /// モデルが要求したツールの呼び出し（<see cref="ChatRole.Assistant"/> のみ）。
        /// ツールを使った応答を続けて問い合わせるときに、モデルの応答をそのまま送り返すために使う。
        /// </summary>
        public IReadOnlyList<ToolCall>? ToolCalls { get; init; }

        /// <summary>実行したツールの名前（<see cref="ChatRole.Tool"/> のみ）。</summary>
        public string? ToolName { get; init; }

        /// <summary>実行結果を返す呼び出しの ID（<see cref="ChatRole.Tool"/> のみ。<see cref="ToolCall.Id"/>）。</summary>
        public string? ToolCallId { get; init; }

        /// <summary>
        /// ツールの呼び出しを含むモデルの応答を表すメッセージを作る（続けて問い合わせるときに送り返す用）。
        /// </summary>
        /// <param name="result">ツールの呼び出しを含む応答</param>
        public static ChatMessage FromToolCallResult(ChatResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            return new ChatMessage(ChatRole.Assistant, result.Content) { ToolCalls = result.ToolCalls };
        }

        /// <summary>
        /// ツールの実行結果を表すメッセージを作る。
        /// </summary>
        /// <param name="toolName">実行したツールの名前</param>
        /// <param name="content">実行結果（エラーの場合はその内容）</param>
        public static ChatMessage ToolResult(string toolName, string content)
        {
            ArgumentNullException.ThrowIfNull(toolName);
            ArgumentNullException.ThrowIfNull(content);
            return new ChatMessage(ChatRole.Tool, content) { ToolName = toolName };
        }

        /// <summary>
        /// ツールの呼び出しに対する実行結果を表すメッセージを作る（ツールの名前と呼び出しの ID を引き継ぐ）。
        /// 同じツールを 1 回の応答で複数回呼ばれた場合も、どの呼び出しの結果かをモデルが区別できる。
        /// </summary>
        /// <param name="call">モデルが要求したツールの呼び出し</param>
        /// <param name="content">実行結果（エラーの場合はその内容）</param>
        public static ChatMessage ToolResult(ToolCall call, string content)
        {
            ArgumentNullException.ThrowIfNull(call);
            ArgumentNullException.ThrowIfNull(content);
            return new ChatMessage(ChatRole.Tool, content) { ToolName = call.Name, ToolCallId = call.Id };
        }
    }
}
