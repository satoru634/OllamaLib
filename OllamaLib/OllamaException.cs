namespace OllamaLib
{
    /// <summary>
    /// <see cref="OllamaException"/> の原因の種類。利用側はこれを見て、利用者に返すメッセージを選ぶ（利用側の仕様 2.8）。
    /// </summary>
    public enum OllamaErrorKind
    {
        /// <summary>Ollama に接続できない（未起動、URL の誤りなど）。</summary>
        ConnectionFailed,

        /// <summary>応答が時間内に返らなかった。</summary>
        Timeout,

        /// <summary>指定したモデルが見つからない（HTTP 404）。</summary>
        ModelNotFound,

        /// <summary>Ollama がエラーを返した（HTTP 4xx / 5xx）。</summary>
        ServerError,

        /// <summary>応答を解釈できなかった（JSON の形式が想定外など）。</summary>
        InvalidResponse,

        /// <summary>応答本文が空だった（思考部分を取り除いた結果、空になった場合を含む）。</summary>
        EmptyResponse,
    }

    /// <summary>
    /// OllamaLib が外部に公開する例外。HTTP 通信などに由来する例外は <see cref="Exception.InnerException"/> に格納する。
    /// </summary>
    public class OllamaException : Exception
    {
        /// <summary>原因の種類。</summary>
        public OllamaErrorKind Kind { get; }

        /// <summary>HTTP ステータスコード（HTTP の応答を受け取れた場合のみ）。</summary>
        public int? StatusCode { get; }

        /// <summary>
        /// 原因の種類とメッセージを指定して初期化する。
        /// </summary>
        /// <param name="kind">原因の種類</param>
        /// <param name="message">エラーメッセージ</param>
        /// <param name="innerException">原因となった例外</param>
        /// <param name="statusCode">HTTP ステータスコード</param>
        public OllamaException(OllamaErrorKind kind, string message, Exception? innerException = null, int? statusCode = null)
            : base(message, innerException)
        {
            Kind = kind;
            StatusCode = statusCode;
        }
    }
}
