namespace PressCenters.Services.Sources.BgInstitutions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    using AngleSharp.Dom;

    /// <summary>
    /// Национална здравноосигурителна каса.
    /// </summary>
    public class NhifBgSource : BaseSource
    {
        private const string LinkSelector = ".news.content-section > a";

        public override string BaseUrl { get; } = "https://www.nhif.bg/";

        public override IEnumerable<RemoteNews> GetLatestPublications() =>
            this.GetPublications("bg/news", LinkSelector, count: 5);

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            for (var page = 1; page <= 200; page++)
            {
                var news = this.GetPublications($"bg/news?p={page}", LinkSelector, throwOnEmpty: false);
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
            var contentElement = document.QuerySelector(".page-content");
            var titleElement = contentElement?.QuerySelector("h1.page-title");
            var timeElement = contentElement?.QuerySelector("small.page-meta");
            if (titleElement == null || timeElement == null
                || !DateTime.TryParseExact(timeElement.TextContent.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return null;
            }

            var title = titleElement.TextContent.Trim();
            contentElement.RemoveRecursively(titleElement);
            contentElement.RemoveRecursively(timeElement);
            contentElement.RemoveRecursively(contentElement.QuerySelector("nav"));

            // The gallery is a carousel: keep its pictures, not its buttons ("Предишна", "Следваща").
            foreach (var button in contentElement.QuerySelectorAll(".media-container button, .media-container .carousel-indicators").ToList())
            {
                contentElement.RemoveRecursively(button);
            }

            // Its pictures carry resizing parameters (?auto=compress&w=1260...): the address without them is the original.
            var imageUrl = contentElement.QuerySelector("img")?.GetAttribute("src")?.Split('?')[0];
            DecodeCloudflareEmails(contentElement);

            this.NormalizeUrlsRecursively(contentElement);
            var content = contentElement.InnerHtml.Trim();

            return new RemoteNews(title, content, time, imageUrl);
        }

        // Cloudflare hides e-mail addresses as "[email protected]", with the address XOR-encoded in data-cfemail (the first
        // byte is the key) and in the link's /cdn-cgi/l/email-protection#... address.
        private static void DecodeCloudflareEmails(IElement contentElement)
        {
            foreach (var element in contentElement.QuerySelectorAll("[data-cfemail]").ToList())
            {
                var email = DecodeCloudflareEmail(element.GetAttribute("data-cfemail"));
                if (email == null)
                {
                    continue;
                }

                var link = element.Closest("a");
                if (link != null && link.GetAttribute("href")?.Contains("email-protection") == true)
                {
                    link.SetAttribute("href", $"mailto:{email}");
                }

                element.Replace(element.Owner.CreateTextNode(email));
            }
        }

        private static string DecodeCloudflareEmail(string encoded)
        {
            if (string.IsNullOrEmpty(encoded) || encoded.Length < 4 || encoded.Length % 2 != 0)
            {
                return null;
            }

            try
            {
                var key = Convert.ToByte(encoded.Substring(0, 2), 16);
                var chars = new char[(encoded.Length / 2) - 1];
                for (var i = 0; i < chars.Length; i++)
                {
                    chars[i] = (char)(Convert.ToByte(encoded.Substring((i + 1) * 2, 2), 16) ^ key);
                }

                return new string(chars);
            }
            catch (FormatException)
            {
                return null;
            }
        }
    }
}
