namespace PressCenters.Services.Sources.BgInstitutions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    using AngleSharp.Dom;

    /// <summary>
    /// Агенция за социално подпомагане.
    /// </summary>
    public class AspGovernmentBgSource : BaseSource
    {
        private const string ListUrl = "bg/novini-i-akcenti-asp/";

        public override string BaseUrl { get; } = "https://asp.government.bg/";

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications(ListUrl, "a.news-card", count: 5);

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            for (var page = 1; page <= 300; page++)
            {
                var news = this.GetPublications($"{ListUrl}?page={page}", "a.news-card", throwOnEmpty: false);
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

        protected override RemoteNews ParseDocument(IDocument document, string url)
        {
            var title = document.QuerySelector("h1#news-title")?.TextContent?.Trim();
            var timeAsString = document.QuerySelector("time.news-article-date")?.GetAttribute("datetime");
            var contentElement = document.QuerySelector(".news-article .page-rich-text");
            if (string.IsNullOrWhiteSpace(title) || contentElement == null
                || !DateTime.TryParseExact(timeAsString, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }

            var imageUrl = contentElement.QuerySelector("img")?.GetAttribute("src");

            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement.InnerHtml.Trim();

            return new RemoteNews(title, content, time, imageUrl);
        }
    }
}
