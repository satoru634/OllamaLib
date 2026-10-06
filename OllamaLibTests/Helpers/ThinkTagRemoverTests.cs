using OllamaLib.Helpers;

namespace OllamaLibTests.Helpers
{
    public class ThinkTagRemoverTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Remove_NullOrEmpty_ReturnsEmpty(string? content)
        {
            Assert.Equal(string.Empty, ThinkTagRemover.Remove(content));
        }

        [Fact]
        public void Remove_NoTags_OnlyTrims()
        {
            Assert.Equal("こんにちは", ThinkTagRemover.Remove("\n こんにちは \n"));
        }

        [Fact]
        public void Remove_ClosedBlockAtStart_RemovesBlock()
        {
            Assert.Equal("答えは 42 です。", ThinkTagRemover.Remove("<think>\n考え中…\n</think>\n\n答えは 42 です。"));
        }

        [Fact]
        public void Remove_MultipleBlocks_RemovesAll()
        {
            Assert.Equal("前半後半", ThinkTagRemover.Remove("<think>a</think>前半<think>b\nc</think>後半"));
        }

        [Fact]
        public void Remove_UpperCaseTags_RemovesBlock()
        {
            Assert.Equal("本文", ThinkTagRemover.Remove("<THINK>思考</THINK>本文"));
        }

        [Fact]
        public void Remove_OnlyCloseTag_RemovesUpToCloseTag()
        {
            Assert.Equal("回答です。", ThinkTagRemover.Remove("ユーザーは挨拶している。\n</think>\n回答です。"));
        }

        [Fact]
        public void Remove_CloseTagBeforeAnotherBlock_RemovesBoth()
        {
            Assert.Equal("回答", ThinkTagRemover.Remove("思考1</think>回答<think>思考2</think>"));
        }

        [Fact]
        public void Remove_UnclosedOpenTag_RemovesFromOpenTag()
        {
            Assert.Equal("途中まで", ThinkTagRemover.Remove("途中まで<think>考えている途中で打ち切られ"));
        }

        [Theory]
        [InlineData("<think>思考だけ</think>")]
        [InlineData("<think>思考だけ")]
        [InlineData("思考だけ</think>  ")]
        public void Remove_OnlyThinking_ReturnsEmpty(string content)
        {
            Assert.Equal(string.Empty, ThinkTagRemover.Remove(content));
        }

        [Fact]
        public void Remove_TagLikeTextWithoutThink_NotChanged()
        {
            Assert.Equal("<thinking> は別のタグです", ThinkTagRemover.Remove("<thinking> は別のタグです"));
        }
    }
}
