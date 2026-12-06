namespace PressCenters.Services.Sources.Tests.BgInstitutions
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.BgInstitutions;

    using Xunit;

    public class AspGovernmentBgSourceTests
    {
        [Theory]
        [InlineData("https://asp.government.bg/bg/novini-i-akcenti-asp/3-ti-dekemvri-mezhdunaroden-den-na-horata-s-uvrezhdaniya/", "3-ti-dekemvri-mezhdunaroden-den-na-horata-s-uvrezhdaniya")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new AspGovernmentBgSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://asp.government.bg/bg/novini-i-akcenti-asp/asp-publikuva-informaciya-otnosno-celevata-pomosh-za-posreshane-na-kolednite-i-velikdenskite-praznici/";
            var provider = new AspGovernmentBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("АСП публикува информация относно целевата помощ за посрещане на коледните и великденските празници", news.Title);
            Assert.Contains("Във връзка с постъпили запитвания, Агенцията за социално подпомагане предоставя информация", news.Content);
            Assert.Contains("могат да се обърнат към ДСП по настоящ адрес", news.Content);
            Assert.DoesNotContain("Следваща", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.Equal(new DateTime(2026, 11, 27), news.PostDate);
            Assert.Null(news.ImageUrl);
            Assert.Equal("asp-publikuva-informaciya-otnosno-celevata-pomosh-za-posreshane-na-kolednite-i-velikdenskite-praznici", news.RemoteId);
        }

        [Fact]
        public void ParseRemoteNewsShouldListTheAttachedDocuments()
        {
            var provider = new AspGovernmentBgSource();
            var news = provider.GetPublication("https://asp.government.bg/bg/novini-i-akcenti-asp/informatsiya-po-proekt-i-az-imam-semeystvo/");
            Assert.Equal("ИНФОРМАЦИЯ ПО ПРОЕКТ „И АЗ ИМАМ СЕМЕЙСТВО”", news.Title);
            Assert.Equal(new DateTime(2012, 8, 16), news.PostDate);
            Assert.Contains(">za website_ASP_Priemime.doc</a></li></ul>", news.Content);
            Assert.Contains("<a href=\"https://asp.government.bg/uploaded/files/external/", news.Content);
            Assert.DoesNotContain("word48.svg", news.Content);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new AspGovernmentBgSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }
    }
}
