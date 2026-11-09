using System.Text.Json;

namespace OllamaLib.Helpers
{
    /// <summary>
    /// ツールの定義・呼び出しで扱う JSON の値をそろえる。
    /// </summary>
    public static class ToolJson
    {
        private static readonly JsonElement EmptyObject = Parse("{}");
        private static readonly JsonElement EmptyParameters = Parse("""{"type":"object","properties":{}}""");

        /// <summary>
        /// ツールの引数の型（JSON Schema）をそろえる。未設定・null の場合は、引数のないオブジェクトの型にする。
        /// それ以外はそのまま（複製して）返す。
        /// </summary>
        /// <param name="parameters">引数の型</param>
        public static JsonElement NormalizeParameters(JsonElement parameters)
        {
            return parameters.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
                ? EmptyParameters
                : parameters.Clone();
        }

        /// <summary>
        /// モデルが付けたツールの呼び出しの引数を、JSON のオブジェクトにそろえる。
        /// オブジェクトはそのまま（複製して）返す。オブジェクトを表す JSON の文字列は解釈して返す。
        /// それ以外（未設定・null・解釈できない文字列・配列など）は空のオブジェクトにする。
        /// </summary>
        /// <param name="arguments">引数</param>
        public static JsonElement NormalizeArguments(JsonElement arguments)
        {
            switch (arguments.ValueKind)
            {
                case JsonValueKind.Object:
                    return arguments.Clone();
                case JsonValueKind.String:
                    try
                    {
                        JsonElement parsed = Parse(arguments.GetString()!);
                        return parsed.ValueKind == JsonValueKind.Object ? parsed : EmptyObject;
                    }
                    catch (JsonException)
                    {
                        return EmptyObject;
                    }

                default:
                    return EmptyObject;
            }
        }

        private static JsonElement Parse(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
    }
}
