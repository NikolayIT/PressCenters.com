[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PressCenters.Services.Sources.Tests")]

namespace PressCenters.Services.Sources
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;

    using AngleSharp.Dom;
    using AngleSharp.Html.Dom;
    using AngleSharp.Html.Parser;

    using PressCenters.Common;

    public abstract class BaseSource : ISource
    {
        protected BaseSource()
        {
            this.Parser = new HtmlParser();
        }

        public abstract string BaseUrl { get; }

        public virtual bool UseProxy => false;

        // HTTP/1.1 by default. Opt in to HTTP/2 for sites whose anti-bot rejects HTTP/1.1 from non-browser
        // clients. Note: some sites reject .NET's HTTP/2 fingerprint instead (e.g. mon.bg), so this is
        // deliberately opt-in rather than a global default.
        public virtual bool UseHttp2 => false;

        // Cloudflare's bot management (mon.bg, bfunion.bg, ime.bg since 2026-09) answers a TLS ClientHello without
        // the status_request (OCSP stapling) extension with a "Just a moment..." challenge, on every egress and
        // through the relays too. .NET's Schannel handshake only sends that extension when certificate revocation
        // is checked, so opting in makes it look like curl's and the browsers'. Over HTTP/1.1 only: .NET's HTTP/2
        // is challenged either way. Opt-in because the check fails a request whose revocation status cannot be
        // fetched.
        public virtual bool CheckCertificateRevocation => false;

        /// <summary>
        /// Gets or sets a value indicating whether to bypass the proxy relay even when <see cref="UseProxy"/>
        /// is true. The relay exists for the production server's blocked IP; some sites are reachable directly
        /// from other machines, so an operator (e.g. a backfill) can fetch directly -- faster and not subject
        /// to relay rate limiting -- by setting this.
        /// </summary>
        public bool DisableProxy { get; set; }

        protected virtual Encoding Encoding => null;

        protected virtual List<(string Header, string Value)> Headers { get; set; }

        protected HtmlParser Parser { get; }

        public abstract IEnumerable<RemoteNews> GetLatestPublications();

        public virtual IEnumerable<RemoteNews> GetAllPublications()
        {
            return new List<RemoteNews>();
        }

        public RemoteNews GetPublication(string url)
        {
            IHtmlDocument document;
            try
            {
                document = this.Parser.ParseDocument(this.ReadStringFromUrl(url));
            }
            catch (HttpRequestException)
            {
                // Any single-article fetch failure -- a 4xx/5xx, or a relay/connection-level error (timeout,
                // host not responding) -- should skip that one article, not abort the whole source. This keeps
                // a bulk backfill limping forward through flaky relays / rate limiting instead of dying on the
                // first hiccup. A systematic failure still shows up as an inserted=0 result.
                return null;
            }
            catch (TaskCanceledException)
            {
                // HttpClient request timeout.
                return null;
            }

            var publication = this.ParseDocument(document, url);
            if (publication == null)
            {
                return null;
            }

            // Title
            publication.Title = publication.Title?.Trim().Replace("  ", " ");

            // Content (with the e-mail addresses Cloudflare hides shown)
            if (publication.Content?.Contains("email-protection") == true || publication.Content?.Contains("data-cfemail") == true)
            {
                var contentDocument = this.Parser.ParseDocument($"<html><body>{publication.Content}</body></html>");
                DecodeCloudflareEmails(contentDocument.Body);
                publication.Content = contentDocument.Body.InnerHtml;
            }

            publication.Content = publication.Content?.Trim();

            // Post date
            if (publication.PostDate > DateTime.Now)
            {
                publication.PostDate = DateTime.Now;
            }

            // A date-only post of today gets the current time. Local "today", like the rest of PostDate: with UtcNow
            // a date-only post from yesterday was moved to "now" after local midnight on a non-UTC server.
            if (publication.PostDate.Date == DateTime.Now.Date && publication.PostDate.Hour == 0
                                                                && publication.PostDate.Minute == 0)
            {
                publication.PostDate = DateTime.Now;
            }

            // Original URL
            publication.OriginalUrl = url.Trim();

            // Image URL
            if (publication.ImageUrl != null)
            {
                publication.ImageUrl = publication.ImageUrl.Trim();
                publication.ImageUrl = this.NormalizeUrl(publication.ImageUrl)?.Trim();
            }

            // Remote ID
            publication.RemoteId = this.ExtractIdFromUrl(url)?.Trim();

            return publication;
        }

        // Cloudflare's e-mail obfuscation: the bytes of the address, XOR-ed with the first one, in hex.
        internal static string DecodeCloudflareEmail(string encoded)
        {
            if (string.IsNullOrEmpty(encoded) || encoded.Length < 4 || encoded.Length % 2 != 0
                || !Regex.IsMatch(encoded, "^[0-9a-fA-F]+$"))
            {
                return null;
            }

            var key = Convert.ToByte(encoded.Substring(0, 2), 16);
            var bytes = new byte[(encoded.Length / 2) - 1];
            for (var i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (byte)(Convert.ToByte(encoded.Substring((i + 1) * 2, 2), 16) ^ key);
            }

            var email = Encoding.UTF8.GetString(bytes);
            return email.Contains('@') ? email : null;
        }

        internal virtual string ExtractIdFromUrl(string url)
        {
            var uri = new Uri(url.Trim().Trim('/'));
            var lastSegment = uri.Segments[^1];
            return WebUtility.UrlDecode(lastSegment);
        }

        // Some bot protections answer a blocked client with a challenge page and HTTP 200 instead of an error, so the
        // relay failover in ReadStringFromUrl would hand that page to the parser. A source that knows its site's
        // challenge page recognizes it here, and the next relay is tried instead.
        internal virtual bool IsChallengePage(string content) => false;

        /// <summary>
        /// Shows the e-mail addresses that Cloudflare hides as "[email protected]" (the site's script decodes them in
        /// the browser): the address is in the data-cfemail attribute and after the "#" of a /cdn-cgi/l/email-protection
        /// link. A hidden address becomes its text, and a link to the protection page a mailto: link.
        /// </summary>
        protected static void DecodeCloudflareEmails(IElement element)
        {
            foreach (var link in element.QuerySelectorAll("a[href*='/cdn-cgi/l/email-protection']").ToList())
            {
                var href = link.GetAttribute("href");
                var hash = href.IndexOf('#');
                var email = (hash >= 0 ? DecodeCloudflareEmail(href.Substring(hash + 1)) : null)
                            ?? DecodeCloudflareEmail((link.QuerySelector("[data-cfemail]") ?? link).GetAttribute("data-cfemail"));
                if (email != null)
                {
                    link.SetAttribute("href", $"mailto:{email}");
                }
            }

            foreach (var hidden in element.QuerySelectorAll("[data-cfemail]").ToList())
            {
                var email = DecodeCloudflareEmail(hidden.GetAttribute("data-cfemail"));
                if (email == null)
                {
                    continue;
                }

                if (hidden.LocalName == "a")
                {
                    hidden.RemoveAttribute("data-cfemail");
                    hidden.RemoveAttribute("class");
                    hidden.TextContent = email;
                }
                else
                {
                    hidden.Replace(hidden.Owner.CreateTextNode(email));
                }
            }
        }

        protected abstract RemoteNews ParseDocument(IDocument document, string url);

        protected IList<RemoteNews> GetPublications(string address, string anchorSelector, string urlShouldContain = "", int count = 0, bool throwOnEmpty = true)
        {
            var document = this.Parser.ParseDocument(this.ReadStringFromUrl($"{this.BaseUrl}{address}"));
            var links = document.QuerySelectorAll(anchorSelector)
                .Select(x => this.NormalizeUrl(x?.Attributes["href"]?.Value))
                .Where(x => x?.Contains(urlShouldContain) == true).Distinct().ToList();

            if (count > 0)
            {
                links = links.Take(count).ToList();
            }

            if (!links.Any() && throwOnEmpty)
            {
                throw new Exception("No publications found.");
            }

            var news = links.Select(this.GetPublication).Where(x => x != null).ToList();
            return news;
        }

        /// <summary>
        /// Reads the list pages 1, 2, ... (at most <paramref name="maxPages"/>) and yields each news on them once. The list
        /// ends at the first page that brings no news not seen on the pages before it: past the last page some sites
        /// show an empty page, others the last page again or just the newest news that every page carries.
        /// </summary>
        protected IEnumerable<RemoteNews> GetPublicationsFromListPages(Func<int, string> pageAddress, string anchorSelector, int maxPages)
        {
            var seenUrls = new HashSet<string>();
            for (var page = 1; page <= maxPages; page++)
            {
                var document = this.Parser.ParseDocument(this.ReadStringFromUrl($"{this.BaseUrl}{pageAddress(page)}"));
                var links = document.QuerySelectorAll(anchorSelector)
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

        protected string GetUrlParameterValue(string url, string parameterName)
        {
            var matches = Regex.Matches(url, @"[\?&](([^&=]+)=([^&=#]*))", RegexOptions.Compiled);
            var parameters = matches.Cast<Match>().ToDictionary(
                m => Uri.UnescapeDataString(m.Groups[2].Value),
                m => Uri.UnescapeDataString(m.Groups[3].Value));
            return parameters[parameterName];
        }

        protected virtual string ReadStringFromUrl(string url)
        {
            url = new Uri(url).GetLeftPart(UriPartial.Query); // Remove hash fragment

            // Request and transparently decompress gzip/brotli. Some sites (e.g. bnb.bg) only serve their
            // real markup when the client advertises Accept-Encoding the way a browser does; without it they
            // return a near-empty shell, which made the scraper see no content. Decompression happens before
            // any custom Encoding decode below, so windows-1251 sources are unaffected.
            string Fetch(string target)
            {
                using var handler = new HttpClientHandler
                {
                    AutomaticDecompression = DecompressionMethods.All,
                    CheckCertificateRevocationList = this.CheckCertificateRevocation,
                };
                using var httpClient = new HttpClient(handler);

                if (this.UseHttp2)
                {
                    // RequestVersionOrLower still falls back to 1.1 for servers that don't offer h2.
                    httpClient.DefaultRequestVersion = HttpVersion.Version20;
                    httpClient.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;
                }

                httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", GlobalConstants.DefaultUserAgent);
                if (this.Headers != null)
                {
                    foreach (var (header, value) in this.Headers)
                    {
                        httpClient.DefaultRequestHeaders.TryAddWithoutValidation(header, value);
                    }
                }

                using var response = httpClient.GetAsync(target).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();
                if (this.Encoding != null)
                {
                    var bytes = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                    return this.Encoding.GetString(bytes);
                }

                return response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            }

            if (!this.UseProxy || this.DisableProxy || GlobalConstants.ProxyHosts.Length == 0)
            {
                return Fetch(url);
            }

            // Relay egress IPs differ in which sites they can reach (some get 403/404-blocked, some a challenge page),
            // so try the hosts in random order and fail over to the next on any error rather than giving up on the first.
            Exception lastError = null;
            foreach (var host in GlobalConstants.ProxyHosts.OrderBy(_ => Guid.NewGuid()))
            {
                try
                {
                    var content = Fetch(ProxyUrlBuilder.WrapWith(url, host));
                    if (!this.IsChallengePage(content))
                    {
                        return content;
                    }

                    lastError = new HttpRequestException($"The relay {host} got the site's bot challenge page.");
                }
                catch (Exception error)
                {
                    lastError = error;
                }
            }

            throw lastError ?? new HttpRequestException("No relay host could fetch the URL.");
        }

        // TODO: Normalize using current url as base url instead of this.BaseUrl?
        protected string NormalizeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return null;
            }

            if (!Uri.TryCreate(new Uri(this.BaseUrl), url, out var result))
            {
                return url;
            }

            return result.ToString();
        }

        protected void NormalizeUrlsRecursively(IElement element)
        {
            if (element == null)
            {
                return;
            }

            if (element.Attributes["href"] != null)
            {
                element.SetAttribute("href", this.NormalizeUrl(element.Attributes["href"].Value));
            }

            if (element.Attributes["src"] != null)
            {
                element.SetAttribute("src", this.NormalizeUrl(element.Attributes["src"].Value));
            }

            foreach (var node in element.Children)
            {
                this.NormalizeUrlsRecursively(node);
            }
        }
    }
}
