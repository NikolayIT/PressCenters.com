namespace PressCenters.Services.Sources.MainNews
{
    using System.Linq;

    using AngleSharp.Dom;

    public class CnnMainNewsProvider : BaseMainNewsProvider
    {
        public override string BaseUrl => "https://edition.cnn.com";

        public override RemoteMainNews GetMainNews() => this.ParseMainNews(this.GetDocument(this.BaseUrl));

        // The top story is the first article card on the homepage. Its zone changes during the day (a "standard" or a
        // "lead-plus-headlines" container), and since 2026-11 the "lead-plus-headlines" zone may lead with a video card
        // that never changes ("Catch up on today's global news", /videos/fast/cnni-fast), which froze the tile. So take
        // the first headline whose card links to an article (container__link--type-article), in document order, and the
        // first picture of that card (or, failing that, of its zone).
        internal RemoteMainNews ParseMainNews(IDocument document)
        {
            var headlines = document.QuerySelectorAll(".container__headline-text");
            var headlineElement = headlines.FirstOrDefault(
                                      x => x.Closest("a")?.ClassList.Contains("container__link--type-article") == true)
                                  ?? headlines.FirstOrDefault(x => x.Closest("a")?.GetAttribute("href")?.Contains("/videos/") == false);

            var title = headlineElement?.TextContent?.Trim().Trim('.').Trim();
            var url = this.MakeAbsoluteUrl(headlineElement?.Closest("a")?.GetAttribute("href"));

            var imageElement = headlineElement?.Closest(".card")?.QuerySelector("img.image__dam-img")
                               ?? headlineElement?.Closest(".container")?.QuerySelector("img.image__dam-img");
            var imageUrl = this.MakeAbsoluteUrl(imageElement?.GetAttribute("src"));

            return new RemoteMainNews(title, url, imageUrl);
        }
    }
}
