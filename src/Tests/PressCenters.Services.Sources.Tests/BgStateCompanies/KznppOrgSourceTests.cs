namespace PressCenters.Services.Sources.Tests.BgStateCompanies
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.BgStateCompanies;

    using Xunit;

    public class KznppOrgSourceTests
    {
        [Theory]
        [InlineData("https://www.kznpp.org/bg/novini/687-ZAVARShI-GODIShNIYaT-REMONT-NA-ShESTI-BLOK-NA-AETs-%E2%80%9EKOZLODUY%E2%80%9D", "687")]
        [InlineData("https://www.kznpp.org/bg/novini/688-KAM-12%3A00-Ch.-NA-20-NOEMVRI-MOShtNOSTTA-NA-6-BLOK-NA-%E2%80%9EAETs-KOZLODUY%E2%80%9D-EAD-E-79%25-I", "688")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new KznppOrgSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.kznpp.org/bg/novini/687-ZAVARShI-GODIShNIYaT-REMONT-NA-ShESTI-BLOK-NA-AETs-%E2%80%9EKOZLODUY%E2%80%9D";
            var provider = new KznppOrgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("ЗАВЪРШИ ГОДИШНИЯТ РЕМОНТ НА ШЕСТИ БЛОК НА АЕЦ „КОЗЛОДУЙ”", news.Title);
            Assert.Contains("завърши плановият годишен ремонт на шести енергоблок", news.Content);
            Assert.DoesNotContain("17.11.2026", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.Equal(new DateTime(2026, 11, 17), news.PostDate);
            Assert.Equal("https://www.kznpp.org/upload/39165/Unit6_2026-1.jpg", news.ImageUrl);
            Assert.Equal("687", news.RemoteId);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new KznppOrgSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }
    }
}
