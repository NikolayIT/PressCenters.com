namespace PressCenters.Services.Sources.BgNgos
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Net.Http;

    using AngleSharp.Dom;

    using PressCenters.Common;

    /// <summary>
    /// Българска стопанска камара.
    /// </summary>
    public class BiaBgSource : BaseSource
    {
        private const string LinkSelector = ".content_list.big_list a.content_list_wrap";

        public override string BaseUrl { get; } = "https://www.bia-bg.com/";

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications("news/", LinkSelector, count: 5);

        // The news list pages by posting its search form (page=N); a page past the last one shows the last one again.
        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            var seenUrls = new HashSet<string>();
            for (var page = 1; page <= 5000; page++)
            {
                var document = this.Parser.ParseDocument(this.PostNewsListPage(page));
                var links = document.QuerySelectorAll(LinkSelector)
                    .Select(x => this.NormalizeUrl(x.GetAttribute("href")))
                    .Where(x => x != null && seenUrls.Add(x))
                    .ToList();
                Console.WriteLine($"Page {page} => {links.Count} news");
                if (links.Count == 0)
                {
                    yield break;
                }

                foreach (var link in links)
                {
                    var news = this.GetPublication(link);
                    if (news != null)
                    {
                        yield return news;
                    }
                }
            }
        }

        protected override RemoteNews ParseDocument(IDocument document, string url)
        {
            var article = document.QuerySelector("article");
            var contentElement = article?.QuerySelector("section.content_entry");
            var title = document.QuerySelector("meta[property='og:title']")?.GetAttribute("content")?.Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                title = article?.QuerySelector("h1")?.TextContent?.Trim();
            }

            var timeAsString = article?.QuerySelector("meta[itemprop='datePublished']")?.GetAttribute("content");
            if (string.IsNullOrWhiteSpace(title) || contentElement == null
                || !DateTime.TryParseExact(timeAsString, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }

            var imageUrl = contentElement.QuerySelector(".title_img img")?.GetAttribute("src");

            // The lead image (shown again by the page), the date and the scripts a browser extension left in the text.
            foreach (var element in contentElement.QuerySelectorAll(".hidden-md, .pull-right, .clearfix, script").ToList())
            {
                contentElement.RemoveRecursively(element);
            }

            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement.InnerHtml.Trim();

            return new RemoteNews(title, content, time, imageUrl);
        }

        private string PostNewsListPage(int page)
        {
            using var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All };
            using var httpClient = new HttpClient(handler);
            httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", GlobalConstants.DefaultUserAgent);
            using var form = new FormUrlEncodedContent(
                new Dictionary<string, string> { { "page", page.ToString(CultureInfo.InvariantCulture) } });
            using var response = httpClient.PostAsync($"{this.BaseUrl}news/", form).GetAwaiter().GetResult();
            response.EnsureSuccessStatusCode();
            return response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }
    }
}
