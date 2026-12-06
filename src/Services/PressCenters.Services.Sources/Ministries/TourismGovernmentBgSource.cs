namespace PressCenters.Services.Sources.Ministries
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    using AngleSharp.Dom;

    /// <summary>
    /// Министерство на туризма.
    /// </summary>
    public class TourismGovernmentBgSource : BaseSource
    {
        // In 2026-11 the site moved to a new Drupal. The old site's articles were carried over with node ids below this
        // one; the articles written on the new site start at it.
        internal const int FirstNewSiteNodeId = 1000000;

        public override string BaseUrl { get; } = "https://www.tourism.government.bg/";

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications("bg/kategorii/novini", "article[data-history-node-id] h2 a", count: 5);

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            // The new site lists the old site's news too, but under other addresses (another transliteration of the
            // title, some under /bg/content/), so their ids differ from the ones already in the database. Stop at the
            // first of them instead of importing them a second time.
            for (var page = 0; page < 1000; page++)
            {
                var document = this.Parser.ParseDocument(
                    this.ReadStringFromUrl($"{this.BaseUrl}bg/kategorii/novini?page={page}"));
                var articles = document.QuerySelectorAll("article[data-history-node-id]");
                if (articles.Length == 0)
                {
                    yield break;
                }

                foreach (var article in articles)
                {
                    if (!int.TryParse(article.GetAttribute("data-history-node-id"), out var nodeId)
                        || nodeId < FirstNewSiteNodeId)
                    {
                        Console.WriteLine($"Page {page}: reached the old site's news (node {nodeId})");
                        yield break;
                    }

                    var url = this.NormalizeUrl(article.QuerySelector("h2 a")?.GetAttribute("href"));
                    var news = url == null ? null : this.GetPublication(url);
                    if (news != null)
                    {
                        yield return news;
                    }
                }
            }
        }

        // The new site's date field is UTC ("2026-12-04T16:09:46Z"), but the old site's articles were carried over with
        // their local time marked as UTC (an article of 13:51 local reads "13:51:00Z").
        internal static DateTime ParseDate(string value, int nodeId)
        {
            var time = DateTime.ParseExact(
                value.Trim(),
                "yyyy-MM-dd'T'HH:mm:ss'Z'",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None);
            return nodeId < FirstNewSiteNodeId ? time : DateTime.SpecifyKind(time, DateTimeKind.Utc).ToLocalTime();
        }

        internal override string ExtractIdFromUrl(string url)
        {
            var uri = new Uri(url.Trim().Trim('/'));
            return uri.Segments[^2] + uri.Segments[^1];
        }

        protected override RemoteNews ParseDocument(IDocument document, string url)
        {
            var title = document.QuerySelector("main h1")?.TextContent?.Trim();
            var article = document.QuerySelector("main article[data-history-node-id]");
            var timeAsString = article?.QuerySelector(".field--name-field-date- time")?.GetAttribute("datetime");
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(timeAsString)
                || !int.TryParse(article.GetAttribute("data-history-node-id"), out var nodeId))
            {
                return null;
            }

            var time = ParseDate(timeAsString, nodeId);

            var imageUrl = this.NormalizeUrl(
                article.QuerySelector(".field--name-field-image a")?.GetAttribute("href"));

            var contentElement = article.QuerySelector(".field--name-body");
            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement?.InnerHtml;

            return new RemoteNews(title, content, time, imageUrl);
        }
    }
}
