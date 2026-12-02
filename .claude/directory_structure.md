# ディレクトリ構成

```
OllamaLib/                                  <- リポジトリルート
  OllamaLib.sln
  README.md                                 <- リポジトリの説明（日本語。概要・主な機能・使い方・ビルドとテスト）
  README.en.md                              <- README.md の英語版
  CLAUDE.md
  .claude/                                  <- Claude Code 向けドキュメント（実装状況・技術スタック・ディレクトリ構成・クラス関係図 class_diagram.md）
  OllamaLib/                                <- クラスライブラリ（net8.0、外部パッケージなし）
    OllamaLib.csproj
    OllamaException.cs                      <- 本ライブラリが送出する例外と、原因の種類（OllamaErrorKind）
    Helpers/
      ThinkTagRemover.cs                    <- 応答本文から思考部分（<think>…</think>）を除去
      ToolJson.cs                           <- ツールの引数の型・呼び出しの引数の JSON をそろえる
    Models/
      ChatMessage.cs                        <- 送信するメッセージと役割（ChatRole。ツールの呼び出し・実行結果を含む）
      ChatResult.cs                         <- チャットの応答結果（ツールの呼び出しを含む）
      OllamaModelInfo.cs                    <- モデル一覧の 1 件
      OllamaModelCapabilities.cs            <- モデルの機能（POST /api/show の capabilities）
      ToolDefinition.cs                     <- モデルに渡すツールの定義
      ToolCall.cs                           <- モデルが要求したツールの呼び出し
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
      ToolJsonTests.cs
    Models/
      ChatMessageTests.cs                   <- ツールの呼び出し・実行結果のメッセージ、ChatResult の既定値
      OllamaModelCapabilitiesTests.cs
    Resources/
      LibStringsTests.cs                    <- 日本語・英語・フォールバック、書式、キーの一致
    Services/
      OllamaClientTests.cs                  <- リクエスト内容・応答の解釈・エラー分類・タイムアウト／キャンセル・ツール・モデルの機能
```
