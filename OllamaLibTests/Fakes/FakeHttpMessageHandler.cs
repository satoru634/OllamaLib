using System.Net;
using System.Text;

namespace OllamaLibTests.Fakes
{
    /// <summary>
    /// 実際の通信を行わず、指定した処理で応答を返すテスト用の HTTP ハンドラー。
    /// 受け取ったリクエストの URI・メソッド・本文を記録する。
    /// </summary>
    public sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

        /// <summary>受け取ったリクエスト（URI・メソッド・本文）の記録。</summary>
        public List<(Uri? Uri, HttpMethod Method, string? Body)> Requests { get; } = new();

        public FakeHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        /// <summary>常に指定したステータスと本文（JSON）を返すハンドラーを作る。</summary>
        public static FakeHttpMessageHandler Returns(HttpStatusCode statusCode, string body)
        {
            return new FakeHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            }));
        }

        /// <summary>常に指定した例外を投げるハンドラーを作る。</summary>
        public static FakeHttpMessageHandler Throws(Exception exception)
        {
            return new FakeHttpMessageHandler((_, _) => Task.FromException<HttpResponseMessage>(exception));
        }

        /// <summary>キャンセルされるまで応答を返さないハンドラーを作る。</summary>
        public static FakeHttpMessageHandler NeverResponds()
        {
            return new FakeHttpMessageHandler(async (_, ct) =>
            {
                await Task.Delay(System.Threading.Timeout.Infinite, ct);
                throw new InvalidOperationException("到達しない");
            });
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.RequestUri, request.Method, body));
            return await _responder(request, cancellationToken);
        }
    }
}
