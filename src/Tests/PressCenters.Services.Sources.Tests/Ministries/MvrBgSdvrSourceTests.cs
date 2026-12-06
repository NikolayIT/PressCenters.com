namespace PressCenters.Services.Sources.Tests.Ministries
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.Ministries;

    using Xunit;

    public class MvrBgSdvrSourceTests
    {
        [Theory]
        [InlineData("https://www.mvr.bg/sdvr/информационен-център/пресцентър/новини/94851", "новини/94851")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new MvrBgSdvrSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.mvr.bg/sdvr/информационен-център/пресцентър/новини/94851";
            var provider = new MvrBgSdvrSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("Дилър на наркотици е задържан при поредна успешна акция на полицаи от столичното Четвърто районно управление", news.Title);
            Assert.Contains("Иззети са над 600 грама марихуана", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.Equal(new DateTime(2026, 12, 4), news.PostDate);
            Assert.Equal("https://www.mvr.bg/upload/350548/20261118_112349.jpg", news.ImageUrl);
            Assert.Equal("новини/94851", news.RemoteId);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new MvrBgSdvrSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }
    }
}
