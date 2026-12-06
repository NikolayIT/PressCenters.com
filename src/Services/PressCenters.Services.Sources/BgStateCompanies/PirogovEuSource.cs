namespace PressCenters.Services.Sources.BgStateCompanies
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    using AngleSharp.Dom;

    using PressCenters.Common;

    /// <summary>
    /// УМБАЛСМ "Н.И.Пирогов".
    /// </summary>
    public class PirogovEuSource : BaseSource
    {
        public override string BaseUrl { get; } = "https://pirogov.eu/";

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications("bg/novini_c61", "main article a", "_p", 5);

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            for (var page = 1; page <= 200; page++)
            {
                var news = this.GetPublications($"bg/novini_c61/{page}", "main article a", "_p", throwOnEmpty: false);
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

        internal override string ExtractIdFromUrl(string url) => url.GetLastStringBetween("_p", ".html", url);

        protected override RemoteNews ParseDocument(IDocument document, string url)
        {
            // The site was redesigned in 2026-11 (same addresses and ids): the header holds the date and the title, a
            // hero row the lead image and a summary, then the ".prose" body and an optional gallery.
            var section = document.QuerySelector("main section");
            var title = section?.QuerySelector("h1.page-title")?.TextContent?.Trim();
            var timeAsString = section?.QuerySelector("time[datetime]")?.GetAttribute("datetime");
            var contentElement = section?.QuerySelector(".prose");
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(timeAsString) || contentElement == null)
            {
                return null;
            }

            var time = DateTime.ParseExact(timeAsString.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

            // The first lightbox link is the lead image when there is one, otherwise the first picture of the gallery.
            var imageUrl = section.QuerySelector("a.glightbox")?.GetAttribute("href");

            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement.InnerHtml.Trim();

            // Keep the gallery under the text (it is often what the text points to: "Виж галерията").
            var gallery = contentElement.ParentElement?.QuerySelector(".grid[data-controller=lightbox]");
            if (gallery != null)
            {
                this.NormalizeUrlsRecursively(gallery);
                content += gallery.OuterHtml;
            }

            return new RemoteNews(title, content, time, imageUrl);
        }
    }
}
