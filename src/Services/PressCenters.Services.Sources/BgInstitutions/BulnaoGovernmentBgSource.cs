namespace PressCenters.Services.Sources.BgInstitutions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    using AngleSharp.Dom;

    /// <summary>
    /// Сметна палата.
    /// </summary>
    public class BulnaoGovernmentBgSource : BaseSource
    {
        private const string ListUrl = "bg/novini/pressyobshteniq/";

        private const string LinkSelector = ".box-news .content a.read-more-link";

        public override string BaseUrl { get; } = "https://www.bulnao.government.bg/";

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications(ListUrl, LinkSelector, count: 5);

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            for (var page = 1; page <= 200; page++)
            {
                var news = this.GetPublications($"{ListUrl}?page={page}", LinkSelector, throwOnEmpty: false);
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
            var title = document.QuerySelector("h1#heading")?.TextContent?.Trim();
            var timeAsString = document.QuerySelector(".news-container .info-container .date")?.TextContent?.Replace("г.", string.Empty).Trim();
            var contentElement = document.QuerySelector(".news-container .interview");
            if (string.IsNullOrWhiteSpace(title) || contentElement == null
                || !DateTime.TryParseExact(timeAsString, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }

            var imageElement = document.QuerySelector(".news-container figure img");
            var imageUrl = imageElement?.GetAttribute("data-original") ?? imageElement?.GetAttribute("src");

            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement.InnerHtml.Trim();

            return new RemoteNews(title, content, time, imageUrl);
        }
    }
}
