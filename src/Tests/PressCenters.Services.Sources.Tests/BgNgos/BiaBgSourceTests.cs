namespace PressCenters.Services.Sources.Tests.BgNgos
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.BgNgos;

    using Xunit;

    public class BiaBgSourceTests
    {
        [Theory]
        [InlineData("https://www.bia-bg.com/news/view/36939/", "36939")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new BiaBgSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.bia-bg.com/news/view/36939/";
            var provider = new BiaBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("Бизнесът в България през 2025 г.: повече предприятия, ръст на инвестициите и продажбите, увеличение на заетостта и заплатите", news.Title);
            Assert.Contains("Окончателните данни на НСИ очертават динамика на икономическата активност в България през 2025 г.", news.Content);
            Assert.DoesNotContain("<script", news.Content);
            Assert.DoesNotContain("chrome-extension", news.Content);
            Assert.DoesNotContain("30.11.2026", news.Content);
            Assert.DoesNotContain("2026-11-30-nsi2025.png", news.Content);
            Assert.Equal(new DateTime(2026, 11, 30), news.PostDate);
            Assert.Equal("https://www.bia-bg.com/uploads/new1/2026-11-30-nsi2025.png", news.ImageUrl);
            Assert.Equal("36939", news.RemoteId);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new BiaBgSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }

        [Fact]
        public void GetAllNewsShouldPostTheListPages()
        {
            var provider = new BiaBgSource();
            var result = provider.GetAllPublications().Take(12).ToList();
            Assert.Equal(12, result.Count);
            Assert.Equal(12, result.Select(x => x.RemoteId).Distinct().Count());
        }
    }
}
