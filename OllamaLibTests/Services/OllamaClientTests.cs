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

        // ── ChatAsync: ツール ───────────────────────────────────────────────

        private static readonly IReadOnlyList<ChatMessage> ToolMessages = new[]
        {
            new ChatMessage(ChatRole.User, "たろう: 今何時？"),
        };

        private static JsonElement Json(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }

        /// <summary>Ollama の API の説明にある形式の、ツールの呼び出しを含む応答。</summary>
        private const string ToolCallResponse = """
            {"model":"qwen3:0.6b","created_at":"2026-11-08T10:00:00Z",
             "message":{"role":"assistant","content":"",
               "tool_calls":[
                 {"id":"call_1","function":{"index":0,"name":"get_current_time","arguments":{}}},
                 {"function":{"index":1,"name":"get_weather","arguments":{"city":"東京"}}},
                 {"function":{"name":"as_string","arguments":"{\"x\":1}"}},
                 {"function":{"name":"","arguments":{}}},
                 {"function":null}
               ]},
             "done":true,"done_reason":"stop"}
            """;

        [Fact]
        public async Task ChatAsync_WithoutTools_DoesNotSendToolFields()
        {
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("元気です"));
            using OllamaClient client = new OllamaClient(handler: handler);

            await client.ChatAsync("gemma3:12b", SampleMessages, Ct);
            await client.ChatAsync("gemma3:12b", SampleMessages, Array.Empty<ToolDefinition>(), Ct);

            Assert.Equal(2, handler.Requests.Count);
            foreach (var request in handler.Requests)
            {
                using JsonDocument json = JsonDocument.Parse(request.Body!);
                Assert.False(json.RootElement.TryGetProperty("tools", out _));
                foreach (JsonElement message in json.RootElement.GetProperty("messages").EnumerateArray())
                {
                    Assert.False(message.TryGetProperty("tool_calls", out _));
                    Assert.False(message.TryGetProperty("tool_name", out _));
                }
            }
        }

        [Fact]
        public async Task ChatAsync_WithTools_SendsToolDefinitions()
        {
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("10 時です"));
            using OllamaClient client = new OllamaClient(handler: handler);
            ToolDefinition[] tools =
            {
                new ToolDefinition("get_current_time", "現在の日時を返す"),
                new ToolDefinition("get_weather", "天気を返す", Json("""{"type":"object","properties":{"city":{"type":"string"}},"required":["city"]}""")),
            };

            await client.ChatAsync("qwen3:0.6b", ToolMessages, tools, Ct);

            using JsonDocument json = JsonDocument.Parse(Assert.Single(handler.Requests).Body!);
            JsonElement[] sent = json.RootElement.GetProperty("tools").EnumerateArray().ToArray();
            Assert.Equal(2, sent.Length);
            Assert.Equal("function", sent[0].GetProperty("type").GetString());
            JsonElement function = sent[0].GetProperty("function");
            Assert.Equal("get_current_time", function.GetProperty("name").GetString());
            Assert.Equal("現在の日時を返す", function.GetProperty("description").GetString());
            Assert.Equal("object", function.GetProperty("parameters").GetProperty("type").GetString());
            Assert.Equal("city", sent[1].GetProperty("function").GetProperty("parameters").GetProperty("required")[0].GetString());
            Assert.False(json.RootElement.TryGetProperty("think", out _));
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public async Task ChatAsync_ToolNameEmpty_ThrowsArgumentException(string name)
        {
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("x"));
            using OllamaClient client = new OllamaClient(culture: English, handler: handler);

            ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(
                () => client.ChatAsync("m", ToolMessages, new[] { new ToolDefinition(name, "d") }, Ct));

            Assert.StartsWith("A tool name is not specified.", ex.Message);
            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async Task ChatAsync_ToolCallsInResponse_ReturnsToolCalls()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ToolCallResponse));

            ChatResult result = await client.ChatAsync("qwen3:0.6b", ToolMessages, new[] { new ToolDefinition("get_current_time", "d") }, Ct);

            Assert.Equal(string.Empty, result.Content);
            Assert.Equal("qwen3:0.6b", result.Model);
            Assert.True(result.HasToolCalls);
            Assert.Equal(new[] { "get_current_time", "get_weather", "as_string" }, result.ToolCalls.Select(c => c.Name));
            Assert.Empty(result.ToolCalls[0].Arguments.EnumerateObject());
            Assert.Equal("東京", result.ToolCalls[1].Arguments.GetProperty("city").GetString());
            Assert.Equal(1, result.ToolCalls[2].Arguments.GetProperty("x").GetInt32());
            Assert.Equal(new[] { "call_1", null, null }, result.ToolCalls.Select(c => c.Id));
        }

        [Fact]
        public async Task ChatAsync_ToolCallsWithThinkOnlyContent_ReturnsEmptyContent()
        {
            string body = """
                {"model":"qwen3","message":{"role":"assistant","content":"<think>時刻を調べる</think>",
                 "tool_calls":[{"function":{"name":"get_current_time","arguments":{}}}]},"done":true}
                """;
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, body));

            ChatResult result = await client.ChatAsync("qwen3", ToolMessages, new[] { new ToolDefinition("get_current_time", "d") }, Ct);

            Assert.Equal(string.Empty, result.Content);
            Assert.Single(result.ToolCalls);
        }

        [Fact]
        public async Task ChatAsync_OnlyNamelessToolCallsAndEmptyContent_ThrowsEmptyResponse()
        {
            string body = """{"model":"m","message":{"role":"assistant","content":"","tool_calls":[{"function":{"name":"","arguments":{}}}]}}""";
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, body));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(
                () => client.ChatAsync("m", ToolMessages, new[] { new ToolDefinition("t", "d") }, Ct));

            Assert.Equal(OllamaErrorKind.EmptyResponse, ex.Kind);
        }

        [Fact]
        public async Task ChatAsync_SendsToolCallsAndToolResults()
        {
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("晴れです"));
            using OllamaClient client = new OllamaClient(handler: handler);
            ChatResult toolCallResult = new ChatResult(string.Empty, "qwen3")
            {
                ToolCalls = new[] { new ToolCall("get_weather", Json("""{"city":"東京"}""")) },
            };
            ChatMessage[] messages =
            {
                new ChatMessage(ChatRole.User, "たろう: 東京の天気は？"),
                ChatMessage.FromToolCallResult(toolCallResult),
                ChatMessage.ToolResult("get_weather", "晴れ"),
            };

            await client.ChatAsync("qwen3", messages, new[] { new ToolDefinition("get_weather", "d") }, Ct);

            using JsonDocument json = JsonDocument.Parse(Assert.Single(handler.Requests).Body!);
            JsonElement[] sent = json.RootElement.GetProperty("messages").EnumerateArray().ToArray();
            Assert.Equal(new[] { "user", "assistant", "tool" }, sent.Select(m => m.GetProperty("role").GetString()));

            JsonElement call = Assert.Single(sent[1].GetProperty("tool_calls").EnumerateArray().ToArray());
            Assert.Equal("get_weather", call.GetProperty("function").GetProperty("name").GetString());
            Assert.Equal("東京", call.GetProperty("function").GetProperty("arguments").GetProperty("city").GetString());
            Assert.False(call.TryGetProperty("id", out _));
            Assert.False(sent[1].TryGetProperty("tool_name", out _));

            Assert.Equal("get_weather", sent[2].GetProperty("tool_name").GetString());
            Assert.Equal("晴れ", sent[2].GetProperty("content").GetString());
            Assert.False(sent[2].TryGetProperty("tool_calls", out _));
            Assert.False(sent[2].TryGetProperty("tool_call_id", out _));
        }

        [Fact]
        public async Task ChatAsync_SendsToolCallIdsBack()
        {
            // Ollama 0.40.12 は tool_calls に id を付けて返す。同じツールを複数回呼ばれても結果を区別できるよう、
            // assistant の tool_calls には id を、tool の結果には tool_call_id を付けて送り返す。
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, ChatResponse("どちらも晴れです"));
            using OllamaClient client = new OllamaClient(handler: handler);
            ToolCall tokyo = new ToolCall("get_weather", Json("""{"city":"東京"}""")) { Id = "call_a" };
            ToolCall osaka = new ToolCall("get_weather", Json("""{"city":"大阪"}""")) { Id = "call_b" };
            ChatResult toolCallResult = new ChatResult(string.Empty, "gemma4") { ToolCalls = new[] { tokyo, osaka } };
            ChatMessage[] messages =
            {
                new ChatMessage(ChatRole.User, "たろう: 東京と大阪の天気は？"),
                ChatMessage.FromToolCallResult(toolCallResult),
                ChatMessage.ToolResult(tokyo, "晴れ"),
                ChatMessage.ToolResult(osaka, "晴れ"),
            };

            await client.ChatAsync("gemma4", messages, new[] { new ToolDefinition("get_weather", "d") }, Ct);

            using JsonDocument json = JsonDocument.Parse(Assert.Single(handler.Requests).Body!);
            JsonElement[] sent = json.RootElement.GetProperty("messages").EnumerateArray().ToArray();
            Assert.Equal(
                new[] { "call_a", "call_b" },
                sent[1].GetProperty("tool_calls").EnumerateArray().Select(c => c.GetProperty("id").GetString()));
            Assert.Equal("call_a", sent[2].GetProperty("tool_call_id").GetString());
            Assert.Equal("call_b", sent[3].GetProperty("tool_call_id").GetString());
            Assert.Equal("get_weather", sent[3].GetProperty("tool_name").GetString());
        }

        [Fact]
        public async Task ChatAsync_ToolsNotSupported_ThrowsServerError()
        {
            // Ollama 0.40.12 で、ツールに対応していないモデル（gemma3:12b）に tools を渡したときの実際の応答
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(
                HttpStatusCode.BadRequest, "{\"error\":\"registry.ollama.ai/library/gemma3:12b does not support tools\"}"));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(
                () => client.ChatAsync("gemma3:12b", ToolMessages, new[] { new ToolDefinition("t", "d") }, Ct));

            Assert.Equal(OllamaErrorKind.ServerError, ex.Kind);
            Assert.Equal(400, ex.StatusCode);
            Assert.EndsWith("does not support tools", ex.Message);
        }

        // ── GetModelCapabilitiesAsync ──────────────────────────────────────

        [Fact]
        public async Task GetModelCapabilitiesAsync_ReturnsCapabilities()
        {
            string body = """
                {"license":"...","modelfile":"...","details":{"family":"qwen3"},
                 "capabilities":["completion","tools","thinking","tools","",null],"modified_at":"2026-11-01T10:00:00+09:00"}
                """;
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, body);
            using OllamaClient client = new OllamaClient(new Uri("http://ollama-host:11434"), handler: handler);

            OllamaModelCapabilities capabilities = await client.GetModelCapabilitiesAsync("qwen3:0.6b", Ct);

            Assert.Equal("qwen3:0.6b", capabilities.Model);
            Assert.Equal(new[] { "completion", "tools", "thinking" }, capabilities.Capabilities);
            Assert.True(capabilities.SupportsTools);

            var request = Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("http://ollama-host:11434/api/show", request.Uri?.AbsoluteUri);
            using JsonDocument json = JsonDocument.Parse(request.Body!);
            Assert.Equal("qwen3:0.6b", json.RootElement.GetProperty("model").GetString());
        }

        [Theory]
        [InlineData("{}")]
        [InlineData("{\"capabilities\":null}")]
        [InlineData("{\"capabilities\":[]}")]
        public async Task GetModelCapabilitiesAsync_NoCapabilities_ReturnsEmpty(string body)
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, body));

            OllamaModelCapabilities capabilities = await client.GetModelCapabilitiesAsync("old", Ct);

            Assert.Empty(capabilities.Capabilities);
            Assert.False(capabilities.SupportsTools);
        }

        [Fact]
        public async Task GetModelCapabilitiesAsync_ModelNotFound_ThrowsModelNotFound()
        {
            // Ollama 0.40.12 で、存在しないモデルを指定したときの実際の応答
            using OllamaClient client = new OllamaClient(culture: English, handler: FakeHttpMessageHandler.Returns(
                HttpStatusCode.NotFound, "{\"error\":\"model 'nope:1b' not found\"}"));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.GetModelCapabilitiesAsync("nope:1b", Ct));

            Assert.Equal(OllamaErrorKind.ModelNotFound, ex.Kind);
            Assert.Equal(404, ex.StatusCode);
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public async Task GetModelCapabilitiesAsync_EmptyModel_ThrowsArgumentException(string model)
        {
            FakeHttpMessageHandler handler = FakeHttpMessageHandler.Returns(HttpStatusCode.OK, "{}");
            using OllamaClient client = new OllamaClient(handler: handler);

            await Assert.ThrowsAsync<ArgumentException>(() => client.GetModelCapabilitiesAsync(model, Ct));
            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async Task GetModelCapabilitiesAsync_ConnectionRefused_ThrowsConnectionFailed()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Throws(new HttpRequestException("refused")));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.GetModelCapabilitiesAsync("m", Ct));

            Assert.Equal(OllamaErrorKind.ConnectionFailed, ex.Kind);
        }

        [Fact]
        public async Task GetModelCapabilitiesAsync_InvalidJson_ThrowsInvalidResponse()
        {
            using OllamaClient client = new OllamaClient(handler: FakeHttpMessageHandler.Returns(HttpStatusCode.OK, "not json"));

            OllamaException ex = await Assert.ThrowsAsync<OllamaException>(() => client.GetModelCapabilitiesAsync("m", Ct));

            Assert.Equal(OllamaErrorKind.InvalidResponse, ex.Kind);
        }
    }
}
