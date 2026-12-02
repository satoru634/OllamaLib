# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## プロジェクト概要

[Ollama](https://ollama.com/) の REST API クライアントライブラリ。チャット応答の取得（`POST /api/chat`。ツール付きの問い合わせを含む）、モデル一覧の取得（`GET /api/tags`）、モデルの機能の取得（`POST /api/show`）を提供する。

**Ollama 関連のクラスのみ** を置く。Discord などのチャットサービスや UI（WPF など）に関するコードは置かない。外部パッケージには依存せず、`HttpClient` と System.Text.Json だけで実装する。

主な利用先は `DiscordLLMChatBot`（WPF アプリ）で、同リポジトリに Git submodule（`OllamaLib/`）として取り込まれている。機能仕様は利用側リポジトリの `.claude/specification.md` に定められており、本ライブラリの各クラスのコメントにある「仕様 x.x」はその章番号を指す。

## 詳細ドキュメント

タスク開始前に、関連するドキュメントを確認すること。

- 実装状況: @.claude/implementation_status.md
- 技術スタック・設計: @.claude/tech_stack.md
- ディレクトリ構成: @.claude/directory_structure.md
- クラス関係図（Mermaid。クラスの依存関係と主なメンバー）: `.claude/class_diagram.md`

クラス関係図は分量が多いため、常には読み込まない（`@` を付けていない）。クラスの役割や依存関係を調べるときに読むこと。

## ビルド・テスト

```powershell
# ビルド（ライブラリ・テストプロジェクト）
dotnet build OllamaLib.sln

# ユニットテスト実行（xUnit v3）
dotnet test OllamaLib.sln
# 単一テストのみ実行する場合
dotnet test OllamaLib.sln --filter "FullyQualifiedName~ThinkTagRemoverTests"
```

環境によっては `dotnet test` が xunit.v3 のテストを検出できないことがある（既知の環境依存事象）。その場合は `OllamaLibTests/bin/Debug/net8.0/OllamaLibTests.exe` を直接実行する（xunit.v3 の in-process ランナー）ことでテスト結果を確認できる。

ユニットテストは実際の Ollama に接続しない（`FakeHttpMessageHandler` で HTTP 通信を差し替える）。

## 開発ルール

- ファイルの変更や追加を行う前に、作業ブランチを切ること。
- クラスを追加・変更したら、対応するユニットテストを追加すること（テストフレームワーク: xUnit v3、配置先: `OllamaLibTests/<同じ名前空間>/`）。
- ユニットテストがパスするまで次の実装に進まないこと。
- 指示があるまでコミットしないこと。
- ファイルやディレクトリ構成を変更した場合は、CLAUDE.md および `.claude` 配下に記載の該当箇所も変更する。
- 主な機能・公開 API の使い方・動作環境を変えた場合は、`README.md`（日本語）と `README.en.md`（英語）の両方を更新する。
- クラスを追加・削除した場合や、クラスの役割・依存関係・主なメンバーを変えた場合は、`.claude/class_diagram.md` も更新する。利用側リポジトリの `.claude/class_overview.md`・`.claude/class_diagram.md` にも本ライブラリのクラスを載せているため、利用側にも反映する。
- プルリクマージ後は、作業ブランチをローカル・リモート共に削除し、master ブランチを最新にする。利用側リポジトリの submodule 参照も更新する。

## コーディング規約

- 非同期メソッドは必ず `async`/`await` を使用（`Task.Result` / `.Wait()` 禁止）
- nullable 有効化済み（`Nullable` / `ImplicitUsings` 有効）
- 公開 API には日本語の XML ドキュメントコメントを付ける（`GenerateDocumentationFile` 有効）
- 通信・応答に関するエラーは `OllamaException`（原因の種類 `OllamaErrorKind` 付き）に変換して送出する。ただし呼び出し元によるキャンセルは `OperationCanceledException` のまま送出する
- Ollama API の JSON に対応する型（DTO）は `internal` にし、公開 API には出さない
- HTTP 通信に依存しない処理は `Helpers/` の静的クラスに切り出し、ユニットテストで網羅する
- 例外メッセージなど利用者の目に触れる文言は、コードに直接書かず `Resources/Strings.resx`（日本語、既定）と `Resources/Strings.en.resx`（英語）の両方に追加し、`LibStrings.Get` / `LibStrings.Format` で取得する。カルチャは利用側から渡された値（`OllamaClient.Culture`）を使う
