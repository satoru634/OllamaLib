# OllamaLib

[日本語](README.md) | English

A .NET client library for the [Ollama](https://ollama.com/) REST API. It provides chat responses (including requests with tools), the model list, and model capabilities. It has no external package dependencies and runs on `HttpClient` and System.Text.Json only.

It was written as the Ollama part of [DiscordLLMChatBot](https://github.com/satoru634/DiscordLLMChatBot) (a Discord chatbot that uses a local LLM), which includes it as a Git submodule. It contains no code for chat services such as Discord, or for a UI.

## Features

- **Chat responses** (`POST /api/chat`): Sends a conversation (`system` / `user` / `assistant`) and receives the whole response at once (no streaming).
- **Removing the thinking part**: Removes `<think>…</think>` produced by reasoning models (such as qwen3 and deepseek-r1) from the text (including unclosed tags and a missing opening tag). The `think` parameter is not sent, leaving the behavior to the model's default.
- **Tools**: Passes tool definitions (`tools`) and receives the tool calls requested by the model (`tool_calls`). Results can be sent back with the call ID.
- **Model list** (`GET /api/tags`) and **model capabilities** (`capabilities` of `POST /api/show`, to check whether a model supports tools).
- **Timeout and cancellation**: Distinguishes the timeout (300 seconds by default) from cancellation by the caller (`CancellationToken`).
- **Error classification**: Connection failure, timeout, model not found, server error, invalid response, and empty response can be told apart with `OllamaException.Kind`.
- **Localized exception messages**: Exception messages are available in Japanese (default) and English.

## Requirements

- .NET 8
- Ollama (tested with 0.35.1 and 0.40.12; model capabilities and tools were tested with 0.40.12)

## Usage

No NuGet package is published. Get the repository (for example, as a submodule) and use it as a project reference.

```powershell
git submodule add https://github.com/satoru634/OllamaLib.git OllamaLib
dotnet add <YourProject>.csproj reference OllamaLib/OllamaLib/OllamaLib.csproj
```

### Chat

```csharp
using System.Globalization;
using OllamaLib;
using OllamaLib.Models;
using OllamaLib.Services;

var client = new OllamaClient(new Uri("http://localhost:11434"), CultureInfo.GetCultureInfo("en"));

// Model list
foreach (OllamaModelInfo model in await client.GetModelsAsync())
{
    Console.WriteLine(model.Name);
}

// Chat (pass the conversation in chronological order)
var messages = new List<ChatMessage>
{
    new(ChatRole.System, "You are a friendly assistant."),
    new(ChatRole.User, "Hello"),
};

try
{
    ChatResult result = await client.ChatAsync("gemma3:12b", messages);
    Console.WriteLine(result.Content); // The thinking part (<think>…</think>) is already removed
}
catch (OllamaException ex)
{
    // Tell the cause apart with ex.Kind (ConnectionFailed, Timeout, ModelNotFound, ...)
    Console.WriteLine($"{ex.Kind}: {ex.Message}");
}
```

### Tools

If you pass tools to a model that does not support them, Ollama returns HTTP 400. Check with `GetModelCapabilitiesAsync` first.

```csharp
const string model = "gemma4:12b";

OllamaModelCapabilities capabilities = await client.GetModelCapabilitiesAsync(model);
if (capabilities.SupportsTools)
{
    var tools = new[] { new ToolDefinition("get_current_time", "Returns the current date and time.") };
    ChatResult result = await client.ChatAsync(model, messages, tools);
    while (result.HasToolCalls)
    {
        // Add the model's calls and the tool results, then ask again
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

For a tool with arguments, pass the argument types as a JSON Schema (`JsonElement`) in the third parameter of `ToolDefinition`.

### Notes

- The endpoint (`BaseAddress`), the timeout (`Timeout`), and the language of exception messages (`Culture`) can be changed later. You may call `ChatAsync` concurrently from multiple threads.
- To build a URL from a string, use `OllamaClient.TryCreateBaseAddress` to check that it is an absolute http / https URL. URLs with a path (such as `https://example.com/ollama`) are also supported.
- Cancellation by the caller is thrown as `OperationCanceledException`, distinguished from the timeout (`OllamaErrorKind.Timeout`).

## Build and test

```powershell
dotnet build OllamaLib.sln
dotnet test OllamaLib.sln
```

The tests do not connect to Ollama (HTTP communication is replaced). In some environments, `dotnet test` cannot discover the xUnit v3 tests. In that case, run `OllamaLibTests/bin/Debug/net8.0/OllamaLibTests.exe` directly.

## License

[MIT License](LICENSE)
