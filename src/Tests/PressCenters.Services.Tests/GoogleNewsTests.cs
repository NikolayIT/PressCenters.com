namespace PressCenters.Services.Tests
{
    using System;
    using System.Linq;
    using System.Text.Json;
    using System.Xml.Linq;

    using PressCenters.Services;

    using Xunit;

    public class GoogleNewsTests
    {
        private static readonly TimeZoneInfo Sofia = TimeZoneInfo.FindSystemTimeZoneById("Europe/Sofia");

        [Theory]
        [InlineData(2026, 12, 7, 9, 5, "2026-12-07T09:05:00+02:00")]
        [InlineData(2026, 7, 1, 23, 59, "2026-07-01T23:59:00+03:00")]
        public void ToW3CDateTimeShouldAddTheOffsetOfTheTime(int year, int month, int day, int hour, int minute, string expected)
        {
            Assert.Equal(expected, GoogleNews.ToW3CDateTime(new DateTime(year, month, day, hour, minute, 0), Sofia));
        }

        [Fact]
        public void BuildSitemapShouldWriteAGoogleNewsSitemap()
        {
            var xml = GoogleNews.BuildSitemap(
                new[]
                {
                    ("https://presscenters.com/News/1/a", "МВР: „Акция“ & <обиск>", new DateTime(2026, 12, 7, 9, 5, 0)),
                    ("https://presscenters.com/News/2/b", "Второ", new DateTime(2026, 12, 6, 0, 0, 0)),
                },
                "PressCenters.com",
                "bg",
                Sofia);

            Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>", xml);
            XNamespace sitemap = "http://www.sitemaps.org/schemas/sitemap/0.9";
            XNamespace news = "http://www.google.com/schemas/sitemap-news/0.9";
            var urls = XDocument.Parse(xml).Root.Elements(sitemap + "url").ToList();
            Assert.Equal(2, urls.Count);
            Assert.Equal("https://presscenters.com/News/1/a", urls[0].Element(sitemap + "loc").Value);
            var first = urls[0].Element(news + "news");
            Assert.Equal("PressCenters.com", first.Element(news + "publication").Element(news + "name").Value);
            Assert.Equal("bg", first.Element(news + "publication").Element(news + "language").Value);
            Assert.Equal("2026-12-07T09:05:00+02:00", first.Element(news + "publication_date").Value);
            Assert.Equal("МВР: „Акция“ & <обиск>", first.Element(news + "title").Value);
            Assert.Contains("xmlns:news=\"http://www.google.com/schemas/sitemap-news/0.9\"", xml);
        }

        [Fact]
        public void BuildSitemapWithoutNewsShouldBeAnEmptyUrlset()
        {
            var xml = GoogleNews.BuildSitemap(Array.Empty<(string, string, DateTime)>(), "PressCenters.com", "bg", Sofia);
            Assert.Empty(XDocument.Parse(xml).Root.Elements());
        }

        [Fact]
        public void BuildNewsArticleJsonShouldDescribeTheNews()
        {
            var json = GoogleNews.BuildNewsArticleJson(
                "https://presscenters.com/News/5/zaglavie",
                "Заглавие </script><script>alert(1)</script>",
                "Кратко съдържание",
                "https://images.presscenters.com/news/5/big_5.webp",
                new DateTime(2026, 12, 7, 9, 5, 0),
                "Министерство на вътрешните работи",
                "https://www.mvr.bg/",
                "https://www.mvr.bg/news/1",
                "PressCenters.com",
                "https://presscenters.com",
                "https://presscenters.com/images/logo-512.png",
                Sofia);

            Assert.DoesNotContain("</script>", json);
            Assert.Contains("Министерство на вътрешните работи", json);
            var root = JsonDocument.Parse(json).RootElement;
            Assert.Equal("https://schema.org", root.GetProperty("@context").GetString());
            Assert.Equal("NewsArticle", root.GetProperty("@type").GetString());
            Assert.Equal("https://presscenters.com/News/5/zaglavie", root.GetProperty("mainEntityOfPage").GetProperty("@id").GetString());
            Assert.Equal("Заглавие </script><script>alert(1)</script>", root.GetProperty("headline").GetString());
            Assert.Equal("2026-12-07T09:05:00+02:00", root.GetProperty("datePublished").GetString());
            Assert.Equal("https://images.presscenters.com/news/5/big_5.webp", root.GetProperty("image")[0].GetString());
            Assert.Equal("Министерство на вътрешните работи", root.GetProperty("author")[0].GetProperty("name").GetString());
            Assert.Equal("https://www.mvr.bg/", root.GetProperty("author")[0].GetProperty("url").GetString());
            Assert.Equal("PressCenters.com", root.GetProperty("publisher").GetProperty("name").GetString());
            Assert.Equal("https://presscenters.com/images/logo-512.png", root.GetProperty("publisher").GetProperty("logo").GetProperty("url").GetString());
            Assert.Equal("https://www.mvr.bg/news/1", root.GetProperty("isBasedOn").GetString());
        }

        [Fact]
        public void BuildNewsArticleJsonShouldLeaveOutWhatIsMissing()
        {
            var json = GoogleNews.BuildNewsArticleJson(
                "https://presscenters.com/News/6", "Заглавие", null, null, new DateTime(2026, 12, 7), "НСИ", null, null, "PressCenters.com", "https://presscenters.com", null, Sofia);
            var root = JsonDocument.Parse(json).RootElement;
            Assert.False(root.TryGetProperty("image", out _));
            Assert.False(root.TryGetProperty("description", out _));
            Assert.False(root.TryGetProperty("isBasedOn", out _));
            Assert.False(root.GetProperty("author")[0].TryGetProperty("url", out _));
            Assert.False(root.GetProperty("publisher").TryGetProperty("logo", out _));
        }

        [Fact]
        public void BuildOrganizationJsonShouldDescribeTheSiteWithItsLogo()
        {
            var root = JsonDocument.Parse(GoogleNews.BuildOrganizationJson("PressCenters.com", "https://presscenters.com", "https://presscenters.com/images/logo-512.png")).RootElement;
            Assert.Equal("https://schema.org", root.GetProperty("@context").GetString());
            Assert.Equal("Organization", root.GetProperty("@type").GetString());
            Assert.Equal("PressCenters.com", root.GetProperty("name").GetString());
            Assert.Equal("https://presscenters.com", root.GetProperty("url").GetString());
            Assert.Equal("ImageObject", root.GetProperty("logo").GetProperty("@type").GetString());
            Assert.Equal("https://presscenters.com/images/logo-512.png", root.GetProperty("logo").GetProperty("url").GetString());
        }
    }
}
