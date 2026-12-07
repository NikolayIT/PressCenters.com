namespace PressCenters.Services.Sources.Tests
{
    using System;
    using System.Collections.Generic;

    using AngleSharp.Dom;

    using Xunit;

    public class BaseSourceCloudflareEmailTests
    {
        [Theory]
        [InlineData("07646e6c47646e6c296560", "cik@cik.bg")]
        [InlineData("aac9c3c1eac9c3c184c8cd", "cik@cik.bg")]
        [InlineData("", null)]
        [InlineData("07", null)]
        [InlineData("07646", null)]
        [InlineData("zz646e6c", null)]
        [InlineData("07646e6c", null)]
        public void DecodeCloudflareEmailShouldWorkCorrectly(string encoded, string email)
        {
            Assert.Equal(email, BaseSource.DecodeCloudflareEmail(encoded));
        }

        [Fact]
        public void GetPublicationShouldShowTheEmailsCloudflareHides()
        {
            // The two forms Cloudflare uses: a mailto: link (around a hidden address), and an address in the text, hidden as a
            // link of its own to the protection page, which its script turns back into text.
            var source = new FakeSource(
                @"<div class=""content""><p>Пишете на <a href=""/cdn-cgi/l/email-protection#aac9c3c1eac9c3c184c8cd""><span class=""__cf_email__"" data-cfemail=""07646e6c47646e6c296560"">[email&#160;protected]</span></a>.</p>"
                + @"<p>Или на <a href=""/cdn-cgi/l/email-protection"" class=""__cf_email__"" data-cfemail=""07646e6c47646e6c296560"">[email&#160;protected]</a> днес.</p></div>");
            var news = source.GetPublication("https://example.com/news/1");
            Assert.Equal(
                @"<p>Пишете на <a href=""mailto:cik@cik.bg"">cik@cik.bg</a>.</p><p>Или на cik@cik.bg днес.</p>",
                news.Content);
        }

        [Fact]
        public void GetPublicationShouldLinkAWebAddressWrittenAsAMailtoLinkToThePage()
        {
            // nra.bg: <a href="mailto:https://portal.nra.bg/details/dec7">, hidden by Cloudflare like an e-mail.
            var source = new FakeSource(
                @"<div class=""content""><p>Подава се <a href=""/cdn-cgi/l/email-protection#335b47474340091c1c435c4147525f1d5d41521d51541c575647525a5f401c57565004"">електронно</a>.</p></div>");
            var news = source.GetPublication("https://example.com/news/3");
            Assert.Equal(@"<p>Подава се <a href=""https://portal.nra.bg/details/dec7"">електронно</a>.</p>", news.Content);
        }

        [Fact]
        public void GetPublicationShouldLeaveContentWithoutHiddenEmailsAsItIs()
        {
            const string Content = @"<p style=""text-align: justify"">Текст &amp; <a href=""mailto:a@b.bg"">a@b.bg</a></p>";
            var news = new FakeSource($@"<div class=""content"">{Content}</div>").GetPublication("https://example.com/news/2");
            Assert.Equal(Content, news.Content);
        }

        private class FakeSource : BaseSource
        {
            private readonly string html;

            public FakeSource(string html)
            {
                this.html = html;
            }

            public override string BaseUrl { get; } = "https://example.com/";

            public override IEnumerable<RemoteNews> GetLatestPublications() => throw new NotSupportedException();

            protected override string ReadStringFromUrl(string url) => $"<html><body>{this.html}</body></html>";

            protected override RemoteNews ParseDocument(IDocument document, string url)
            {
                var content = document.QuerySelector(".content");
                this.NormalizeUrlsRecursively(content);
                return new RemoteNews("Заглавие", content.InnerHtml, new DateTime(2026, 12, 1), null);
            }
        }
    }
}
