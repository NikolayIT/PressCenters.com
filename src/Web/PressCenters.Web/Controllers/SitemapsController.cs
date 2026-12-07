namespace PressCenters.Web.Controllers
{
    using System;
    using System.Linq;
    using System.Net.Mime;
    using System.Text;
    using System.Threading.Tasks;

    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.EntityFrameworkCore;

    using PressCenters.Common;
    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;
    using PressCenters.Services;

    [AllowAnonymous]
    public class SitemapsController : BaseController
    {
        private const int UrlsPerFile = 50000;

        private readonly IDeletableEntityRepository<News> newsRepository;

        private readonly ISlugGenerator slugGenerator;

        public SitemapsController(IDeletableEntityRepository<News> newsRepository, ISlugGenerator slugGenerator)
        {
            this.newsRepository = newsRepository;
            this.slugGenerator = slugGenerator;
        }

        public async Task<IActionResult> Sitemap(int id)
        {
            // Without an id (/Sitemaps/Sitemap) or with a huge one, (id - 1) * UrlsPerFile was a negative OFFSET -> 500.
            id = Math.Clamp(id, 1, (int.MaxValue / UrlsPerFile) + 1);
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");

            var news = await this.newsRepository.AllAsNoTracking().OrderBy(x => x.Id).Skip((id - 1) * UrlsPerFile)
                .Take(UrlsPerFile).Select(x => new { x.Id, x.Title, x.CreatedOn, }).ToListAsync();

            foreach (var newsItem in news)
            {
                var url = $"{GlobalConstants.SystemBaseUrl}/News/{newsItem.Id}/{this.slugGenerator.GenerateSlug(newsItem.Title)}";
                sb.AppendLine($"<url><loc>{url}</loc><lastmod>{newsItem.CreatedOn:yyyy-MM-dd}</lastmod></url>");
            }

            sb.AppendLine("</urlset>");
            return this.Content(sb.ToString(), "application/xml");
        }

        // The Google News sitemap: the news of the last two days.
        [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Any)]
        public async Task<IActionResult> News()
        {
            var since = DateTime.Now - GoogleNews.SitemapMaxAge;
            var news = await this.newsRepository.AllAsNoTracking().Where(x => x.CreatedOn >= since)
                .OrderByDescending(x => x.CreatedOn).Take(GoogleNews.SitemapMaxNews)
                .Select(x => new { x.Id, x.Title, x.CreatedOn, }).ToListAsync();

            var xml = GoogleNews.BuildSitemap(
                news.Select(x => ($"{GlobalConstants.SystemBaseUrl}/News/{x.Id}/{this.slugGenerator.GenerateSlug(x.Title)}", x.Title, x.CreatedOn)),
                GlobalConstants.SystemName,
                "bg");
            return this.Content(xml, "application/xml");
        }

        // The sitemap index that robots.txt points to: the sitemaps of all news (UrlsPerFile in each) and the news sitemap.
        [HttpGet("sitemap.xml")]
        [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
        public async Task<IActionResult> Index()
        {
            var count = await this.newsRepository.AllAsNoTracking().CountAsync();
            var files = Math.Max(1, (count + UrlsPerFile - 1) / UrlsPerFile);
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine("<sitemapindex xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");
            for (var i = 1; i <= files; i++)
            {
                sb.AppendLine($"<sitemap><loc>{GlobalConstants.SystemBaseUrl}/Sitemaps/Sitemap/{i}</loc></sitemap>");
            }

            sb.AppendLine($"<sitemap><loc>{GlobalConstants.SystemBaseUrl}/Sitemaps/News</loc></sitemap>");
            sb.AppendLine("</sitemapindex>");
            return this.Content(sb.ToString(), "application/xml");
        }
    }
}
