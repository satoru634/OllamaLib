using OllamaLib;

namespace OllamaLibTests
{
    public class OllamaExceptionTests
    {
        [Fact]
        public void Constructor_SetsAllProperties()
        {
            HttpRequestException inner = new HttpRequestException("inner");

            OllamaException ex = new OllamaException(OllamaErrorKind.ServerError, "エラー", inner, 500);

            Assert.Equal(OllamaErrorKind.ServerError, ex.Kind);
            Assert.Equal("エラー", ex.Message);
            Assert.Same(inner, ex.InnerException);
            Assert.Equal(500, ex.StatusCode);
        }

        [Fact]
        public void Constructor_Defaults_InnerAndStatusCodeAreNull()
        {
            OllamaException ex = new OllamaException(OllamaErrorKind.EmptyResponse, "空");

            Assert.Null(ex.InnerException);
            Assert.Null(ex.StatusCode);
        }
    }
}
