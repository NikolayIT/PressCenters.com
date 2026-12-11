namespace PressCenters.Services.Sources.MainNews
{
    public class SportalBgMainNewsProvider : BaseMainNewsProvider
    {
        public override string BaseUrl { get; } = "https://sportal.bg";

        public override RemoteMainNews GetMainNews()
        {
            var document = this.GetDocument(this.BaseUrl);

            // The lead story is the first item of the "leading" block under the video carousel at the top of the page.
            var linkElement = document.QuerySelector(".leading-section .leading-item a.post__item");
            var title = linkElement?.QuerySelector(".post__text .title")?.TextContent?.Trim();
            var url = this.MakeAbsoluteUrl(linkElement?.GetAttribute("href"));

            var imageElement = linkElement?.QuerySelector("img.post__img");
            var imageUrl = this.MakeAbsoluteUrl(imageElement?.GetAttribute("src"));

            return new RemoteMainNews(title, url, imageUrl);
        }
    }
}
