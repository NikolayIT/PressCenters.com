namespace PressCenters.Services.Sources.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    using AngleSharp.Dom;

    using Xunit;

    public class BaseSourceListPagesTests
    {
        [Fact]
        public void ListShouldEndAtAnEmptyPage()
        {
            var source = new FakeListSource(page => page <= 2 ? new[] { page * 10, (page * 10) + 1 } : Array.Empty<int>());
            Assert.Equal(new[] { "10", "11", "20", "21" }, source.GetAllPublications().Select(x => x.RemoteId));
            Assert.Equal(3, source.ListPagesRead);
        }

        [Fact]
        public void ListShouldEndWhenAPagePastTheLastOneRepeatsTheLastOne()
        {
            var source = new FakeListSource(page => page <= 2 ? new[] { page * 10, (page * 10) + 1 } : new[] { 20, 21 });
            Assert.Equal(new[] { "10", "11", "20", "21" }, source.GetAllPublications().Select(x => x.RemoteId));
            Assert.Equal(3, source.ListPagesRead);
        }

        [Fact]
        public void NewestNewsOnEveryPageShouldComeOnceAndEndTheListPastTheLastPage()
        {
            // As on dans.bg: each page carries the newest news (1 and 2) after its own, a page past the last only them.
            var source = new FakeListSource(page => (page <= 2 ? new[] { page * 10, (page * 10) + 1 } : Array.Empty<int>()).Concat(new[] { 1, 2 }).ToArray());
            Assert.Equal(new[] { "10", "11", "1", "2", "20", "21" }, source.GetAllPublications().Select(x => x.RemoteId));
            Assert.Equal(3, source.ListPagesRead);
        }

        [Fact]
        public void ListShouldStopAtMaxPages()
        {
            var source = new FakeListSource(page => new[] { page });
            Assert.Equal(5, source.GetAllPublications().Count());
            Assert.Equal(5, source.ListPagesRead);
        }

        private class FakeListSource : BaseSource
        {
            private readonly Func<int, int[]> newsOnPage;

            public FakeListSource(Func<int, int[]> newsOnPage)
            {
                this.newsOnPage = newsOnPage;
            }

            public override string BaseUrl { get; } = "https://example.com/";

            public int ListPagesRead { get; private set; }

            public override IEnumerable<RemoteNews> GetLatestPublications() => throw new NotSupportedException();

            public override IEnumerable<RemoteNews> GetAllPublications() =>
                this.GetPublicationsFromListPages(page => $"list?page={page}", "a.news", 5);

            protected override string ReadStringFromUrl(string url)
            {
                const string ListUrl = "https://example.com/list?page=";
                if (url.StartsWith(ListUrl, StringComparison.Ordinal))
                {
                    this.ListPagesRead++;
                    var page = int.Parse(url.Substring(ListUrl.Length), CultureInfo.InvariantCulture);
                    return string.Concat(this.newsOnPage(page).Select(x => $"<a class=\"news\" href=\"/news/{x}\">{x}</a>"));
                }

                return $"<h1>News {url.Split('/').Last()}</h1>";
            }

            protected override RemoteNews ParseDocument(IDocument document, string url) =>
                new RemoteNews(document.QuerySelector("h1").TextContent, "content", new DateTime(2026, 12, 6), null);
        }
    }
}
