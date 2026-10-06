using System.Globalization;
using OllamaLib.Models;

namespace OllamaLib.Services
{
    /// <summary>
    /// Ollama REST API クライアント。アプリ側はこのインターフェース経由で利用し、テストではフェイクに差し替える。
    /// 各プロパティは利用中でも変更でき、変更後に開始したリクエストから反映される。
    /// </summary>
    public interface IOllamaClient : IDisposable
    {
        /// <summary>
        /// Ollama の URL（例: <c>http://localhost:11434/</c>）。末尾は必ず <c>/</c> になる。
        /// </summary>
        /// <exception cref="ArgumentException">http / https の絶対 URL でない値を設定した場合</exception>
        Uri BaseAddress { get; set; }

        /// <summary>1 リクエストあたりのタイムアウト。</summary>
        /// <exception cref="ArgumentOutOfRangeException">0 以下の値を設定した場合</exception>
        TimeSpan Timeout { get; set; }

        /// <summary>
        /// 例外メッセージの言語（日本語・英語。未対応の言語の場合は日本語）。
        /// </summary>
        /// <exception cref="ArgumentNullException">null を設定した場合</exception>
        CultureInfo Culture { get; set; }

        /// <summary>
        /// <c>POST /api/chat</c> で応答を取得する（ストリーミングなし、<c>think</c> パラメーターは指定しない）。
        /// 応答本文からは思考部分を取り除く。
        /// </summary>
        /// <param name="model">モデル名</param>
        /// <param name="messages">送信するメッセージ（システムプロンプト・会話履歴・今回の発言の順）</param>
        /// <param name="cancellationToken">キャンセルトークン（キャンセル時は <see cref="OperationCanceledException"/>）</param>
        /// <returns>応答結果（本文は空にならない）</returns>
        /// <exception cref="ArgumentException">モデル名が空、またはメッセージが空の場合</exception>
        /// <exception cref="OllamaException">接続失敗・タイムアウト・Ollama のエラー・空の応答など</exception>
        Task<ChatResult> ChatAsync(string model, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken = default);

        /// <summary>
        /// <c>GET /api/tags</c> でローカルにあるモデルの一覧を取得する。名前順（大文字小文字を区別しない）に並べて返す。
        /// </summary>
        /// <param name="cancellationToken">キャンセルトークン（キャンセル時は <see cref="OperationCanceledException"/>）</param>
        /// <exception cref="OllamaException">接続失敗・タイムアウト・Ollama のエラーなど</exception>
        Task<IReadOnlyList<OllamaModelInfo>> GetModelsAsync(CancellationToken cancellationToken = default);
    }
}
