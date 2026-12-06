namespace PressCenters.Services.Sources.BgStateCompanies
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;

    using AngleSharp.Dom;

    /// <summary>
    /// АЕЦ "Козлодуй" ЕАД.
    /// </summary>
    public class KznppOrgSource : BaseSource
    {
        private const string LinkSelector = ".information a.link--clear";

        public override string BaseUrl { get; } = "https://www.kznpp.org/";

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications("bg/novini", LinkSelector, count: 5);

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            for (var page = 1; page <= 300; page++)
            {
                var news = this.GetPublications($"bg/novini?p={page}", LinkSelector, throwOnEmpty: false);
                Console.WriteLine($"Page {page} => {news.Count} news");
                if (news.Count == 0)
                {
                    yield break;
                }

                foreach (var remoteNews in news)
                {
                    yield return remoteNews;
                }
            }
        }

        // "/bg/novini/687-ZAVARShI-GODIShNIYaT-REMONT-..." => "687"
        internal override string ExtractIdFromUrl(string url) =>
            WebUtility.UrlDecode(new Uri(url.Trim().Trim('/')).Segments[^1]).Split('-')[0];

        protected override RemoteNews ParseDocument(IDocument document, string url)
        {
            var titleElement = document.QuerySelector("main .module--image h2.title--part");
            var contentElement = titleElement?.ParentElement;
            var timeElement = contentElement?.Children.FirstOrDefault(x => x.LocalName == "p");
            if (titleElement == null || timeElement == null
                || !DateTime.TryParseExact(timeElement.TextContent.Trim(), "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }

            var title = titleElement.TextContent.Trim();
            contentElement.RemoveRecursively(titleElement);
            contentElement.RemoveRecursively(timeElement);

            var imageElement = contentElement.QuerySelector("a.colorbox[href]");
            var imageUrl = imageElement?.GetAttribute("href") ?? contentElement.QuerySelector("img")?.GetAttribute("src");

            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement.InnerHtml.Trim();

            return new RemoteNews(title, content, time, imageUrl);
        }
    }
}
