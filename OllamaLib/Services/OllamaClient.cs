using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OllamaLib.Helpers;
using OllamaLib.Models;
using OllamaLib.Resources;

namespace OllamaLib.Services
{
    /// <summary>
    /// <see cref="HttpClient"/> を用いた <see cref="IOllamaClient"/> の実装。
    /// </summary>
    public sealed class OllamaClient : IOllamaClient
    {
        /// <summary>既定の Ollama の URL。</summary>
        public static readonly Uri DefaultBaseAddress = new Uri("http://localhost:11434/");

        /// <summary>既定のタイムアウト（300 秒。利用側の仕様 2.8）。</summary>
        public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(300);

        /// <summary>例外メッセージの既定の言語（日本語）。</summary>
        public static CultureInfo DefaultCulture => LibStrings.DefaultCulture;

        private readonly HttpClient _httpClient;
        private Uri _baseAddress;
        private CultureInfo _culture;
        private long _timeoutTicks = DefaultTimeout.Ticks;

        /// <summary>
        /// URL・言語・HTTP ハンドラーを指定して初期化する。
        /// </summary>
        /// <param name="baseAddress">Ollama の URL（null の場合は <see cref="DefaultBaseAddress"/>）</param>
        /// <param name="culture">例外メッセージの言語（null の場合は日本語）</param>
        /// <param name="handler">HTTP ハンドラー（テストでの差し替え用。null の場合は既定のハンドラー。指定したハンドラーはクライアントの破棄時に破棄する）</param>
        /// <exception cref="ArgumentException">URL が http / https の絶対 URL でない場合</exception>
        public OllamaClient(Uri? baseAddress = null, CultureInfo? culture = null, HttpMessageHandler? handler = null)
        {
            _culture = culture ?? DefaultCulture;
            _baseAddress = NormalizeBaseAddress(baseAddress ?? DefaultBaseAddress, _culture);
            _httpClient = handler == null ? new HttpClient() : new HttpClient(handler, disposeHandler: true);

            // タイムアウトは呼び出しごとに自前で管理する（キャンセルとタイムアウトを区別するため）
            _httpClient.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
        }

        /// <inheritdoc />
        public Uri BaseAddress
        {
            get => Volatile.Read(ref _baseAddress);
            set => Volatile.Write(ref _baseAddress, NormalizeBaseAddress(value, Culture));
        }

        /// <inheritdoc />
        public TimeSpan Timeout
        {
            get => TimeSpan.FromTicks(Interlocked.Read(ref _timeoutTicks));
            set
            {
                if (value <= TimeSpan.Zero)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), LibStrings.Get("Error_InvalidTimeout", Culture));
                }

                Interlocked.Exchange(ref _timeoutTicks, value.Ticks);
            }
        }

        /// <inheritdoc />
        public CultureInfo Culture
        {
            get => Volatile.Read(ref _culture);
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                Volatile.Write(ref _culture, value);
            }
        }

        /// <summary>
        /// 文字列を Ollama の URL として解釈する。http / https の絶対 URL であれば、末尾を <c>/</c> にそろえて返す。
        /// 設定画面での入力チェックに使う。
        /// </summary>
        /// <param name="text">URL の文字列</param>
        /// <param name="baseAddress">解釈した URL（失敗時は null）</param>
        /// <returns>解釈できた場合は true</returns>
        public static bool TryCreateBaseAddress(string? text, out Uri? baseAddress)
        {
            baseAddress = null;
            if (string.IsNullOrWhiteSpace(text) || !Uri.TryCreate(text.Trim(), UriKind.Absolute, out Uri? uri))
            {
                return false;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }

            baseAddress = uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");
            return true;
        }

        /// <inheritdoc />
        public Task<ChatResult> ChatAsync(string model, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken = default)
        {
            return ChatAsync(model, messages, null, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<ChatResult> ChatAsync(
            string model, IReadOnlyList<ChatMessage> messages, IReadOnlyList<ToolDefinition>? tools, CancellationToken cancellationToken = default)
        {
            CultureInfo culture = Culture;
            if (string.IsNullOrWhiteSpace(model))
            {
                throw new ArgumentException(LibStrings.Get("Error_ModelEmpty", culture), nameof(model));
            }

            if (messages == null || messages.Count == 0)
            {
                throw new ArgumentException(LibStrings.Get("Error_MessagesEmpty", culture), nameof(messages));
            }

            if (tools != null && tools.Any(t => t == null || string.IsNullOrWhiteSpace(t.Name)))
            {
                throw new ArgumentException(LibStrings.Get("Error_ToolNameEmpty", culture), nameof(tools));
            }

            ChatRequestDto request = new ChatRequestDto
            {
                Model = model,
                Messages = messages.Select(ToMessageDto).ToList(),
                Stream = false,
                Tools = tools == null || tools.Count == 0 ? null : tools.Select(ToToolDto).ToList(),
            };

            ChatResponseDto response = await SendAsync<ChatResponseDto>(
                JsonContent.Create(request), HttpMethod.Post, "api/chat", model, culture, cancellationToken);

            if (response.Message == null)
            {
                throw new OllamaException(OllamaErrorKind.InvalidResponse, LibStrings.Get("Error_InvalidResponse", culture));
            }

            string content = ThinkTagRemover.Remove(response.Message.Content);
            List<ToolCall> toolCalls = (response.Message.ToolCalls ?? new List<ToolCallDto>())
                .Where(c => !string.IsNullOrWhiteSpace(c?.Function?.Name))
                .Select(c => new ToolCall(c.Function!.Name!, ToolJson.NormalizeArguments(c.Function.Arguments))
                {
                    Id = string.IsNullOrEmpty(c.Id) ? null : c.Id,
                })
                .ToList();
            if (content.Length == 0 && toolCalls.Count == 0)
            {
                throw new OllamaException(OllamaErrorKind.EmptyResponse, LibStrings.Get("Error_EmptyResponse", culture));
            }

            return new ChatResult(content, string.IsNullOrEmpty(response.Model) ? model : response.Model)
            {
                ToolCalls = toolCalls,
            };
        }

        /// <inheritdoc />
        public async Task<OllamaModelCapabilities> GetModelCapabilitiesAsync(string model, CancellationToken cancellationToken = default)
        {
            CultureInfo culture = Culture;
            if (string.IsNullOrWhiteSpace(model))
            {
                throw new ArgumentException(LibStrings.Get("Error_ModelEmpty", culture), nameof(model));
            }

            ShowResponseDto response = await SendAsync<ShowResponseDto>(
                JsonContent.Create(new ShowRequestDto { Model = model }), HttpMethod.Post, "api/show", model, culture, cancellationToken);

            List<string> capabilities = (response.Capabilities ?? new List<string?>())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new OllamaModelCapabilities(model, capabilities);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<OllamaModelInfo>> GetModelsAsync(CancellationToken cancellationToken = default)
        {
            CultureInfo culture = Culture;
            TagsResponseDto response = await SendAsync<TagsResponseDto>(
                null, HttpMethod.Get, "api/tags", null, culture, cancellationToken);

            return (response.Models ?? new List<ModelDto>())
                .Where(m => !string.IsNullOrEmpty(m.Name))
                .Select(m => new OllamaModelInfo(m.Name!, m.Size, m.ModifiedAt))
                .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _httpClient.Dispose();
        }

        /// <summary>
        /// リクエストを送信し、成功時のレスポンスを指定した型に変換して返す。
        /// 通信エラー・タイムアウト・エラー応答・JSON の解釈失敗は <see cref="OllamaException"/> に変換する。
        /// </summary>
        /// <param name="content">リクエスト本文（GET の場合は null）</param>
        /// <param name="method">HTTP メソッド</param>
        /// <param name="path">API のパス（<see cref="BaseAddress"/> からの相対パス）</param>
        /// <param name="model">対象のモデル名（HTTP 404 をモデル未検出として扱う場合のみ指定）</param>
        /// <param name="culture">例外メッセージの言語</param>
        /// <param name="cancellationToken">呼び出し元のキャンセルトークン</param>
        private async Task<T> SendAsync<T>(
            HttpContent? content, HttpMethod method, string path, string? model, CultureInfo culture, CancellationToken cancellationToken)
            where T : class
        {
            Uri baseAddress = BaseAddress;
            TimeSpan timeout = Timeout;
            using CancellationTokenSource timeoutCts = new CancellationTokenSource(timeout);
            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            using HttpRequestMessage request = new HttpRequestMessage(method, new Uri(baseAddress, path)) { Content = content };
            try
            {
                using HttpResponseMessage response = await _httpClient.SendAsync(request, linkedCts.Token);
                string body = await response.Content.ReadAsStringAsync(linkedCts.Token);

                if (!response.IsSuccessStatusCode)
                {
                    throw CreateErrorResponseException(response.StatusCode, body, model, culture);
                }

                return JsonSerializer.Deserialize<T>(body)
                    ?? throw new OllamaException(OllamaErrorKind.InvalidResponse, LibStrings.Get("Error_InvalidResponse", culture));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // 呼び出し元によるキャンセルはそのまま伝える
                throw;
            }
            catch (OperationCanceledException ex) when (timeoutCts.IsCancellationRequested)
            {
                throw new OllamaException(
                    OllamaErrorKind.Timeout,
                    LibStrings.Format("Error_Timeout", culture, (int)Math.Ceiling(timeout.TotalSeconds)),
                    ex);
            }
            catch (HttpRequestException ex)
            {
                throw new OllamaException(
                    OllamaErrorKind.ConnectionFailed,
                    LibStrings.Format("Error_ConnectionFailed", culture, baseAddress.AbsoluteUri),
                    ex);
            }
            catch (JsonException ex)
            {
                throw new OllamaException(OllamaErrorKind.InvalidResponse, LibStrings.Get("Error_InvalidResponse", culture), ex);
            }
        }

        /// <summary>
        /// エラー応答から例外を生成する。モデル名が指定されていて、Ollama 形式のエラーで HTTP 404 の場合はモデル未検出とする。
        /// </summary>
        private static OllamaException CreateErrorResponseException(HttpStatusCode statusCode, string body, string? model, CultureInfo culture)
        {
            string? serverMessage = TryReadErrorMessage(body);
            int code = (int)statusCode;

            if (statusCode == HttpStatusCode.NotFound && model != null && serverMessage != null)
            {
                return new OllamaException(
                    OllamaErrorKind.ModelNotFound, LibStrings.Format("Error_ModelNotFound", culture, model), statusCode: code);
            }

            return new OllamaException(
                OllamaErrorKind.ServerError,
                LibStrings.Format("Error_ServerError", culture, code, serverMessage ?? statusCode.ToString()),
                statusCode: code);
        }

        /// <summary>
        /// Ollama 形式のエラー応答（<c>{"error": "..."}</c>）からメッセージを取り出す。取り出せない場合は null を返す。
        /// </summary>
        private static string? TryReadErrorMessage(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }

            try
            {
                string? message = JsonSerializer.Deserialize<ErrorResponseDto>(body)?.Error;
                return string.IsNullOrWhiteSpace(message) ? null : message;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// URL を検証し、末尾を <c>/</c> にそろえる。
        /// </summary>
        private static Uri NormalizeBaseAddress(Uri? baseAddress, CultureInfo culture)
        {
            if (baseAddress == null || !TryCreateBaseAddress(baseAddress.OriginalString, out Uri? normalized) || normalized == null)
            {
                throw new ArgumentException(LibStrings.Get("Error_InvalidBaseAddress", culture), nameof(baseAddress));
            }

            return normalized;
        }

        /// <summary>
        /// メッセージを API の形に変換する。ツールの呼び出しは assistant、ツールの名前・呼び出しの ID は tool のときだけ送る。
        /// </summary>
        private static MessageDto ToMessageDto(ChatMessage message)
        {
            MessageDto dto = new MessageDto { Role = ToApiRole(message.Role), Content = message.Content };
            if (message.Role == ChatRole.Assistant && message.ToolCalls is { Count: > 0 } toolCalls)
            {
                dto.ToolCalls = toolCalls.Select(c => new ToolCallDto
                {
                    Id = string.IsNullOrEmpty(c.Id) ? null : c.Id,
                    Function = new ToolCallFunctionDto { Name = c.Name, Arguments = ToolJson.NormalizeArguments(c.Arguments) },
                }).ToList();
            }

            if (message.Role == ChatRole.Tool && !string.IsNullOrEmpty(message.ToolName))
            {
                dto.ToolName = message.ToolName;
            }

            if (message.Role == ChatRole.Tool && !string.IsNullOrEmpty(message.ToolCallId))
            {
                dto.ToolCallId = message.ToolCallId;
            }

            return dto;
        }

        /// <summary>
        /// ツールの定義を API の形に変換する。
        /// </summary>
        private static ToolDto ToToolDto(ToolDefinition tool)
        {
            return new ToolDto
            {
                Function = new ToolFunctionDto
                {
                    Name = tool.Name,
                    Description = tool.Description ?? string.Empty,
                    Parameters = ToolJson.NormalizeParameters(tool.Parameters),
                },
            };
        }

        /// <summary>
        /// 役割を API の文字列に変換する。
        /// </summary>
        private static string ToApiRole(ChatRole role)
        {
            return role switch
            {
                ChatRole.System => "system",
                ChatRole.User => "user",
                ChatRole.Assistant => "assistant",
                ChatRole.Tool => "tool",
                _ => throw new ArgumentOutOfRangeException(nameof(role)),
            };
        }
    }
}
