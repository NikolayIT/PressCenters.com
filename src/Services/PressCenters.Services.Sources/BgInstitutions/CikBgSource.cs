namespace PressCenters.Services.Sources.BgInstitutions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Text.RegularExpressions;

    using AngleSharp.Dom;

    /// <summary>
    /// Централна избирателна комисия.
    /// </summary>
    public class CikBgSource : BaseSource
    {
        private const int MaxTitleLength = 200;

        // An opening line with fewer letters ("СЪОБЩЕНИЕ", "С Ъ О Б Щ Е Н И Е", "ВАЖНО!", "ДО ВСИЧКИ ОИК") says nothing
        // of the release, so it is not the title.
        private const int MinTitleLetters = 20;

        private static readonly HashSet<string> Abbreviations = new HashSet<string>
        {
            "проф", "инж", "напр", "млрд", "обл", "общ", "стр", "вкл",
        };

        public override string BaseUrl { get; } = "https://www.cik.bg/";

        // cik.bg is behind Cloudflare, which answers .NET's default TLS handshake with 403. With the revocation-checking
        // handshake over HTTP/1.1 a dev box gets through directly and through the Cloudflare relay (the Azure relays are
        // always challenged), but the WS2019 server is refused directly; the relay is its only chance (as for МОН and БФС).
        public override bool UseProxy => true;

        public override bool CheckCertificateRevocation => true;

        // The press releases ("Съобщения") have no pages of their own: each is shown whole in the list, as an
        // <article id="message-336871">, under a generic "Съобщение" heading. So they are read from the list, the
        // id is the article's, and the title is the release's own bold heading or else its first sentence.
        public override IEnumerable<RemoteNews> GetLatestPublications() => this.GetMessages(1);

        public override IEnumerable<RemoteNews> GetAllPublications()
        {
            for (var page = 1; page <= 1000; page++)
            {
                var news = this.GetMessages(page);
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

        internal IList<RemoteNews> ParseMessages(IDocument document)
        {
            var result = new List<RemoteNews>();
            foreach (var message in document.QuerySelectorAll("article.message-block"))
            {
                var id = message.Id?.Replace("message-", string.Empty).Trim();
                var dateAsString = message.QuerySelector("time")?.GetAttribute("datetime");
                var contentElement = message.QuerySelector(".message-text");
                if (string.IsNullOrWhiteSpace(id) || contentElement == null
                    || !DateTime.TryParseExact(dateAsString, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    continue;
                }

                var title = ExtractTitle(contentElement);
                if (string.IsNullOrWhiteSpace(title))
                {
                    continue;
                }

                DecodeCloudflareEmails(contentElement);
                this.NormalizeUrlsRecursively(contentElement);
                result.Add(
                    new RemoteNews(title, contentElement.InnerHtml.Trim(), date.Date == DateTime.Now.Date ? DateTime.Now : date, null)
                    {
                        OriginalUrl = $"{this.BaseUrl}bg/messages#message-{id}",
                        RemoteId = id,
                    });
            }

            return result;
        }

        protected override RemoteNews ParseDocument(IDocument document, string url) => null;

        private static string Normalize(string text) =>
            string.Join(" ", (text ?? string.Empty).Replace('\u00A0', ' ').Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

        // The text of an element with its line breaks and blocks kept apart ("ДО<br>ВСИЧКИ" is "ДО ВСИЧКИ").
        private static string TextOf(IElement element)
        {
            var html = Regex.Replace(element.InnerHtml, @"<br[^>]*>|</(p|div|li|h\d)>", " ", RegexOptions.IgnoreCase);
            return Normalize(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", string.Empty)));
        }

        private static string Squash(string text) => Regex.Replace(text, @"\s+", string.Empty);

        private static bool IsBold(IElement paragraph)
        {
            var text = Squash(TextOf(paragraph));
            var bold = Squash(string.Concat(
                paragraph.QuerySelectorAll("strong, b").Where(x => x.ParentElement?.Closest("strong, b") == null).Select(TextOf)));
            return text.Length > 0 && bold == text;
        }

        private static string ExtractTitle(IElement contentElement)
        {
            var paragraphs = contentElement.Children.Where(x => TextOf(x).Length > 0).ToList();
            if (paragraphs.Count == 0)
            {
                return null;
            }

            // The bold lines the release opens with are its heading ("ДО" / "ВСИЧКИ РАЙОННИ ИЗБИРАТЕЛНИ КОМИСИИ"): they
            // become the title, and are left out of the content.
            var heading = paragraphs.TakeWhile(IsBold).Take(3).ToList();
            var headingText = string.Join(" ", heading.Select(TextOf));
            if (heading.Count > 0 && heading.Count < paragraphs.Count
                && Squash(headingText).Length >= MinTitleLetters && headingText.Length <= MaxTitleLength)
            {
                foreach (var paragraph in heading)
                {
                    paragraph.Remove();
                }

                return headingText;
            }

            // Otherwise the first sentence of the text, past a short opening line (which stays in the content).
            var text = paragraphs.Select(TextOf).FirstOrDefault(x => Squash(x).Length >= MinTitleLetters) ?? TextOf(paragraphs[0]);
            return FirstSentence(text);
        }

        // The first sentence, not cut at an abbreviation ("28 октомври 2026 г. (сряда)", "на основание чл. 57").
        private static string FirstSentence(string text)
        {
            foreach (Match match in Regex.Matches(text, @"(\S+)\.\s+(?=[„""«(]?[A-ZА-Я0-9])"))
            {
                var word = match.Groups[1].Value.TrimStart('(', '„', '"').ToLowerInvariant();
                if (word.Length <= 3 || Abbreviations.Contains(word) || Regex.IsMatch(word, @"^\d"))
                {
                    continue;
                }

                text = text.Substring(0, match.Index + match.Groups[1].Length + 1);
                break;
            }

            if (text.Length <= MaxTitleLength)
            {
                return text;
            }

            var cut = text.LastIndexOf(' ', MaxTitleLength);
            return text.Substring(0, cut > 0 ? cut : MaxTitleLength) + "...";
        }

        private IList<RemoteNews> GetMessages(int page) =>
            this.ParseMessages(this.Parser.ParseDocument(this.ReadStringFromUrl($"{this.BaseUrl}bg/messages?p={page}")));
    }
}
