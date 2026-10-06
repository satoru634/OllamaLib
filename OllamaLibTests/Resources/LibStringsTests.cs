using System.Globalization;
using OllamaLib.Resources;

namespace OllamaLibTests.Resources
{
    public class LibStringsTests
    {
        private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja");
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

        [Fact]
        public void DefaultCulture_IsJapanese()
        {
            Assert.Equal("ja", LibStrings.DefaultCulture.Name);
        }

        [Fact]
        public void Get_Japanese_ReturnsJapaneseText()
        {
            Assert.Equal("モデルが指定されていません。", LibStrings.Get("Error_ModelEmpty", Japanese));
        }

        [Fact]
        public void Get_English_ReturnsEnglishText()
        {
            Assert.Equal("The model is not specified.", LibStrings.Get("Error_ModelEmpty", English));
        }

        [Fact]
        public void Get_EnglishRegionalCulture_ReturnsEnglishText()
        {
            Assert.Equal("The model is not specified.", LibStrings.Get("Error_ModelEmpty", CultureInfo.GetCultureInfo("en-GB")));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("fr")]
        public void Get_NullOrUnsupportedCulture_FallsBackToJapanese(string? cultureName)
        {
            CultureInfo? culture = cultureName == null ? null : CultureInfo.GetCultureInfo(cultureName);

            Assert.Equal("モデルが指定されていません。", LibStrings.Get("Error_ModelEmpty", culture));
        }

        [Fact]
        public void Get_UnknownKey_ReturnsKey()
        {
            Assert.Equal("No_Such_Key", LibStrings.Get("No_Such_Key", Japanese));
        }

        [Fact]
        public void Format_EmbedsArguments()
        {
            Assert.Equal("モデル「gemma3:12b」が見つかりません。", LibStrings.Format("Error_ModelNotFound", Japanese, "gemma3:12b"));
            Assert.Equal("The model \"gemma3:12b\" was not found.", LibStrings.Format("Error_ModelNotFound", English, "gemma3:12b"));
        }

        [Fact]
        public void AllKeys_ExistInBothLanguages_WithDifferentText()
        {
            IReadOnlyCollection<string> defaultKeys = LibStrings.GetKeys(CultureInfo.InvariantCulture, tryParents: false);
            IReadOnlyCollection<string> englishKeys = LibStrings.GetKeys(English, tryParents: false);

            Assert.NotEmpty(defaultKeys);
            Assert.Equal(defaultKeys.OrderBy(k => k), englishKeys.OrderBy(k => k));
            Assert.All(defaultKeys, key => Assert.NotEqual(LibStrings.Get(key, Japanese), LibStrings.Get(key, English)));
        }
    }
}
