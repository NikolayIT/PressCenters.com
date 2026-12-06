namespace PressCenters.Services.Sources.Tests.BgInstitutions
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.BgInstitutions;

    using Xunit;

    public class DfzBgSourceTests
    {
        [Theory]
        [InlineData("https://www.dfz.bg/bg/-/утвърдени-са-ставките-по-извънредната-помощ-за-г", "утвърдени-са-ставките-по-извънредната-помощ-за-г")]
        [InlineData("https://www.dfz.bg/bg/-/%D1%81%D1%82%D0%BE%D0%BF%D0%B0%D0%BD%D0%B8%D1%82%D0%B5-1", "стопаните-1")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new DfzBgSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.dfz.bg/bg/-/утвърдени-са-ставките-по-извънредната-помощ-за-г";
            var provider = new DfzBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("Утвърдени са ставките по извънредната помощ за газьол и торове заради кризата в Близкия изток (Иранска помощ)", news.Title);
            Assert.Contains("заявления за подпомагане са подали общо 33 338 земеделски стопани", news.Content);
            Assert.Contains("За газьол – 0,44 евро/литър", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.DoesNotContain("Извънредни схеми за подпомагане", news.Content);
            Assert.Equal(new DateTime(2026, 12, 4), news.PostDate.Date);
            Assert.StartsWith("https://www.dfz.bg/documents/20121/1316731/slidertr-2.jpg", news.ImageUrl);
            Assert.Equal("утвърдени-са-ставките-по-извънредната-помощ-за-г", news.RemoteId);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new DfzBgSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }

        [Fact]
        public void GetAllNewsShouldReadTheSecondPage()
        {
            var provider = new DfzBgSource();
            var result = provider.GetAllPublications().Take(8).ToList();
            Assert.Equal(8, result.Count);
            Assert.Equal(8, result.Select(x => x.RemoteId).Distinct().Count());
        }
    }
}
