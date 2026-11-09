# 実装状況

## 実装済み

`DiscordLLMChatBot` のフェーズ 2 として、チャットボットに必要な最低限の機能を実装済み。フェーズ 8（LLM が使えるツール）のタスク 8-1 で、ツール付きの問い合わせとモデルの機能の取得を追加した。

| 機能 | クラス | 利用側の仕様 |
|---|---|---|
| チャット応答の取得（`POST /api/chat`、ストリーミングなし） | `Services/OllamaClient`（`IOllamaClient`）の `ChatAsync` | 2.4 |
| 思考部分の除去（`<think>…</think>`、終了タグのみ、閉じていない開始タグ） | `Helpers/ThinkTagRemover` | 2.6 |
| タイムアウト（既定 300 秒）・キャンセル | `OllamaClient.Timeout`、各メソッドの `CancellationToken` | 2.8 |
| エラーの分類（接続失敗・タイムアウト・モデル未検出・サーバーエラー・不正な応答・空の応答） | `OllamaException` / `OllamaErrorKind` | 2.8 |
| モデル一覧の取得（`GET /api/tags`、名前順） | `OllamaClient.GetModelsAsync` | 3.6 |
| URL の検証・正規化（設定画面の入力チェック用） | `OllamaClient.TryCreateBaseAddress` | 3.4 |
| 例外メッセージの日本語・英語対応 | `Resources/LibStrings`、`Strings.resx` / `Strings.en.resx` | 2.8 |
| ツール付きの問い合わせ（`tools` の送信、`tool_calls` の受け取り、ツールの呼び出し・実行結果のメッセージの送信） | `OllamaClient.ChatAsync`（`tools` 付きのオーバーロード）、`Models/ToolDefinition` / `ToolCall`、`ChatRole.Tool`、`Helpers/ToolJson` | 7.4.1 |
| モデルの機能の取得（`POST /api/show` の `capabilities`） | `OllamaClient.GetModelCapabilitiesAsync`、`Models/OllamaModelCapabilities` | 7.4.2 |

### 挙動に関する補足（Ollama 0.35.1 で確認）

- `think` パラメーターは送らない。思考に対応していないモデルに `think: true` を送ると HTTP 400（`"<モデル>" does not support thinking`）になるため。思考部分は `message.thinking`（無視する）か、`message.content` 内の `<think>` タグ（`ThinkTagRemover` で除去する）で返る。
- 存在しないモデルを指定すると HTTP 404 と `{"error":"model '<モデル>' not found"}` が返る。Ollama 形式のエラー本文を伴う 404 だけを `ModelNotFound` とし、それ以外の 404（URL の誤りで別のサーバーに届いた場合など）は `ServerError` とする。
- モデルの初回読み込みには数十秒かかることがある（`gemma3:12b` で約 37 秒）。既定のタイムアウト 300 秒はこれを考慮した値。
- `BaseAddress` / `Timeout` / `Culture` は利用中でも変更でき、変更後に開始したリクエストから反映される。

### 挙動に関する補足（Ollama 0.40.12 で確認）

- `POST /api/show` は `capabilities` を返す（`gemma:latest` は `["completion"]`、`gemma3:12b` は `["completion","vision"]`）。存在しないモデルでは HTTP 404 と `{"error":"model '<モデル>' not found"}` が返るため、`ChatAsync` と同じく `ModelNotFound` とする。
- ツールに対応していないモデルに `tools` を渡すと、HTTP 400 と `{"error":"registry.ollama.ai/library/<モデル> does not support tools"}` が返る（`ServerError`）。利用側は、先に `GetModelCapabilitiesAsync` で対応を確認する。
- ツールに対応したモデル（`gemma4:12b`。`capabilities` は `["completion","vision","audio","tools","thinking"]`）で、ツールの呼び出しを含む応答を確認した。
  - `message.content` は空で、`message.tool_calls` に `{"id":"call_xxxxxxxx","function":{"index":0,"name":"...","arguments":{...}}}` の形で返る（`arguments` はオブジェクト）。思考部分は `message.thinking` に分けて返る。
  - 1 回の応答で同じツールを複数回呼ぶことがある（「東京と大阪の天気」で `get_weather` を 2 回）。どの呼び出しの結果かを示せるよう、`id` を `ToolCall.Id` として受け取り、assistant の `tool_calls` に `id` を、tool の結果に `tool_call_id` を付けて送り返す（`ChatMessage.ToolResult(ToolCall, string)`）。
  - 実行結果を送り返すと、結果を使った本文が返る。ツールを渡しても、ツールが不要な発言（あいさつなど）にはツールを呼ばずに本文を返す。
  - `GET /api/tags` の各モデルにも `capabilities` が含まれる（本ライブラリでは使わず、`POST /api/show` で取得する）。

## テストの範囲

- `Helpers/ThinkTagRemover`、`Resources/LibStrings`、`OllamaException` はユニットテストで網羅している。
- `OllamaClient` は `FakeHttpMessageHandler` で HTTP 通信を差し替え、リクエストの内容（URL・メソッド・JSON 本文、`think` を送らないこと）、正常応答の解釈、各種エラーの分類、タイムアウトとキャンセルの区別、言語の切り替えをテストしている。
- 実際の Ollama 0.35.1（`gemma3:12b`）に対して、モデル一覧・チャット応答・モデル未検出・接続失敗の動作を手動で確認済み。
- ツール付きの問い合わせは、送るリクエスト（`tools`、assistant の `tool_calls` と `id`、tool の `tool_name` と `tool_call_id`。ツールを渡さないとき・ID がないときは送らないこと）、`tool_calls` の解釈（ID の受け取り・引数がオブジェクトを表す文字列の場合・名前のない呼び出しの除外・本文が空でも呼び出しがあれば成功）、ツールに対応していないモデルのエラーをテストしている。`Helpers/ToolJson` はユニットテストで網羅している。
- 実際の Ollama 0.40.12 に対して、モデルの機能の取得・モデル未検出・ツールに対応していないモデルへのツール付きの問い合わせ（HTTP 400）・ツールなしの問い合わせ（従来どおり応答する）を手動で確認済み。ツールに対応したモデル（`gemma4:12b`）で、ツールの呼び出しの受け取り（引数なし・引数あり・同じツールの複数回の呼び出し）、ID 付きでの実行結果の送り返しと最終的な本文の受け取りも確認済み。

## 今後の候補

- 応答のストリーミング（`stream: true` の NDJSON の逐次読み込み）。利用側の仕様 6 章「将来の拡張」
- 接続確認（`GET /api/version`）。利用側の仕様 6 章「将来の拡張」
- 画像入力（マルチモーダルモデル）への対応
