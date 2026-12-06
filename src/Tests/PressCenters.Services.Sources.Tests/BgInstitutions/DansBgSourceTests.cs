namespace PressCenters.Services.Sources.Tests.BgInstitutions
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.BgInstitutions;

    using Xunit;

    public class DansBgSourceTests
    {
        [Theory]
        [InlineData("https://www.dans.bg/bg/news/1129", "1129")]
        [InlineData("https://www.dans.bg/bg/news/1130/", "1130")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new DansBgSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Theory]
        [InlineData("На 24.11.2026 г. служители на ДАНС проведоха операция.", 2026, 11, 24)]
        [InlineData("На 5 ноември 2026 г. служители на ДАНС и ГДБОП-МВР...", 2026, 11, 5)]
        [InlineData("Съгласно заповед от 2 Октомври 2025 г. и решение от 03.10.2025 г.", 2025, 10, 2)]
        [InlineData("Срокът изтича на 31.12.2099 г., а операцията е от 01.02.2026 г.", 2026, 2, 1)]
        public void FindDateShouldReturnTheFirstPastDateInTheText(string text, int year, int month, int day)
        {
            Assert.Equal(new DateTime(year, month, day), DansBgSource.FindDate(text));
        }

        [Theory]
        [InlineData("Позиция на ДАНС във връзка с публикации в медиите.")]
        [InlineData("Номер 99.99.2026 не е дата.")]
        [InlineData("")]
        [InlineData(null)]
        public void FindDateShouldReturnNullWithoutADate(string text)
        {
            Assert.Null(DansBgSource.FindDate(text));
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.dans.bg/bg/news/1129";
            var provider = new DansBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("При съвместна специализирана операция на ДАНС и НАП са проверени офиси на юридически лица – небанкови институции, предоставящи кредити на потребители", news.Title);
            Assert.Contains("са проверени общо 14 офиса на юридически лица", news.Content);
            Assert.Contains("във взаимодействие с други институции и органите на прокуратурата.", news.Content);
            Assert.DoesNotContain("gallery-item__listing", news.Content);
            Assert.DoesNotContain(news.Title, news.Content);
            Assert.Equal(new DateTime(2026, 11, 18), news.PostDate);
            Assert.Null(news.ImageUrl);
            Assert.Equal("1129", news.RemoteId);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new DansBgSource();
            var result = provider.GetLatestPublications().ToList();
            Assert.Equal(5, result.Count);
            Assert.All(result, x => Assert.NotEqual(DateTime.MinValue, x.PostDate));
        }

        [Fact]
        public void GetAllNewsShouldSkipTheNewestNewsRepeatedOnEveryPage()
        {
            // 12 news on a page, each page followed by the same 4 newest ones: 26 news reach into the third page.
            var provider = new DansBgSource();
            var result = provider.GetAllPublications().Take(26).ToList();
            Assert.Equal(26, result.Count);
            Assert.Equal(26, result.Select(x => x.RemoteId).Distinct().Count());
            Assert.All(result, x => Assert.NotEqual(DateTime.MinValue, x.PostDate));
        }
    }
}
