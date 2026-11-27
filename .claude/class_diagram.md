# クラス関係図

本ライブラリ（`OllamaLib`）のクラスの関係を、Mermaid で示す。公開 API の使い方・設計の方針は `tech_stack.md`、ファイルの置き場所は `directory_structure.md` を参照すること。

- 対象は製品コード（`OllamaLib/`）。テストプロジェクトは含めない。
- 各図には、その領域の理解に必要なクラスと主なメンバーだけを載せる（メンバーは抜粋）。
- `<<internal>>` は利用側から見えない型を示す。
- 矢印の意味:

| 記法 | 意味 |
|---|---|
| `A <\|.. B` | B が A（インターフェース）を実装する |
| `A <\|-- B` | B が A を継承する |
| `A *-- B` | A が B を持つ（入れ子・所有） |
| `A o-- B` | A が B の一覧を持つ（省略できる・空でもよい） |
| `A --> B` | A が B を参照する（コンストラクターで受け取る、フィールドで持つ） |
| `A ..> B` | A が B を使う・作る（引数・戻り値・一時的な利用） |

- クラスを追加・削除したり、依存関係を変えたりしたときは、本書も更新すること。

## 目次

1. [クライアントと公開のモデル](#1-クライアントと公開のモデル)
2. [API の JSON との変換（内部）](#2-api-の-json-との変換内部)

---

## 1. クライアントと公開のモデル

利用側は `IOllamaClient` だけを通して Ollama に問い合わせる。要求・応答はすべて公開のレコードで表し、HTTP や JSON の形は外に出さない。

```mermaid
classDiagram
    direction TB

    class IDisposable {
        <<interface>>
        +Dispose() void
    }
    class IOllamaClient {
        <<interface>>
        +BaseAddress Uri
        +Timeout TimeSpan
        +Culture CultureInfo
        +ChatAsync(model, messages, cancellationToken) Task~ChatResult~
        +ChatAsync(model, messages, tools, cancellationToken) Task~ChatResult~
        +GetModelsAsync(cancellationToken) Task~IReadOnlyList~
        +GetModelCapabilitiesAsync(model, cancellationToken) Task~OllamaModelCapabilities~
    }
    class OllamaClient {
        +DefaultBaseAddress Uri$
        +DefaultTimeout TimeSpan$
        +DefaultCulture CultureInfo$
        -HttpClient _httpClient
        -long _timeoutTicks
        +OllamaClient(baseAddress, culture, handler)
        +TryCreateBaseAddress(text, out baseAddress) bool$
        -SendAsync~T~(content, method, path, model, culture, cancellationToken) Task~T~
        -CreateErrorResponseException(statusCode, body, model, culture) OllamaException$
        -NormalizeBaseAddress(baseAddress, culture) Uri$
    }
    class HttpClient
    class ChatMessage {
        <<record>>
        +Role ChatRole
        +Content string
        +ToolCalls IReadOnlyList~ToolCall~?
        +ToolName string?
        +ToolCallId string?
        +FromToolCallResult(result) ChatMessage$
        +ToolResult(toolName, content) ChatMessage$
        +ToolResult(call, content) ChatMessage$
    }
    class ChatRole {
        <<enumeration>>
        System
        User
        Assistant
        Tool
    }
    class ChatResult {
        <<record>>
        +Content string
        +Model string
        +ToolCalls IReadOnlyList~ToolCall~
        +HasToolCalls bool
    }
    class ToolDefinition {
        <<record>>
        +Name string
        +Description string
        +Parameters JsonElement
    }
    class ToolCall {
        <<record>>
        +Name string
        +Arguments JsonElement
        +Id string?
    }
    class OllamaModelInfo {
        <<record>>
        +Name string
        +Size long
        +ModifiedAt DateTimeOffset?
    }
    class OllamaModelCapabilities {
        <<record>>
        +ToolsCapability string$
        +Model string
        +Capabilities IReadOnlyList~string~
        +SupportsTools bool
        +Has(capability) bool
    }
    class Exception
    class OllamaException {
        +Kind OllamaErrorKind
        +StatusCode int?
        +OllamaException(kind, message, innerException, statusCode)
    }
    class OllamaErrorKind {
        <<enumeration>>
        ConnectionFailed
        Timeout
        ModelNotFound
        ServerError
        InvalidResponse
        EmptyResponse
    }
    class ThinkTagRemover {
        <<static>>
        +Remove(content) string$
    }
    class ToolJson {
        <<static>>
        +NormalizeParameters(parameters) JsonElement$
        +NormalizeArguments(arguments) JsonElement$
    }
    class LibStrings {
        <<internal>>
        +DefaultCulture CultureInfo$
        +Get(key, culture) string$
        +Format(key, culture, args) string$
    }

    IDisposable <|-- IOllamaClient
    IOllamaClient <|.. OllamaClient
    Exception <|-- OllamaException
    OllamaClient --> HttpClient
    OllamaClient ..> ChatMessage : 送る
    OllamaClient ..> ToolDefinition : 送る
    OllamaClient ..> ChatResult : 返す
    OllamaClient ..> OllamaModelInfo : GetModelsAsync
    OllamaClient ..> OllamaModelCapabilities : GetModelCapabilitiesAsync
    OllamaClient ..> OllamaException : 送出
    OllamaClient ..> ThinkTagRemover : 思考部分の除去
    OllamaClient ..> ToolJson : 引数の型・引数をそろえる
    OllamaClient ..> LibStrings : 例外の文言
    ChatMessage --> ChatRole
    ChatMessage o-- ToolCall : assistant のとき
    ChatMessage ..> ChatResult : FromToolCallResult
    ChatResult o-- ToolCall
    OllamaException --> OllamaErrorKind
```

- `GetModelsAsync` の戻り値は `Task<IReadOnlyList<OllamaModelInfo>>`。
- `OllamaClient` のコンストラクターは、URL（null なら `DefaultBaseAddress`）・例外の言語（null なら日本語）・HTTP ハンドラー（テストでの差し替え用）を受け取る。URL は `NormalizeBaseAddress` で検証し、末尾を `/` にそろえる。利用側が入力した URL を確かめるには `TryCreateBaseAddress` を使う（http / https の絶対 URL だけを受け付ける）。
- タイムアウトは `HttpClient.Timeout` を使わず（無限にしておく）、呼び出しごとに `Timeout` から作った `CancellationTokenSource` と利用側の `CancellationToken` をつないで管理する。時間切れは `OllamaErrorKind.Timeout`、利用側の中断は `OperationCanceledException` のまま送出して区別する。`Timeout` は `_timeoutTicks` に `Interlocked` で読み書きするため、問い合わせ中に変えてもよい。
- `ChatMessage` の作り方:
  - 通常の発言は `new ChatMessage(ChatRole.User, 本文)` など。
  - ツールの呼び出しを含む応答を送り返すときは `FromToolCallResult(ChatResult)`（`ToolCalls` を引き継ぐ assistant のメッセージ）。
  - ツールの実行結果は `ToolResult(ToolCall, 結果)`（ツールの名前と呼び出しの ID を引き継ぐ tool のメッセージ）。名前だけを指定する `ToolResult(string, string)` もある。
- `ToolCall.Id` は、Ollama が `tool_calls` に付けて返す呼び出しの ID（古い Ollama では null）。
- エラーの分類（`OllamaErrorKind`）:

| 種類 | 起きるとき |
|---|---|
| `ConnectionFailed` | Ollama に接続できない（`HttpRequestException`） |
| `Timeout` | `Timeout` までに応答が返らない |
| `ModelNotFound` | モデル名を指定した問い合わせで、Ollama 形式のエラー（`{"error": ...}`）の HTTP 404 が返った |
| `ServerError` | それ以外の HTTP のエラー（`StatusCode` に状態コード） |
| `InvalidResponse` | 応答を JSON として解釈できない、必要な項目がない |
| `EmptyResponse` | 思考部分を除いた本文が空で、ツールの呼び出しもない |

---

## 2. API の JSON との変換（内部）

`OllamaClient` は、公開のモデルと、Ollama の REST API の JSON に対応する内部のクラス（`Services/OllamaApiModels.cs`）を変換する。JSON のプロパティ名は `JsonPropertyName` で API に合わせ（`tool_calls`・`tool_name` などの snake_case）、省略できる項目は `JsonIgnore` で null のときに送らない。

```mermaid
classDiagram
    direction LR

    class OllamaClient {
        -ToMessageDto(message) MessageDto$
        -ToToolDto(tool) ToolDto$
        -ToApiRole(role) string$
        -TryReadErrorMessage(body) string?$
    }
    class ChatRequestDto {
        <<internal>>
        +Model string
        +Messages List~MessageDto~
        +Stream bool
        +Tools List~ToolDto~?
    }
    class MessageDto {
        <<internal>>
        +Role string
        +Content string?
        +Thinking string?
        +ToolCalls List~ToolCallDto~?
        +ToolName string?
        +ToolCallId string?
    }
    class ToolDto {
        <<internal>>
        +Type string
        +Function ToolFunctionDto
    }
    class ToolFunctionDto {
        <<internal>>
        +Name string
        +Description string
        +Parameters JsonElement
    }
    class ToolCallDto {
        <<internal>>
        +Id string?
        +Function ToolCallFunctionDto?
    }
    class ToolCallFunctionDto {
        <<internal>>
        +Name string?
        +Arguments JsonElement
    }
    class ChatResponseDto {
        <<internal>>
        +Model string?
        +Message MessageDto?
    }
    class TagsResponseDto {
        <<internal>>
        +Models List~ModelDto~?
    }
    class ModelDto {
        <<internal>>
        +Name string?
        +Size long
        +ModifiedAt DateTimeOffset?
    }
    class ShowRequestDto {
        <<internal>>
        +Model string
    }
    class ShowResponseDto {
        <<internal>>
        +Capabilities List~string?~?
    }
    class ErrorResponseDto {
        <<internal>>
        +Error string?
    }
    class ChatMessage {
        <<record>>
    }
    class ToolDefinition {
        <<record>>
    }
    class ChatResult {
        <<record>>
    }
    class OllamaModelInfo {
        <<record>>
    }
    class OllamaModelCapabilities {
        <<record>>
    }
    class OllamaException

    ChatRequestDto *-- MessageDto
    ChatRequestDto *-- ToolDto
    ToolDto *-- ToolFunctionDto
    MessageDto *-- ToolCallDto
    ToolCallDto *-- ToolCallFunctionDto
    ChatResponseDto *-- MessageDto
    TagsResponseDto *-- ModelDto

    OllamaClient ..> ChatRequestDto : POST /api/chat
    OllamaClient ..> ChatResponseDto : /api/chat の応答
    OllamaClient ..> ShowRequestDto : POST /api/show
    OllamaClient ..> ShowResponseDto : /api/show の応答
    OllamaClient ..> TagsResponseDto : GET /api/tags の応答
    OllamaClient ..> ErrorResponseDto : エラーの本文

    ChatMessage ..> MessageDto : ToMessageDto
    ToolDefinition ..> ToolDto : ToToolDto
    ChatResponseDto ..> ChatResult : 思考部分の除去・呼び出しの変換
    ModelDto ..> OllamaModelInfo
    ShowResponseDto ..> OllamaModelCapabilities
    ErrorResponseDto ..> OllamaException : ModelNotFound・ServerError のメッセージ
```

| メソッド | 要求 | 応答 → 戻り値 |
|---|---|---|
| `ChatAsync` | `POST /api/chat`（`ChatRequestDto`。`stream` は常に false、`think` は送らない。ツールがなければ `tools` を送らない） | `ChatResponseDto` → `ChatResult`（本文は `ThinkTagRemover.Remove` で思考部分を除き、`tool_calls` は `ToolJson.NormalizeArguments` でそろえて `ToolCall` にする） |
| `GetModelsAsync` | `GET /api/tags` | `TagsResponseDto` → `OllamaModelInfo` の一覧（名前のないものは除き、名前順。大文字・小文字は区別しない） |
| `GetModelCapabilitiesAsync` | `POST /api/show`（`ShowRequestDto`） | `ShowResponseDto` → `OllamaModelCapabilities`（空白の値と重なりを除く。`capabilities` がない古い Ollama では空の一覧） |

- `ToMessageDto` は、ツールの呼び出し（`ToolCalls`）を assistant のときだけ、ツールの名前・呼び出しの ID（`ToolName`・`ToolCallId`）を tool のときだけ送る。
- `MessageDto.Thinking`（`message.thinking`）は受け取るが使わない（思考部分は Discord に送らないため。利用側の仕様 2.6）。
- エラーの応答は、本文を `ErrorResponseDto` として読めた場合だけ、Ollama のメッセージを例外のメッセージに含める。
