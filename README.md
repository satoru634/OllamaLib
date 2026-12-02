# OllamaLib

日本語 | [English](README.en.md)

[Ollama](https://ollama.com/) の REST API を呼び出す .NET のクライアントライブラリです。チャットの応答（ツール付きの問い合わせを含む）、モデルの一覧、モデルの機能の取得を提供します。外部のパッケージには依存せず、`HttpClient` と System.Text.Json だけで動きます。

[DiscordLLMChatBot](https://github.com/satoru634/DiscordLLMChatBot)（ローカルの LLM を使う Discord のチャットボット）の Ollama 部分として作ったもので、同リポジトリに Git submodule として取り込まれています。Discord などのチャットサービスや UI のコードは含みません。

## 主な機能

- **チャットの応答**（`POST /api/chat`）: 会話（`system` / `user` / `assistant`）を送って、応答をまとめて受け取ります（ストリーミングなし）。
- **思考部分の除去**: 推論の過程を出力するモデル（qwen3・deepseek-r1 など）の `<think>…</think>` を本文から取り除きます（閉じていない・開始タグがない場合も）。`think` パラメーターは送らず、モデルの既定の動作に任せます。
- **ツール**: ツールの定義（`tools`）を渡し、モデルが要求したツールの呼び出し（`tool_calls`）を受け取ります。実行結果は、呼び出しの ID を付けて送り返せます。
- **モデルの一覧**（`GET /api/tags`）と **モデルの機能**（`POST /api/show` の `capabilities`。ツールに対応しているかどうかの確認）。
- **タイムアウトと中断**: タイムアウト（既定 300 秒）と、呼び出し元による中断（`CancellationToken`）を区別します。
- **エラーの分類**: 接続できない・タイムアウト・モデルが見つからない・サーバーのエラー・不正な応答・空の応答を、`OllamaException.Kind` で見分けられます。
- **例外メッセージの多言語化**: 例外のメッセージを日本語（既定）・英語で返します。

## 動作環境

- .NET 8
- Ollama（動作を確認したバージョン: 0.35.1、0.40.12。モデルの機能とツールは 0.40.12 で確認）

## 使い方

NuGet のパッケージは公開していません。リポジトリを取得して（submodule として取り込むなど）、プロジェクト参照で使います。

```powershell
git submodule add https://github.com/satoru634/OllamaLib.git OllamaLib
dotnet add <あなたのプロジェクト>.csproj reference OllamaLib/OllamaLib/OllamaLib.csproj
```

### チャット

```csharp
using OllamaLib;
using OllamaLib.Models;
using OllamaLib.Services;

var client = new OllamaClient(new Uri("http://localhost:11434"));

// モデルの一覧
foreach (OllamaModelInfo model in await client.GetModelsAsync())
{
    Console.WriteLine(model.Name);
}

// チャット（会話は古い順に渡す）
var messages = new List<ChatMessage>
{
    new(ChatRole.System, "あなたは親切なアシスタントです。"),
    new(ChatRole.User, "こんにちは"),
};

try
{
    ChatResult result = await client.ChatAsync("gemma3:12b", messages);
    Console.WriteLine(result.Content); // 思考部分（<think>…</think>）は取り除き済み
}
catch (OllamaException ex)
{
    // ex.Kind で原因を見分ける（ConnectionFailed・Timeout・ModelNotFound など）
    Console.WriteLine($"{ex.Kind}: {ex.Message}");
}
```

### ツール

ツールに対応していないモデルにツールを渡すと、Ollama は HTTP 400 を返します。先に `GetModelCapabilitiesAsync` で確認してください。

```csharp
const string model = "gemma4:12b";

OllamaModelCapabilities capabilities = await client.GetModelCapabilitiesAsync(model);
if (capabilities.SupportsTools)
{
    var tools = new[] { new ToolDefinition("get_current_time", "現在の日時を返します。") };
    ChatResult result = await client.ChatAsync(model, messages, tools);
    while (result.HasToolCalls)
    {
        // モデルの呼び出しと、ツールの実行結果を加えて問い合わせ直す
        messages.Add(ChatMessage.FromToolCallResult(result));
        foreach (ToolCall call in result.ToolCalls)
        {
            messages.Add(ChatMessage.ToolResult(call, DateTimeOffset.Now.ToString("O")));
        }

        result = await client.ChatAsync(model, messages, tools);
    }

    Console.WriteLine(result.Content);
}
```

引数を持つツールは、`ToolDefinition` の 3 つ目の引数に、引数の型を JSON Schema（`JsonElement`）で渡します。

### 注意点

- 接続先は `BaseAddress`、タイムアウトは `Timeout`、例外メッセージの言語は `Culture` で、あとから変えられます。複数のスレッドから並行して `ChatAsync` を呼んでもかまいません。
- 文字列から URL を作るときは、`OllamaClient.TryCreateBaseAddress` で http / https の絶対 URL かどうかを確かめられます。パス付きの URL（`https://example.com/ollama` など）にも対応しています。
- 呼び出し元による中断は `OperationCanceledException` のまま送出し、タイムアウト（`OllamaErrorKind.Timeout`）とは区別します。

## ビルドとテスト

```powershell
dotnet build OllamaLib.sln
dotnet test OllamaLib.sln
```

テストは実際の Ollama には接続しません（HTTP の通信を差し替えています）。環境によっては `dotnet test` が xUnit v3 のテストを検出できないことがあります。その場合は、`OllamaLibTests/bin/Debug/net8.0/OllamaLibTests.exe` を直接実行してください。

## ライセンス

[MIT License](LICENSE)
