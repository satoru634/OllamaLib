# ディレクトリ構成

```
OllamaLib/                                  <- リポジトリルート
  OllamaLib.sln
  CLAUDE.md
  .claude/                                  <- Claude Code 向けドキュメント
  OllamaLib/                                <- クラスライブラリ（net8.0、外部パッケージなし）
    OllamaLib.csproj
    OllamaException.cs                      <- 本ライブラリが送出する例外と、原因の種類（OllamaErrorKind）
    Helpers/
      ThinkTagRemover.cs                    <- 応答本文から思考部分（<think>…</think>）を除去
    Models/
      ChatMessage.cs                        <- 送信するメッセージと役割（ChatRole）
      ChatResult.cs                         <- チャットの応答結果
      OllamaModelInfo.cs                    <- モデル一覧の 1 件
    Resources/
      Strings.resx                          <- メッセージ文言（日本語、既定）
      Strings.en.resx                       <- メッセージ文言（英語）
      LibStrings.cs                         <- 文言をカルチャ指定で取得する内部クラス
    Services/
      IOllamaClient.cs                      <- Ollama クライアントのインターフェース
      OllamaClient.cs                       <- HttpClient による実装
      OllamaApiModels.cs                    <- Ollama API の JSON に対応する内部用の型（DTO）
  OllamaLibTests/                           <- xUnit v3 テストプロジェクト（本体と同じ名前空間構成）
    OllamaLibTests.csproj
    OllamaExceptionTests.cs
    Fakes/
      FakeHttpMessageHandler.cs             <- HTTP 通信を差し替えるテスト用ハンドラー
    Helpers/
      ThinkTagRemoverTests.cs
    Resources/
      LibStringsTests.cs                    <- 日本語・英語・フォールバック、書式、キーの一致
    Services/
      OllamaClientTests.cs                  <- リクエスト内容・応答の解釈・エラー分類・タイムアウト／キャンセル
```
