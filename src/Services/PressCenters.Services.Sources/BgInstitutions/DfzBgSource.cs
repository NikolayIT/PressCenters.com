namespace PressCenters.Services.Sources.BgInstitutions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    using AngleSharp.Dom;

    /// <summary>
    /// Държавен фонд "Земеделие".
    /// </summary>
    public class DfzBgSource : BaseSource
    {
        // The Liferay asset publisher of the news page; its page parameter is the only one it needs.
        private const string PageParameter =
            "p_p_id=com_liferay_asset_publisher_web_portlet_AssetPublisherPortlet_INSTANCE_xgqk&_com_liferay_asset_publisher_web_portlet_AssetPublisherPortlet_INSTANCE_xgqk_cur=";

        public override string BaseUrl { get; } = "https://www.dfz.bg/";

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications("bg/dfz-news", "a.textbl", count: 5);

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            for (var page = 1; page <= 1000; page++)
            {
                var news = this.GetPublications($"bg/dfz-news?{PageParameter}{page}", "a.textbl", throwOnEmpty: false);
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
            var article = document.QuerySelector(".col-fluid-max");
            var title = article?.QuerySelector("h2")?.TextContent?.Trim();
            var timeAsString = article?.QuerySelector(".text-muted span")?.TextContent?.Trim().TrimStart('/').Trim();
            var contentElement = article?.QuerySelector(".bg-white");
            if (string.IsNullOrWhiteSpace(title) || contentElement == null
                || !DateTime.TryParseExact(timeAsString, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }

            var imageUrl = article.QuerySelector("img.d-block")?.GetAttribute("src");

            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement.InnerHtml.Trim();

            return new RemoteNews(title, content, time, imageUrl);
        }
    }
}
