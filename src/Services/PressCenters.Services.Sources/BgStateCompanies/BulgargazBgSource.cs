namespace PressCenters.Services.Sources.BgStateCompanies
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    using AngleSharp.Dom;

    /// <summary>
    /// "Булгаргаз" ЕАД.
    /// </summary>
    public class BulgargazBgSource : BaseSource
    {
        private const string ListUrl = "bg/news/press_message";

        private const string LinkSelector = "a.text-decoration-none[href*='/bg/news/']";

        public override string BaseUrl { get; } = "https://www.bulgargaz.bg/";

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications(ListUrl, LinkSelector, count: 5);

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            for (var page = 1; page <= 300; page++)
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
            var title = document.QuerySelector("article h1")?.TextContent?.Trim();
            var timeAsString = document.QuerySelector("article time")?.GetAttribute("datetime");
            var contentElement = document.QuerySelector("article .node-page__content");
            if (string.IsNullOrWhiteSpace(title) || contentElement == null
                || !DateTime.TryParseExact(timeAsString, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }

            // Some releases are headed just "Прессъобщение": their first sentence says what they are about.
            if (title.Length < 20)
            {
                var text = string.Join(" ", contentElement.TextContent.Replace('\u00A0', ' ').Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
                var sentenceEnd = text.IndexOf(". ", StringComparison.Ordinal);
                var sentence = sentenceEnd > 0 ? text.Substring(0, sentenceEnd + 1) : text;
                if (sentence.Length > 200)
                {
                    sentence = sentence.Substring(0, Math.Max(sentence.LastIndexOf(' ', 200), 1)) + "...";
                }

                if (sentence.Length >= 20)
                {
                    title = sentence;
                }
            }

            var imageUrl = contentElement.QuerySelector("img")?.GetAttribute("src");

            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement.InnerHtml.Trim();

            return new RemoteNews(title, content, time, imageUrl);
        }
    }
}
