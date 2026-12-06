namespace PressCenters.Services.Sources.Tests.BgStateCompanies
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.BgStateCompanies;

    using Xunit;

    public class BulgargazBgSourceTests
    {
        [Theory]
        [InlineData("https://www.bulgargaz.bg/bg/news/2078", "2078")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new BulgargazBgSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.bulgargaz.bg/bg/news/2078";
            var provider = new BulgargazBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("„Булгаргаз“ настоява за споразумение с „Топлофикация София“ за близо 302 млн. евро неплатени задължения за 2024 г.", news.Title);
            Assert.Contains("39 неплатени фактури", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.Equal(new DateTime(2026, 11, 25), news.PostDate);
            Assert.Null(news.ImageUrl);
            Assert.Equal("2078", news.RemoteId);
        }

        [Fact]
        public void ParseRemoteNewsHeadedJustPressReleaseShouldUseItsFirstSentence()
        {
            var provider = new BulgargazBgSource();
            var news = provider.GetPublication("https://www.bulgargaz.bg/bg/news/2243");
            Assert.StartsWith("Във връзка с изказването на председателя на Столичния общински съвет", news.Title);
            Assert.True(news.Title.Length <= 203);
            Assert.Equal(new DateTime(2026, 12, 2), news.PostDate);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new BulgargazBgSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }
    }
}
