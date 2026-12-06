namespace PressCenters.Services.Sources.Tests.BgStateCompanies
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.BgStateCompanies;

    using Xunit;

    public class PirogovEuSourceTests
    {
        [Theory]
        [InlineData("https://pirogov.eu/bg/v-pirogov-ima-patsient-s-imeto-staiko-staikov_p1749.html", "1749")]
        [InlineData("https://pirogov.eu/bg/news-1100_p1100.html", "1100")]
        [InlineData("https://pirogov.eu/bg/iamn-ne-otkri-narusheniya-v-pirogov-pri-sluchaya-s-deteto-ot-etropole_p10014.html", "10014")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new PirogovEuSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://pirogov.eu/bg/pirogov-otkri-i-detski-gripen-kabinet_p1747.html";
            var provider = new PirogovEuSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("\"Пирогов\" откри и детски грипен кабинет", news.Title);
            Assert.Contains("УМБАЛСМ \"Н. И. ПИРОГОВ\" откри и детски грипен кабинет. След като", news.Content);
            Assert.Contains("От там те ще бъдат насочени към грипния кабинет за възрастни.", news.Content);
            Assert.DoesNotContain("facebook", news.Content);
            Assert.DoesNotContain("glightbox", news.Content);
            Assert.DoesNotContain("Свързани статии", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.Equal("https://pirogov.eu/media/cache/resolve/thumbnail_xl/legacy/images/201901/202d0ea69185aa2bf4a80c494fe427aacd9903d5.jpg", news.ImageUrl);
            Assert.Equal(new DateTime(2019, 1, 28), news.PostDate);
            Assert.Equal("1747", news.RemoteId);
        }

        [Fact]
        public void ParseRemoteNewsWithoutImageShouldWorkCorrectly()
        {
            const string NewsUrl = "https://pirogov.eu/bg/news-1102_p1102.html";
            var provider = new PirogovEuSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("Стартира Курс по микрохирургия с международен лектор", news.Title);
            Assert.Contains("Световноизвестният специалист по микрохирургия проф. Едгар Бимер", news.Content);
            Assert.Contains("микрохирургичните дейности като присажадане на тъкани и органи.", news.Content);
            Assert.DoesNotContain("facebook", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.Null(news.ImageUrl);
            Assert.Equal(new DateTime(2012, 9, 29), news.PostDate);
            Assert.Equal("1102", news.RemoteId);
        }

        [Fact]
        public void ParseRemoteNewsWithGalleryShouldWorkCorrectly()
        {
            const string NewsUrl = "https://pirogov.eu/bg/iamn-ne-otkri-narusheniya-v-pirogov-pri-sluchaya-s-deteto-ot-etropole_p10014.html";
            var provider = new PirogovEuSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("ИАМН не откри нарушения в \"Пирогов\" при случая с детето от Етрополе", news.Title);
            Assert.Contains("Изпълнителната агенция \"Медицински надзор\" връчи на \"Пирогов\" констативен протокол", news.Content);
            Assert.Contains("https://pirogov.eu/media/cache/resolve/thumbnail_lg/web_file/202612/20261204091146-6b1283d2d8927.jpg", news.Content);
            Assert.DoesNotContain("Свързани статии", news.Content);
            Assert.Equal("https://pirogov.eu/media/cache/resolve/thumbnail_xl/web_file/202612/20261204091126-6b1283be07ee6.jpg", news.ImageUrl);
            Assert.Equal(new DateTime(2026, 12, 4), news.PostDate);
            Assert.Equal("10014", news.RemoteId);
        }

        [Fact]
        public void GetLatestPublicationsShouldReturnResults()
        {
            var provider = new PirogovEuSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }
    }
}
