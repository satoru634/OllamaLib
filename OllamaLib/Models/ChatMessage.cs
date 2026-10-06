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
    }

    /// <summary>
    /// チャットの 1 メッセージ（<c>POST /api/chat</c> の <c>messages</c> の 1 要素）。
    /// </summary>
    /// <param name="Role">役割</param>
    /// <param name="Content">本文</param>
    public sealed record ChatMessage(ChatRole Role, string Content);
}
