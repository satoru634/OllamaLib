# 技術スタック

## OllamaLib

- .NET 8（`net8.0`。UI に依存しないため Windows 固有の TFM にはしない）
- `HttpClient` + System.Text.Json（いずれも .NET 標準。外部パッケージには依存しない）
- 動作確認した Ollama のバージョン: 0.35.1

## テスト

- xUnit v3（`xunit.v3` 3.2.2）+ Microsoft.NET.Test.Sdk + coverlet.collector
- テストプロジェクト: `OllamaLibTests`（`OutputType=Exe`。xunit.v3 の in-process ランナーとして直接実行できる）
- HTTP 通信は `Fakes/FakeHttpMessageHandler` で差し替える（`OllamaClient` のコンストラクターに `HttpMessageHandler` を渡す）

## 設計

### 公開 API

| 型 | 役割 |
|---|---|
| `IOllamaClient` / `OllamaClient` | チャット応答（`ChatAsync`）・モデル一覧（`GetModelsAsync`）の取得。URL（`BaseAddress`）・タイムアウト（`Timeout`）・例外メッセージの言語（`Culture`）を持つ |
| `ChatMessage` / `ChatRole` | 送信するメッセージ（`System` / `User` / `Assistant`） |
| `ChatResult` | 応答結果（思考部分を除いた本文と、応答したモデル名） |
| `OllamaModelInfo` | モデル一覧の 1 件（名前・サイズ・更新日時） |
| `OllamaException` / `OllamaErrorKind` | 本ライブラリが送出する例外と、その原因の種類 |
| `Helpers/ThinkTagRemover` | 思考部分の除去（静的クラス） |

利用側は `IOllamaClient` を通して利用する。インターフェースなので、利用側のテストではフェイクに差し替えられる。

### エラーの分類

| `OllamaErrorKind` | 発生条件 | 利用側（仕様 2.8）で Discord に返す内容 |
|---|---|---|
| `ConnectionFailed` | `HttpRequestException`（接続拒否・名前解決失敗など） | Ollama に接続できませんでした。 |
| `Timeout` | `Timeout` を超えても応答がない | 応答の生成がタイムアウトしました。 |
| `ModelNotFound` | `ChatAsync` で HTTP 404 かつ Ollama 形式のエラー本文 | 応答の生成に失敗しました。 |
| `ServerError` | 上記以外の HTTP 4xx / 5xx | 応答の生成に失敗しました。 |
| `InvalidResponse` | JSON として解釈できない、`message` がない | 応答の生成に失敗しました。 |
| `EmptyResponse` | 思考部分を除いた本文が空 | 応答の生成に失敗しました。 |

- 引数の誤り（モデル名・メッセージが空、URL が不正、タイムアウトが 0 以下）は `ArgumentException` 系で送出する。
- 呼び出し元の `CancellationToken` によるキャンセルは `OperationCanceledException` のまま送出し、タイムアウトとは区別する（内部でタイムアウト用の `CancellationTokenSource` を別に持ち、どちらが原因かを判定する）。`HttpClient.Timeout` は無効（無限）にしている。

### URL の扱い

- `BaseAddress` は http / https の絶対 URL のみ受け付け、末尾を `/` にそろえる。API のパス（`api/chat` など）は相対パスとして結合するため、`https://example.com/ollama` のようなパス付きの URL にも対応する。
- 設定画面などで文字列から URL を作るときは `OllamaClient.TryCreateBaseAddress` を使う。

### 例外メッセージの多言語化

- 文言は `Resources/Strings.resx`（日本語、既定のリソース）と `Resources/Strings.en.resx`（英語、サテライトアセンブリ `en/OllamaLib.resources.dll`）で管理し、内部クラス `LibStrings` で取得する（URL やモデル名を埋め込む文言は `LibStrings.Format`）。
- 言語は利用側が `CultureInfo` で指定する（コンストラクターの `culture` 引数、または `client.Culture = culture`）。`en-US` などは `en` のリソースを使い、日本語・英語以外は日本語にフォールバックする。

### スレッド安全性

- `BaseAddress` / `Timeout` / `Culture` の読み書きは `Volatile` / `Interlocked` で行い、各リクエストの開始時に値を読み取って使う。複数のチャンネルから並行して `ChatAsync` を呼んでもよい。
