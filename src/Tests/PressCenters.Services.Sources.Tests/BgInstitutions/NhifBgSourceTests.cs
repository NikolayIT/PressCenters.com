namespace PressCenters.Services.Sources.Tests.BgInstitutions
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.BgInstitutions;

    using Xunit;

    public class NhifBgSourceTests
    {
        [Theory]
        [InlineData("https://www.nhif.bg/bg/news/1113", "1113")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new NhifBgSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.nhif.bg/bg/news/1113";
            var provider = new NhifBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("Всяко евро, изплатено за неизвършена дейност, е отнето от нечие реално лечение", news.Title);
            Assert.Contains("Нов стандарт в контрола на НЗОК", news.Content);
            Assert.DoesNotContain("page-title", news.Content);
            Assert.DoesNotContain("24/11/2026", news.Content);
            Assert.DoesNotContain("breadcrumb", news.Content);
            Assert.Equal(new DateTime(2026, 11, 24), news.PostDate);
            Assert.Equal("https://www.nhif.bg/upload/33397/ajVMMJ_edited.jpg", news.ImageUrl);
            Assert.Equal("1113", news.RemoteId);
        }

        [Fact]
        public void ParseRemoteNewsWithGalleryShouldDropItsButtons()
        {
            var provider = new NhifBgSource();
            var news = provider.GetPublication("https://www.nhif.bg/bg/news/1111");
            Assert.Equal("Предвидимост, прозрачност и контрол – основни акценти в лекарствената политика на НЗОК", news.Title);
            Assert.DoesNotContain("Предишна", news.Content);
            Assert.DoesNotContain("Следваща", news.Content);
            Assert.Equal("https://www.nhif.bg/upload/33366/IMG_E3914.jpg", news.ImageUrl);
        }

        [Fact]
        public void ParseRemoteNewsShouldDecodeTheHiddenEmails()
        {
            var provider = new NhifBgSource();
            var news = provider.GetPublication("https://www.nhif.bg/bg/news/1116");
            Assert.Contains("nzok@nhif.bg", news.Content);
            Assert.Contains("mailto:nzok@nhif.bg", news.Content);
            Assert.DoesNotContain("email-protection", news.Content);
            Assert.DoesNotContain("[email", news.Content);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new NhifBgSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }
    }
}
