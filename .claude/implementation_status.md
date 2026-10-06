# 実装状況

## 実装済み

`DiscordLLMChatBot` のフェーズ 2 として、チャットボットに必要な最低限の機能を実装済み。

| 機能 | クラス | 利用側の仕様 |
|---|---|---|
| チャット応答の取得（`POST /api/chat`、ストリーミングなし） | `Services/OllamaClient`（`IOllamaClient`）の `ChatAsync` | 2.4 |
| 思考部分の除去（`<think>…</think>`、終了タグのみ、閉じていない開始タグ） | `Helpers/ThinkTagRemover` | 2.6 |
| タイムアウト（既定 300 秒）・キャンセル | `OllamaClient.Timeout`、各メソッドの `CancellationToken` | 2.8 |
| エラーの分類（接続失敗・タイムアウト・モデル未検出・サーバーエラー・不正な応答・空の応答） | `OllamaException` / `OllamaErrorKind` | 2.8 |
| モデル一覧の取得（`GET /api/tags`、名前順） | `OllamaClient.GetModelsAsync` | 3.6 |
| URL の検証・正規化（設定画面の入力チェック用） | `OllamaClient.TryCreateBaseAddress` | 3.4 |
| 例外メッセージの日本語・英語対応 | `Resources/LibStrings`、`Strings.resx` / `Strings.en.resx` | 2.8 |

### 挙動に関する補足（Ollama 0.35.1 で確認）

- `think` パラメーターは送らない。思考に対応していないモデルに `think: true` を送ると HTTP 400（`"<モデル>" does not support thinking`）になるため。思考部分は `message.thinking`（無視する）か、`message.content` 内の `<think>` タグ（`ThinkTagRemover` で除去する）で返る。
- 存在しないモデルを指定すると HTTP 404 と `{"error":"model '<モデル>' not found"}` が返る。Ollama 形式のエラー本文を伴う 404 だけを `ModelNotFound` とし、それ以外の 404（URL の誤りで別のサーバーに届いた場合など）は `ServerError` とする。
- モデルの初回読み込みには数十秒かかることがある（`gemma3:12b` で約 37 秒）。既定のタイムアウト 300 秒はこれを考慮した値。
- `BaseAddress` / `Timeout` / `Culture` は利用中でも変更でき、変更後に開始したリクエストから反映される。

## テストの範囲

- `Helpers/ThinkTagRemover`、`Resources/LibStrings`、`OllamaException` はユニットテストで網羅している。
- `OllamaClient` は `FakeHttpMessageHandler` で HTTP 通信を差し替え、リクエストの内容（URL・メソッド・JSON 本文、`think` を送らないこと）、正常応答の解釈、各種エラーの分類、タイムアウトとキャンセルの区別、言語の切り替えをテストしている。
- 実際の Ollama 0.35.1（`gemma3:12b`）に対して、モデル一覧・チャット応答・モデル未検出・接続失敗の動作を手動で確認済み。

## 今後の候補

- 応答のストリーミング（`stream: true` の NDJSON の逐次読み込み）。利用側の仕様 6 章「将来の拡張」
- 接続確認（`GET /api/version`）。利用側の仕様 6 章「将来の拡張」
- 画像入力（マルチモーダルモデル）への対応
