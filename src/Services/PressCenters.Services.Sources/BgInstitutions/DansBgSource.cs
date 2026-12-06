namespace PressCenters.Services.Sources.BgInstitutions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    using AngleSharp.Dom;

    /// <summary>
    /// Държавна агенция "Национална сигурност".
    /// </summary>
    public class DansBgSource : BaseSource
    {
        private static readonly string[] MonthNames =
        {
            "януари", "февруари", "март", "април", "май", "юни", "юли", "август", "септември", "октомври", "ноември",
            "декември",
        };

        public override string BaseUrl { get; } = "https://www.dans.bg/";

        // dans.bg shows no publication date anywhere (article, list or feed), so a news is dated by the first date in its
        // text ("На 24.11.2026 г. служители на ДАНС..."), which is the day of the operation it reports.
        public override IEnumerable<RemoteNews> GetLatestPublications()
        {
            foreach (var news in this.GetPublications("bg/news", ".news-card__title a", count: 5))
            {
                if (news.PostDate == DateTime.MinValue)
                {
                    news.PostDate = DateTime.Now;
                }

                yield return news;
            }
        }

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            // A news without a date in its text gets the date of the news listed before it (the next newer one).
            var lastDate = DateTime.Now;
            for (var page = 1; page <= 200; page++)
            {
                var news = this.GetPublications($"bg/news?p={page}", ".news-card__title a", throwOnEmpty: false);
                Console.WriteLine($"Page {page} => {news.Count} news");
                if (news.Count == 0)
                {
                    yield break;
                }

                foreach (var remoteNews in news)
                {
                    if (remoteNews.PostDate == DateTime.MinValue)
                    {
                        remoteNews.PostDate = lastDate;
                    }

                    lastDate = remoteNews.PostDate;
                    yield return remoteNews;
                }
            }
        }

        internal static DateTime? FindDate(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var months = string.Join("|", MonthNames);
            var matches = Regex.Matches(text, $@"\b(\d{{1,2}})\s*\.\s*(\d{{1,2}})\s*\.\s*(\d{{4}})|\b(\d{{1,2}})\s+({months})\s+(\d{{4}})", RegexOptions.IgnoreCase);
            foreach (Match match in matches)
            {
                int day, month, year;
                if (match.Groups[1].Success)
                {
                    day = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                    month = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                    year = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
                }
                else
                {
                    day = int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture);
                    month = Array.IndexOf(MonthNames, match.Groups[5].Value.ToLowerInvariant()) + 1;
                    year = int.Parse(match.Groups[6].Value, CultureInfo.InvariantCulture);
                }

                if (year < 2000 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
                {
                    continue;
                }

                var date = new DateTime(year, month, day);
                if (date <= DateTime.Now.Date)
                {
                    return date;
                }
            }

            return null;
        }

        protected override RemoteNews ParseDocument(IDocument document, string url)
        {
            var title = document.QuerySelector("h1.page-title")?.TextContent?.Trim();
            var contentElement = document.QuerySelector(".page-content");
            if (string.IsNullOrWhiteSpace(title) || contentElement == null)
            {
                return null;
            }

            var gallery = contentElement.QuerySelector(".gallery-item__listing");
            var imageUrl = gallery?.QuerySelector("img")?.GetAttribute("src");
            if (gallery != null && !gallery.QuerySelectorAll("img").Any())
            {
                contentElement.RemoveRecursively(gallery);
            }

            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement.InnerHtml.Trim();
            var date = FindDate(contentElement.TextContent) ?? DateTime.MinValue;

            return new RemoteNews(title, content, date, imageUrl);
        }
    }
}
