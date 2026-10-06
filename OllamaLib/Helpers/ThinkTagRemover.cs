using System.Text.RegularExpressions;

namespace OllamaLib.Helpers
{
    /// <summary>
    /// 応答本文から思考部分（<c>&lt;think&gt;…&lt;/think&gt;</c>）を取り除く（利用側の仕様 2.6）。
    /// </summary>
    public static partial class ThinkTagRemover
    {
        private const string OpenTag = "<think>";
        private const string CloseTag = "</think>";

        /// <summary>閉じている思考ブロック（複数行・複数個所に対応）。</summary>
        [GeneratedRegex(@"<think>.*?</think>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
        private static partial Regex ClosedBlockRegex();

        /// <summary>
        /// 思考部分を取り除き、前後の空白を除いた本文を返す。
        /// <list type="bullet">
        /// <item>閉じている <c>&lt;think&gt;…&lt;/think&gt;</c> ブロックはすべて取り除く。</item>
        /// <item>開始タグがなく終了タグ <c>&lt;/think&gt;</c> だけがある場合は、先頭から最初の終了タグまでを取り除く。</item>
        /// <item>開始タグだけがあり閉じていない場合（生成の途中で打ち切られた場合）は、開始タグ以降をすべて取り除く。</item>
        /// </list>
        /// </summary>
        /// <param name="content">応答本文</param>
        /// <returns>思考部分を取り除いた本文</returns>
        public static string Remove(string? content)
        {
            if (string.IsNullOrEmpty(content))
            {
                return string.Empty;
            }

            string result = content;

            // 開始タグがテンプレート側にあるモデルでは、本文が思考の続きから始まり、終了タグだけが現れる
            int firstClose = result.IndexOf(CloseTag, StringComparison.OrdinalIgnoreCase);
            int firstOpen = result.IndexOf(OpenTag, StringComparison.OrdinalIgnoreCase);
            if (firstClose >= 0 && (firstOpen < 0 || firstClose < firstOpen))
            {
                result = result[(firstClose + CloseTag.Length)..];
            }

            result = ClosedBlockRegex().Replace(result, string.Empty);

            int unclosedOpen = result.IndexOf(OpenTag, StringComparison.OrdinalIgnoreCase);
            if (unclosedOpen >= 0)
            {
                result = result[..unclosedOpen];
            }

            return result.Trim();
        }
    }
}
