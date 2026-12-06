namespace PressCenters.Services.Sources.Ministries
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    using AngleSharp.Dom;

    /// <summary>
    /// Министерство на труда и социалната политика.
    /// </summary>
    //// TODO: Rename to MlspGovernmentBgSource
    public class MlspBgSource : BaseSource
    {
        public override string BaseUrl { get; } = "https://www.mlsp.government.bg/";

        public override bool UseProxy => true;

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications("novini", ".post__widget .post__title a");

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            for (var page = 1; page <= 10; page++)
            {
                var news = this.GetPublications($"novini?page={page}", ".page-content .post__title a");
                Console.WriteLine($"Page {page} => {news.Count} news");
                foreach (var remoteNews in news)
                {
                    yield return remoteNews;
                }
            }
        }

        protected override RemoteNews ParseDocument(IDocument document, string url)
        {
            // Skip a page without a title or a date (production met some in 2026-11): an exception here failed the whole
            // run, the other news included.
            var titleElement = document.QuerySelector("h3.post__title");
            var timeAsString = document.QuerySelector(".post__created-at")?.TextContent.Trim();
            if (string.IsNullOrWhiteSpace(titleElement?.TextContent) || string.IsNullOrWhiteSpace(timeAsString)
                || !DateTime.TryParse(timeAsString, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }

            var title = new CultureInfo("bg-BG", false).TextInfo.ToTitleCase(titleElement.TextContent.ToLower());

            var imageElement = document.QuerySelector(".post__content img");
            var imageUrl = imageElement?.GetAttribute("src");

            var contentElement = document.QuerySelector(".post__content");
            contentElement.RemoveRecursively(imageElement);
            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement?.InnerHtml;

            return new RemoteNews(title, content, time, imageUrl);
        }
    }
}
