# 技術スタック

## OllamaLib

- .NET 8（`net8.0`。UI に依存しないため Windows 固有の TFM にはしない）
- `HttpClient` + System.Text.Json（いずれも .NET 標準。外部パッケージには依存しない）
- 動作確認した Ollama のバージョン: 0.35.1（チャット・モデル一覧）、0.40.12（モデルの機能・ツール付きの問い合わせ。ツールに対応したモデルは `gemma4:12b` で確認）

## テスト

- xUnit v3（`xunit.v3` 3.2.2）+ Microsoft.NET.Test.Sdk + coverlet.collector
- テストプロジェクト: `OllamaLibTests`（`OutputType=Exe`。xunit.v3 の in-process ランナーとして直接実行できる）
- HTTP 通信は `Fakes/FakeHttpMessageHandler` で差し替える（`OllamaClient` のコンストラクターに `HttpMessageHandler` を渡す）

## 設計

### 公開 API

| 型 | 役割 |
|---|---|
| `IOllamaClient` / `OllamaClient` | チャット応答（`ChatAsync`。ツール付きのオーバーロードあり）・モデル一覧（`GetModelsAsync`）・モデルの機能（`GetModelCapabilitiesAsync`）の取得。URL（`BaseAddress`）・タイムアウト（`Timeout`）・例外メッセージの言語（`Culture`）を持つ |
| `ChatMessage` / `ChatRole` | 送信するメッセージ（`System` / `User` / `Assistant` / `Tool`）。assistant のツールの呼び出し（`ToolCalls`）、tool の実行したツールの名前（`ToolName`）と呼び出しの ID（`ToolCallId`）を持てる |
| `ChatResult` | 応答結果（思考部分を除いた本文、応答したモデル名、ツールの呼び出し `ToolCalls`） |
| `ToolDefinition` | モデルに渡すツールの定義（名前・説明・引数の型の JSON Schema） |
| `ToolCall` | モデルが要求したツールの呼び出し（名前・引数の JSON オブジェクト・呼び出しの ID `Id`） |
| `OllamaModelInfo` | モデル一覧の 1 件（名前・サイズ・更新日時） |
| `OllamaModelCapabilities` | モデルの機能の一覧（`SupportsTools` でツールへの対応を確認する） |
| `OllamaException` / `OllamaErrorKind` | 本ライブラリが送出する例外と、その原因の種類 |
| `Helpers/ThinkTagRemover` | 思考部分の除去（静的クラス） |
| `Helpers/ToolJson` | ツールの引数の型・呼び出しの引数の JSON をそろえる（静的クラス） |

利用側は `IOllamaClient` を通して利用する。インターフェースなので、利用側のテストではフェイクに差し替えられる。

### エラーの分類

| `OllamaErrorKind` | 発生条件 | 利用側（仕様 2.8）で Discord に返す内容 |
|---|---|---|
| `ConnectionFailed` | `HttpRequestException`（接続拒否・名前解決失敗など） | Ollama に接続できませんでした。 |
| `Timeout` | `Timeout` を超えても応答がない | 応答の生成がタイムアウトしました。 |
| `ModelNotFound` | `ChatAsync` / `GetModelCapabilitiesAsync` で HTTP 404 かつ Ollama 形式のエラー本文 | 応答の生成に失敗しました。 |
| `ServerError` | 上記以外の HTTP 4xx / 5xx | 応答の生成に失敗しました。 |
| `InvalidResponse` | JSON として解釈できない、`message` がない | 応答の生成に失敗しました。 |
| `EmptyResponse` | 思考部分を除いた本文が空で、ツールの呼び出しもない | 応答の生成に失敗しました。 |

- 引数の誤り（モデル名・メッセージ・ツールの名前が空、URL が不正、タイムアウトが 0 以下）は `ArgumentException` 系で送出する。
- 呼び出し元の `CancellationToken` によるキャンセルは `OperationCanceledException` のまま送出し、タイムアウトとは区別する（内部でタイムアウト用の `CancellationTokenSource` を別に持ち、どちらが原因かを判定する）。`HttpClient.Timeout` は無効（無限）にしている。

### ツール（利用側の仕様 7.4）

- ツールは `ChatAsync(model, messages, tools, cancellationToken)` で渡す。`tools` が null または空の場合は、リクエストに `tools` を含めない（従来の `ChatAsync` と同じリクエストになる）。ツールはすべて `type: function` として送る。
- 引数の型（`ToolDefinition.Parameters`）を指定しない場合は、引数のないオブジェクトの型（`{"type":"object","properties":{}}`）を送る。
- 応答の `message.tool_calls` は `ChatResult.ToolCalls` に入れて返す。名前のない呼び出しは除く。引数はオブジェクトにそろえる（オブジェクトを表す JSON の文字列なら解釈し、それ以外は空のオブジェクト）。呼び出しがある場合は、本文が空でもエラーにしない（思考部分だけの本文も空になる）。
- 応答の `tool_calls[].id`（Ollama 0.40.12 は `call_xxxxxxxx` の形で付ける）は `ToolCall.Id` に入れる。付いていなければ null。
- 続けて問い合わせるときは、モデルの応答を `ChatMessage.FromToolCallResult`（assistant の `tool_calls` として、`id` も含めて送る）、ツールの実行結果を `ChatMessage.ToolResult(ToolCall, string)`（`role: tool` と `tool_name`・`tool_call_id` として送る）でメッセージに加える。1 回の応答で同じツールを複数回呼ばれた場合も、ID でどの呼び出しの結果かを示せる。ID を持たない場合は `ChatMessage.ToolResult(string, string)`（ツールの名前だけ）でもよい。`tool_calls` は assistant のとき、`tool_name`・`tool_call_id` は tool のときだけ送り、ID が null なら `id`・`tool_call_id` は送らない。
- ツールに対応していないモデルにツールを渡すと HTTP 400（`ServerError`）になる。ツールを渡す前に、`GetModelCapabilitiesAsync` の `SupportsTools` で確認する。`capabilities` を返さない古い Ollama では、機能の一覧は空（ツールに対応していないもの）として返す。

### URL の扱い

- `BaseAddress` は http / https の絶対 URL のみ受け付け、末尾を `/` にそろえる。API のパス（`api/chat` など）は相対パスとして結合するため、`https://example.com/ollama` のようなパス付きの URL にも対応する。
- 設定画面などで文字列から URL を作るときは `OllamaClient.TryCreateBaseAddress` を使う。

### 例外メッセージの多言語化

- 文言は `Resources/Strings.resx`（日本語、既定のリソース）と `Resources/Strings.en.resx`（英語、サテライトアセンブリ `en/OllamaLib.resources.dll`）で管理し、内部クラス `LibStrings` で取得する（URL やモデル名を埋め込む文言は `LibStrings.Format`）。
- 言語は利用側が `CultureInfo` で指定する（コンストラクターの `culture` 引数、または `client.Culture = culture`）。`en-US` などは `en` のリソースを使い、日本語・英語以外は日本語にフォールバックする。

### スレッド安全性

- `BaseAddress` / `Timeout` / `Culture` の読み書きは `Volatile` / `Interlocked` で行い、各リクエストの開始時に値を読み取って使う。複数のチャンネルから並行して `ChatAsync` を呼んでもよい。
