namespace PressCenters.Services
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Unicode;
    using System.Xml;

    /// <summary>
    /// What Google News reads from the site (it no longer takes feeds or applications: since 2025 it finds the
    /// publications by itself): a news sitemap of the latest news and NewsArticle structured data on each news.
    /// </summary>
    public static class GoogleNews
    {
        // https://developers.google.com/search/docs/crawling-indexing/sitemaps/news-sitemap: the news of the last two
        // days, at most 1000 in one sitemap.
        public const int SitemapMaxNews = 1000;

        public static readonly TimeSpan SitemapMaxAge = TimeSpan.FromDays(2);

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            // Cyrillic as it is; "<", ">", "&" and quotes stay escaped, so the JSON cannot close its <script> element.
            Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        };

        public static string BuildSitemap(
            IEnumerable<(string Url, string Title, DateTime PublishedOn)> news,
            string publicationName,
            string language,
            TimeZoneInfo timeZone = null)
        {
            const string SitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";
            const string NewsNamespace = "http://www.google.com/schemas/sitemap-news/0.9";

            using var stream = new MemoryStream();
            var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
            using (var writer = XmlWriter.Create(stream, settings))
            {
                writer.WriteStartDocument();
                writer.WriteStartElement("urlset", SitemapNamespace);
                writer.WriteAttributeString("xmlns", "news", null, NewsNamespace);
                foreach (var (url, title, publishedOn) in news)
                {
                    writer.WriteStartElement("url", SitemapNamespace);
                    writer.WriteElementString("loc", SitemapNamespace, url);
                    writer.WriteStartElement("news", NewsNamespace);
                    writer.WriteStartElement("publication", NewsNamespace);
                    writer.WriteElementString("name", NewsNamespace, publicationName);
                    writer.WriteElementString("language", NewsNamespace, language);
                    writer.WriteEndElement();
                    writer.WriteElementString("publication_date", NewsNamespace, ToW3CDateTime(publishedOn, timeZone));
                    writer.WriteElementString("title", NewsNamespace, title);
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }

        /// <summary>
        /// The schema.org NewsArticle of a news (https://developers.google.com/search/docs/appearance/structured-data/article):
        /// its author is the institution that published it, its publisher this site, and it is based on the original.
        /// </summary>
        public static string BuildNewsArticleJson(
            string url,
            string headline,
            string description,
            string imageUrl,
            DateTime publishedOn,
            string sourceName,
            string sourceUrl,
            string originalUrl,
            string publisherName,
            string publisherUrl,
            string publisherLogoUrl,
            TimeZoneInfo timeZone = null)
        {
            var date = ToW3CDateTime(publishedOn, timeZone);
            var article = new Dictionary<string, object>
            {
                ["@context"] = "https://schema.org",
                ["@type"] = "NewsArticle",
                ["mainEntityOfPage"] = new Dictionary<string, object> { ["@type"] = "WebPage", ["@id"] = url },
                ["headline"] = headline,
                ["datePublished"] = date,
                ["dateModified"] = date,
                ["inLanguage"] = "bg",
            };

            if (!string.IsNullOrWhiteSpace(description))
            {
                article["description"] = description;
            }

            if (!string.IsNullOrWhiteSpace(imageUrl))
            {
                article["image"] = new[] { imageUrl };
            }

            var author = new Dictionary<string, object> { ["@type"] = "Organization", ["name"] = sourceName };
            if (!string.IsNullOrWhiteSpace(sourceUrl))
            {
                author["url"] = sourceUrl;
            }

            article["author"] = new[] { author };
            article["publisher"] = BuildOrganization(publisherName, publisherUrl, publisherLogoUrl);

            if (!string.IsNullOrWhiteSpace(originalUrl))
            {
                article["isBasedOn"] = originalUrl;
            }

            return JsonSerializer.Serialize(article, JsonOptions);
        }

        /// <summary>
        /// The schema.org Organization of the site, for its home page: Google takes the site's logo from it.
        /// </summary>
        public static string BuildOrganizationJson(string name, string url, string logoUrl)
        {
            var organization = new Dictionary<string, object> { ["@context"] = "https://schema.org" };
            foreach (var (key, value) in BuildOrganization(name, url, logoUrl))
            {
                organization[key] = value;
            }

            return JsonSerializer.Serialize(organization, JsonOptions);
        }

        // A post date is the server's local time (as in the RSS feed); Google wants it with its offset.
        public static string ToW3CDateTime(DateTime localTime, TimeZoneInfo timeZone = null)
        {
            var unspecified = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
            var offset = (timeZone ?? TimeZoneInfo.Local).GetUtcOffset(unspecified);
            return new DateTimeOffset(unspecified, offset).ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
        }

        private static Dictionary<string, object> BuildOrganization(string name, string url, string logoUrl)
        {
            var organization = new Dictionary<string, object> { ["@type"] = "Organization", ["name"] = name, ["url"] = url };
            if (!string.IsNullOrWhiteSpace(logoUrl))
            {
                organization["logo"] = new Dictionary<string, object> { ["@type"] = "ImageObject", ["url"] = logoUrl };
            }

            return organization;
        }
    }
}
