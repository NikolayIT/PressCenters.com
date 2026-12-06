namespace PressCenters.Services.Sources.Tests.MainNews
{
    using AngleSharp.Html.Parser;

    using PressCenters.Services.Sources.MainNews;

    using Xunit;

    public class CnnMainNewsProviderTests
    {
        // The homepage as of 2026-12, cut down: the top story in a "standard" zone, then a "lead-plus-headlines" zone that
        // leads with the never-changing "Catch up" video card the provider used to pick (the tile froze on 2026-11-18).
        private const string HomepageWithVideoLead = @"
<div class=""container container_standard"">
  <ul>
    <li class=""card container__item"">
      <a class=""container__link container__link--type-article"" href=""/2026/12/04/politics/us-fighter-down"">
        <div class=""container__item-media""><img class=""image__dam-img"" src=""https://media.cnn.com/api/v1/images/stellar/prod/fighter.jpg?c=16x9"" /></div>
        <div class=""container__headline""><span class=""container__headline-text"">US investigating downed fighter jet</span></div>
      </a>
    </li>
  </ul>
</div>
<div class=""container container_lead-plus-headlines"">
  <ul>
    <li class=""card container__item"">
      <a class=""container__link container__link--type-video"" href=""/videos/fast/cnni-fast"">
        <img class=""image__dam-img"" src=""https://media.cnn.com/api/v1/images/stellar/prod/cnn-headlines-logo.png"" />
        <span class=""container__headline-text"">Catch up on today’s global news</span>
      </a>
    </li>
  </ul>
</div>";

        // A video card first in the document, the first article card (with its own picture) after it.
        private const string HomepageWithVideoFirst = @"
<div class=""container container_lead-plus-headlines"">
  <ul>
    <li class=""card container__item"">
      <a class=""container__link container__link--type-video"" href=""/videos/fast/cnni-fast"">
        <img class=""image__dam-img"" src=""https://media.cnn.com/logo.png"" />
        <span class=""container__headline-text"">Catch up on today’s global news</span>
      </a>
    </li>
    <li class=""card container__item"">
      <a class=""container__link container__link--type-article"" href=""https://edition.cnn.com/2026/12/05/us/story"">
        <span class=""container__headline-text"">The real top story.</span>
      </a>
      <a class=""container__link container__link--type-article"" href=""https://edition.cnn.com/2026/12/05/us/story"">
        <img class=""image__dam-img"" src=""https://media.cnn.com/story.jpg"" />
      </a>
    </li>
  </ul>
</div>";

        [Fact]
        public void ParseMainNewsShouldTakeTheFirstArticleCard()
        {
            var document = new HtmlParser().ParseDocument(HomepageWithVideoLead);
            var news = new CnnMainNewsProvider().ParseMainNews(document);
            Assert.Equal("US investigating downed fighter jet", news.Title);
            Assert.Equal("https://edition.cnn.com/2026/12/04/politics/us-fighter-down", news.OriginalUrl);
            Assert.Equal("https://media.cnn.com/api/v1/images/stellar/prod/fighter.jpg?c=16x9", news.ImageUrl);
        }

        [Fact]
        public void ParseMainNewsShouldSkipVideoCards()
        {
            var document = new HtmlParser().ParseDocument(HomepageWithVideoFirst);
            var news = new CnnMainNewsProvider().ParseMainNews(document);
            Assert.Equal("The real top story", news.Title);
            Assert.Equal("https://edition.cnn.com/2026/12/05/us/story", news.OriginalUrl);
            Assert.Equal("https://media.cnn.com/story.jpg", news.ImageUrl);
        }

        [Fact]
        public void GetMainNewsShouldWorkCorrectly()
        {
            var provider = new CnnMainNewsProvider();
            var news = provider.GetMainNews();
            Assert.NotNull(news.Title);
            Assert.True(news.Title.Length >= 10);
            Assert.Contains("cnn.com", news.OriginalUrl);
            Assert.StartsWith("https", news.OriginalUrl);
            Assert.DoesNotContain("/videos/", news.OriginalUrl);
            Assert.StartsWith("https", news.ImageUrl);
            Assert.DoesNotContain("data:image", news.ImageUrl);
        }
    }
}
