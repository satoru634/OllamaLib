using System.Globalization;
using System.Net;
using System.Text.Json;
using OllamaLib;
using OllamaLib.Models;
using OllamaLib.Services;
using OllamaLibTests.Fakes;

namespace OllamaLibTests.Services
{
    public class OllamaClientTests
    {
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        private static readonly IReadOnlyList<ChatMessage> SampleMessages = new[]
        {
            new ChatMessage(ChatRole.System, "あなたはアシスタントです。"),
            new ChatMessage(ChatRole.User, "たろう: こんにちは"),
            new ChatMessage(ChatRole.Assistant, "こんにちは！"),
            new ChatMessage(ChatRole.User, "たろう: 元気？"),
        };

        /// <summary>Ollama 0.35.1 の実際の応答をもとにしたチャット応答。</summary>
        private static string ChatResponse(string content, string model = "gemma3:12b", string? thinking = null)
        {
            var message = thinking == null
                ? (object)new { role = "assistant", content }
                : new { role = "assistant", content, thinking };
            return JsonSerializer.Serialize(new { model, created_at = "2026-10-06T12:30:01Z", message, done = true, done_reason = "stop" });
        }

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        // ── 初期値・プロパティ ───────────────────────────────────────────────

        [Fact]
        public void Constructor_Defaults()
        {
            using OllamaClient client = new OllamaClient();

            Assert.Equal(new Uri("http://localhost:11434/"), client.BaseAddress);
            Assert.Equal(TimeSpan.FromSeconds(300), client.Timeout);
            Assert.Equal("ja", client.Culture.Name);
        }

        [Theory]
        [InlineData("http://localhost:11434", "http://localhost:11434/")]
        [InlineData("http://192.168.0.10:11434/", "http://192.168.0.10:11434/")]
        [InlineData("https://example.com/ollama", "https://example.com/ollama/")]
        public void BaseAddress_NormalizesTrailingSlash(string input, string expected)
        {
            using OllamaClient client = new OllamaClient(new Uri(input));

            Assert.Equal(expected, client.BaseAddress.AbsoluteUri);
        }

        [Theory]
        [InlineData("ftp://localhost:11434/")]
        [InlineData("file:///C:/ollama")]
        public void Constructor_NonHttpUrl_Throws(string input)
        {
            Assert.Throws<ArgumentException>(() => new OllamaClient(new Uri(input)));
        }

        [Fact]
        public void BaseAddress_SetInvalid_ThrowsWithLocalizedMessage()
        {
            using OllamaClient client = new OllamaClient(culture: English);

            ArgumentException ex = Assert.Throws<ArgumentException>(() => client.BaseAddress = new Uri("ftp://localhost/"));

            Assert.StartsWith("The Ollama URL is invalid.", ex.Message);
        }

        [Theory]
        [InlineData("http://localhost:11434", true, "http://localhost:11434/")]
        [InlineData("  https://example.com/ollama  ", true, "https://example.com/ollama/")]
        [InlineData("localhost:11434", false, null)]
        [InlineData("ftp://localhost", false, null)]
        [InlineData("not a url", false, null)]
        [InlineData("", false, null)]
        [InlineData(null, false, null)]
        public void TryCreateBaseAddress_Cases(string? text, bool expectedResult, string? expectedUri)
        {
            bool result = OllamaClient.TryCreateBaseAddress(text, out Uri? uri);

            Assert.Equal(expectedResult, result);
            Assert.Equal(expectedUri, uri?.AbsoluteUri);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void Timeout_SetZeroOrNegative_Throws(int seconds)
        {
            using OllamaClient client = new OllamaClient();

            Assert.Throws<ArgumentOutOfRangeException>(() => client.Timeout = TimeSpan.FromSeconds(seconds));
        }

        [Fact]
        public void Culture_SetNull_Throws()
        {
            using OllamaClient client = new OllamaClient();

            Assert.Throws<ArgumentNullException>(() => client.Culture = null!);
        }

        // ── ChatAsync: リクエスト ───────────────────────────────────────────

        [Fact]
        public async Task ChatAsync_SendsExpectedRequest()
        {
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("元気です"));
            using OllamaClient client = new OllamaClient(new Uri("http://ollama-host:11434"), handler: handler);

            await client.ChatAsync("gemma3:12b", SampleMessages, Ct);

            var request = Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("http://ollama-host:11434/api/chat", request.Uri?.AbsoluteUri);

            using JsonDocument json = JsonDocument.Parse(request.Body!);
            JsonElement root = json.RootElement;
            Assert.Equal("gemma3:12b", root.GetProperty("model").GetString());
            Assert.False(root.GetProperty("stream").GetBoolean());
            Assert.False(root.TryGetProperty("think", out _));

            JsonElement[] messages = root.GetProperty("messages").EnumerateArray().ToArray();
            Assert.Equal(new[] { "system", "user", "assistant", "user" }, messages.Select(m => m.GetProperty("role").GetString()));
            Assert.Equal("たろう: 元気？", messages[3].GetProperty("content").GetString());
        }

        [Fact]
        public async Task ChatAsync_BaseAddressChanged_UsesNewAddressForNextRequest()
        {
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("ok"));
            using OllamaClient client = new OllamaClient(handler: handler);

            await client.ChatAsync("m", SampleMessages, Ct);
            client.BaseAddress = new Uri("http://other-host:8080");
            await client.ChatAsync("m", SampleMessages, Ct);

            Assert.Equal("http://localhost:11434/api/chat", handler.Requests[0].Uri?.AbsoluteUri);
            Assert.Equal("http://other-host:8080/api/chat", handler.Requests[1].Uri?.AbsoluteUri);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public async Task ChatAsync_EmptyModel_ThrowsArgumentException(string model)
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("x")));

            await Assert.ThrowsAsync<ArgumentException>(() => client.ChatAsync(model, SampleMessages, Ct));
        }

        [Fact]
        public async Task ChatAsync_EmptyMessages_ThrowsArgumentExceptionWithLocalizedMessage()
        {
            using OllamaClient client = new OllamaClient(culture: English, handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("x")));

            ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(() => client.ChatAsync("m", Array.Empty<ChatMessage>(), Ct));

            Assert.StartsWith("No messages were specified.", ex.Message);
        }

        // ── ChatAsync: 正常応答 ──────────────────────────────────────────────

        [Fact]
        public async Task ChatAsync_Success_ReturnsTrimmedContentAndModel()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("\n元気です！\n", "gemma3:12b")));

            ChatResult result = await client.ChatAsync("gemma3:12b", SampleMessages, Ct);

            Assert.Equal("元気です！", result.Content);
            Assert.Equal("gemma3:12b", result.Model);
        }

        [Fact]
        public async Task ChatAsync_ThinkTagsInContent_Removed()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(
                HttpStatusCode.OK, ChatResponse("<think>\n挨拶を返そう\n</think>\n\nこんにちは！", "qwen3:8b")));

            ChatResult result = await client.ChatAsync("qwen3:8b", SampleMessages, Ct);

            Assert.Equal("こんにちは！", result.Content);
        }

        [Fact]
        public async Task ChatAsync_ThinkingField_Ignored()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(
                HttpStatusCode.OK, ChatResponse("こんにちは！", "qwen3:8b", thinking: "挨拶を返そう")));

            ChatResult result = await client.ChatAsync("qwen3:8b", SampleMessages, Ct);

            Assert.Equal("こんにちは！", result.Content);
        }

        [Fact]
        public async Task ChatAsync_ResponseWithoutModel_UsesRequestedModel()
        {
            string body = JsonSerializer.Serialize(new { message = new { role = "assistant", content = "ok" } });
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, body));

            ChatResult result = await client.ChatAsync("my-model", SampleMessages, Ct);

            Assert.Equal("my-model", result.Model);
        }

        // ── ChatAsync: エラー ──────────────────────────────────────────────

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("<think>思考だけ</think>")]
        public async Task ChatAsync_EmptyContent_ThrowsEmptyResponse(string content)
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse(content)));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("m", SampleMessages, Ct));

            Assert.Equal(OllamaErrorKind.EmptyResponse, ex.Kind);
        }

        [Fact]
        public async Task ChatAsync_ModelNotFound_ThrowsModelNotFound()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(
                HttpStatusCode.NotFound, "{\"error\":\"model 'no-such-model:latest' not found\"}"));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("no-such-model:latest", SampleMessages, Ct));

            Assert.Equal(OllamaErrorKind.ModelNotFound, ex.Kind);
            Assert.Equal(404, ex.StatusCode);
            Assert.Equal("モデル「no-such-model:latest」が見つかりません。", ex.Message);
        }

        [Fact]
        public async Task ChatAsync_NotFoundWithoutOllamaError_ThrowsServerError()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.NotFound, "<html>Not Found</html>"));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("m", SampleMessages, Ct));

            Assert.Equal(OllamaErrorKind.ServerError, ex.Kind);
            Assert.Equal(404, ex.StatusCode);
        }

        [Fact]
        public async Task ChatAsync_BadRequest_ThrowsServerErrorWithServerMessage()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(
                HttpStatusCode.BadRequest, "{\"error\":\"\\\"gemma3:12b\\\" does not support thinking\"}"));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("gemma3:12b", SampleMessages, Ct));

            Assert.Equal(OllamaErrorKind.ServerError, ex.Kind);
            Assert.Equal(400, ex.StatusCode);
            Assert.Equal("Ollama がエラーを返しました（HTTP 400）: \"gemma3:12b\" does not support thinking", ex.Message);
        }

        [Fact]
        public async Task ChatAsync_InternalServerErrorWithoutBody_ThrowsServerError()
        {
            using OllamaClient client = new OllamaClient(culture: English, handler: FakeHttpMessageHandler.Returns(HttpStatusCode.InternalServerError, ""));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("m", SampleMessages, Ct));

            Assert.Equal(OllamaErrorKind.ServerError, ex.Kind);
            Assert.Equal("Ollama returned an error (HTTP 500): InternalServerError", ex.Message);
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("{\"model\":\"m\",\"done\":true}")]
        [InlineData("null")]
        public async Task ChatAsync_InvalidResponse_ThrowsInvalidResponse(string body)
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, body));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("m", SampleMessages, Ct));

            Assert.Equal(OllamaErrorKind.InvalidResponse, ex.Kind);
        }

        [Fact]
        public async Task ChatAsync_ConnectionRefused_ThrowsConnectionFailed()
        {
            HttpRequestException inner = new HttpRequestException("接続が拒否されました");
            using OllamaClient client = new OllamaClient(new Uri("http://localhost:11434"), handler: FakeHttpMessageHandler.Throws(inner));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("m", SampleMessages, Ct));

            Assert.Equal(OllamaErrorKind.ConnectionFailed, ex.Kind);
            Assert.Same(inner, ex.InnerException);
            Assert.Contains("http://localhost:11434/", ex.Message);
        }

        [Fact]
        public async Task ChatAsync_Timeout_ThrowsTimeout()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.NeverResponds());
            client.Timeout = TimeSpan.FromMilliseconds(100);

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("m", SampleMessages, Ct));

            Assert.Equal(OllamaErrorKind.Timeout, ex.Kind);
            Assert.Equal("Ollama の応答がタイムアウトしました（1 秒）。", ex.Message);
        }

        [Fact]
        public async Task ChatAsync_CanceledByCaller_ThrowsOperationCanceled()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.NeverResponds());
            using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            cts.CancelAfter(TimeSpan.FromMilliseconds(100));

            Exception ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ChatAsync("m", SampleMessages, cts.Token));

            Assert.IsNotType<OllamaException>(ex);
        }

        [Fact]
        public async Task ChatAsync_CultureChanged_UsesNewCultureForNextError()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(
                HttpStatusCode.NotFound, "{\"error\":\"model 'x' not found\"}"));

            OllamaException ja = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("x", SampleMessages, Ct));
            client.Culture = English;
            OllamaException en = await Assert.ThrowsAsync<OllamaException>(() => client.ChatAsync("x", SampleMessages, Ct));

            Assert.Equal("モデル「x」が見つかりません。", ja.Message);
            Assert.Equal("The model \"x\" was not found.", en.Message);
        }

        // ── GetModelsAsync ─────────────────────────────────────────────────

        [Fact]
        public async Task GetModelsAsync_ReturnsModelsSortedByName()
        {
            string body = """
                {"models":[
                  {"name":"gemma3:12b","model":"gemma3:12b","modified_at":"2025-04-12T16:02:32.2650833+09:00","size":8149190253},
                  {"name":"Llama3:8b","model":"Llama3:8b","modified_at":"2025-05-01T10:00:00+09:00","size":4661224676},
                  {"name":"gemma:latest","model":"gemma:latest","modified_at":"2025-04-12T16:04:06.4509188+09:00","size":5011853225},
                  {"model":"no-name"}
                ]}
                """;
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, body);
            using OllamaClient client = new OllamaClient(handler: handler);

            IReadOnlyList<OllamaModelInfo> models = await client.GetModelsAsync(Ct);

            Assert.Equal(new[] { "gemma3:12b", "gemma:latest", "Llama3:8b" }, models.Select(m => m.Name));
            Assert.Equal(8149190253, models[0].Size);
            Assert.Equal(DateTimeOffset.Parse("2025-04-12T16:02:32.2650833+09:00", CultureInfo.InvariantCulture), models[0].ModifiedAt);

            var request = Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("http://localhost:11434/api/tags", request.Uri?.AbsoluteUri);
        }

        [Theory]
        [InlineData("{\"models\":[]}")]
        [InlineData("{}")]
        public async Task GetModelsAsync_NoModels_ReturnsEmpty(string body)
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, body));

            Assert.Empty(await client.GetModelsAsync(Ct));
        }

        [Fact]
        public async Task GetModelsAsync_ConnectionRefused_ThrowsConnectionFailed()
        {
            using OllamaClient client = new OllamaClient(culture: English, handler: FakeHttpMessageHandler.Throws(new HttpRequestException("refused")));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.GetModelsAsync(Ct));

            Assert.Equal(OllamaErrorKind.ConnectionFailed, ex.Kind);
            Assert.StartsWith("Could not connect to Ollama (http://localhost:11434/).", ex.Message);
        }

        [Fact]
        public async Task GetModelsAsync_NotFound_ThrowsServerErrorNotModelNotFound()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.NotFound, "{\"error\":\"not found\"}"));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.GetModelsAsync(Ct));

            Assert.Equal(OllamaErrorKind.ServerError, ex.Kind);
        }
    }
}
