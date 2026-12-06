namespace PressCenters.Services.Sources.Tests.Ministries
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.Ministries;

    using Xunit;

    public class TourismGovernmentBgSourceTests
    {
        [Theory]
        [InlineData("https://www.tourism.government.bg/bg/kategorii/novini/ministur-angelkova-vsichki-uslugi-na-ministerstvoto-veche-sa-dostupni-s-edin-klik", "novini/ministur-angelkova-vsichki-uslugi-na-ministerstvoto-veche-sa-dostupni-s-edin-klik")]
        [InlineData("https://www.tourism.government.bg/bg/kategorii/novini/nad-8423-mln-sa-vizitite-ot-chuzhdenci-v-bulgariya-za-10-te-meseca-na-2018-g/", "novini/nad-8423-mln-sa-vizitite-ot-chuzhdenci-v-bulgariya-za-10-te-meseca-na-2018-g")]
        [InlineData("https://www.tourism.government.bg/bg/content/ochakvat-se-30-poveche-samoletni-mesta-ot-germaniya-do-blgarskoto-chernomorie-prez-2027-g", "content/ochakvat-se-30-poveche-samoletni-mesta-ot-germaniya-do-blgarskoto-chernomorie-prez-2027-g")]
        public void ExtractIdFromPressUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new TourismGovernmentBgSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseDateShouldReadTheOldSitesArticlesAsLocalTime()
        {
            var result = TourismGovernmentBgSource.ParseDate("2018-12-15T13:51:00Z", 6595);
            Assert.Equal(new DateTime(2018, 12, 15, 13, 51, 0), result);
        }

        [Fact]
        public void ParseDateShouldReadTheNewSitesArticlesAsUtc()
        {
            var result = TourismGovernmentBgSource.ParseDate("2026-12-04T16:09:46Z", 1000043);
            var expected = new DateTime(2026, 12, 4, 16, 9, 46, DateTimeKind.Utc).ToLocalTime();
            Assert.Equal(expected, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.tourism.government.bg/bg/kategorii/novini/ministur-angelkova-osnoven-akcent-v-rabotata-ni-prez-2019-g-shte-e-nasurchavane-na";
            var provider = new TourismGovernmentBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("Министър Ангелкова: Основен акцент в работата ни през 2019 г. ще е насърчаване на вътрешния туризъм и привличането на инвестиции", news.Title);
            Assert.Contains("С майстори в кулинарията подготвяме карта на фестивалите,", news.Content);
            Assert.Contains("всички участващи, заключи министърът на туризма.", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.DoesNotContain("15-12-18-darik_radio", news.Content);
            Assert.DoesNotContain("15 декември 2018", news.Content);
            Assert.DoesNotContain("facebook.com", news.Content);
            Assert.DoesNotContain("print", news.Content);
            Assert.Equal("https://www.tourism.government.bg/sites/default/files/15-12-18-darik_radio.jpeg", news.ImageUrl);
            Assert.Equal(new DateTime(2018, 12, 15, 13, 51, 0), news.PostDate);
            Assert.Equal("novini/ministur-angelkova-osnoven-akcent-v-rabotata-ni-prez-2019-g-shte-e-nasurchavane-na", news.RemoteId);
        }

        [Fact]
        public void ParseRemoteNewsWithoutImageShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.tourism.government.bg/bg/kategorii/novini/ministur-angelkova-s-registur-na-zabelezhitelnostite-shte-privlichame-poveche";
            var provider = new TourismGovernmentBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("Министър Ангелкова: С регистър на забележителностите ще привличаме повече туристи", news.Title);
            Assert.Contains("С бъдещия регистър на туристическите обекти, атракции и забележителности", news.Content);
            Assert.Contains("азиатските туристически пазари, допълни още министър Ангелкова.", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.DoesNotContain("28 ноември 2014", news.Content);
            Assert.DoesNotContain("facebook.com", news.Content);
            Assert.DoesNotContain("print", news.Content);
            Assert.Null(news.ImageUrl);
            Assert.Equal(new DateTime(2014, 11, 28, 10, 31, 0), news.PostDate);
            Assert.Equal("novini/ministur-angelkova-s-registur-na-zabelezhitelnostite-shte-privlichame-poveche", news.RemoteId);
        }

        [Fact]
        public void ParseRemoteNewsFromTheNewSiteShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.tourism.government.bg/bg/kategorii/novini/zamestnik-ministrt-na-turizma-prof-mariela-modeva-otkri-noviya-sezon-v-ski-centr";
            var provider = new TourismGovernmentBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("Заместник-министърът на туризма проф. Мариела Модева откри новия сезон в ски център „Осогово“", news.Title);
            Assert.Contains("Днес бе официално открит сезон 2026/2027 в ски център „Осогово“ край Кюстендил", news.Content);
            Assert.Contains("С общи усилия можем да привличаме повече туристи", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.DoesNotContain("04 декември 2026", news.Content);
            Assert.Equal("https://www.tourism.government.bg/sites/default/files/field/image/1_2.jpg", news.ImageUrl);
            Assert.Equal(new DateTime(2026, 12, 4, 16, 9, 46, DateTimeKind.Utc).ToLocalTime(), news.PostDate);
            Assert.Equal("novini/zamestnik-ministrt-na-turizma-prof-mariela-modeva-otkri-noviya-sezon-v-ski-centr", news.RemoteId);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new TourismGovernmentBgSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }
    }
}
