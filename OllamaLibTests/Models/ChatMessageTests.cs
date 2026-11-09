using System.Text.Json;
using OllamaLib.Models;

namespace OllamaLibTests.Models
{
    public class ChatMessageTests
    {
        [Fact]
        public void Constructor_HasNoToolFields()
        {
            ChatMessage message = new ChatMessage(ChatRole.User, "こんにちは");

            Assert.Null(message.ToolCalls);
            Assert.Null(message.ToolName);
            Assert.Null(message.ToolCallId);
        }

        [Fact]
        public void FromToolCallResult_CopiesContentAndToolCalls()
        {
            ToolCall call = new ToolCall("get_current_time", JsonDocument.Parse("{}").RootElement.Clone());
            ChatResult result = new ChatResult("確認します。", "qwen3") { ToolCalls = new[] { call } };

            ChatMessage message = ChatMessage.FromToolCallResult(result);

            Assert.Equal(ChatRole.Assistant, message.Role);
            Assert.Equal("確認します。", message.Content);
            Assert.Same(call, Assert.Single(message.ToolCalls!));
        }

        [Fact]
        public void ToolResult_SetsRoleAndToolName()
        {
            ChatMessage message = ChatMessage.ToolResult("get_current_time", "2026-11-08T10:00:00+09:00");

            Assert.Equal(ChatRole.Tool, message.Role);
            Assert.Equal("get_current_time", message.ToolName);
            Assert.Equal("2026-11-08T10:00:00+09:00", message.Content);
            Assert.Null(message.ToolCallId);
        }

        [Fact]
        public void ToolResult_FromToolCall_SetsToolNameAndCallId()
        {
            ToolCall call = new ToolCall("get_weather", JsonDocument.Parse("""{"city":"東京"}""").RootElement.Clone()) { Id = "call_1" };

            ChatMessage message = ChatMessage.ToolResult(call, "晴れ");

            Assert.Equal(ChatRole.Tool, message.Role);
            Assert.Equal("get_weather", message.ToolName);
            Assert.Equal("call_1", message.ToolCallId);
            Assert.Equal("晴れ", message.Content);
        }

        [Fact]
        public void ToolResult_FromToolCallWithoutId_HasNoCallId()
        {
            ToolCall call = new ToolCall("get_current_time", JsonDocument.Parse("{}").RootElement.Clone());

            ChatMessage message = ChatMessage.ToolResult(call, "10:00");

            Assert.Equal("get_current_time", message.ToolName);
            Assert.Null(message.ToolCallId);
        }

        [Fact]
        public void ToolResult_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ChatMessage.ToolResult((string)null!, "x"));
            Assert.Throws<ArgumentNullException>(() => ChatMessage.ToolResult("t", null!));
            Assert.Throws<ArgumentNullException>(() => ChatMessage.ToolResult((ToolCall)null!, "x"));
            ToolCall call = new ToolCall("t", JsonDocument.Parse("{}").RootElement.Clone());
            Assert.Throws<ArgumentNullException>(() => ChatMessage.ToolResult(call, null!));
        }

        [Fact]
        public void ChatResult_DefaultHasNoToolCalls()
        {
            ChatResult result = new ChatResult("応答", "m");

            Assert.Empty(result.ToolCalls);
            Assert.False(result.HasToolCalls);
        }
    }
}
