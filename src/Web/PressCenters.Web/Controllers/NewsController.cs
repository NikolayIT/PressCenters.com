namespace PressCenters.Web.Controllers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Microsoft.AspNetCore.Mvc;

    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;
    using PressCenters.Services.Data.Search;
    using PressCenters.Services.Mapping;
    using PressCenters.Web.ViewModels.News;

    public class NewsController : BaseController
    {
        private const int ItemsPerPage = 10;

        private readonly IDeletableEntityRepository<News> newsRepository;

        private readonly INewsSearchIndex searchIndex;

        public NewsController(IDeletableEntityRepository<News> newsRepository, INewsSearchIndex searchIndex)
        {
            this.newsRepository = newsRepository;
            this.searchIndex = searchIndex;
        }

        public IActionResult List(int id, string search)
        {
            // The upper bound keeps (id - 1) * ItemsPerPage from overflowing into a negative OFFSET (a SQL error).
            id = Math.Clamp(id, 1, (int.MaxValue / ItemsPerPage) + 1);
            var skip = (id - 1) * ItemsPerPage;

            // The ids of the page come first, from the Lucene index for a search, else from the narrow
            // IX_News_IsDeleted_CreatedOn_Id index; only then are those news read. With the whole rows (Content included)
            // in the OFFSET query, SQL Server scanned the clustered index for the deep pages that crawlers request: up to
            // 860k reads and a second of CPU per page, 16% of the shared server's SQL CPU (December 2026).
            IReadOnlyList<int> ids;
            int newsCount;
            var searchResult = this.searchIndex.Search(search, skip, ItemsPerPage);
            if (searchResult != null)
            {
                ids = searchResult.Ids;
                newsCount = searchResult.TotalCount;
            }
            else
            {
                var query = this.newsRepository.All();
                ids = query.OrderByDescending(x => x.CreatedOn)
                    .ThenByDescending(x => x.Id)
                    .Select(x => x.Id)
                    .Skip(skip)
                    .Take(ItemsPerPage)
                    .ToList();
                newsCount = query.Count();
            }

            // A news deleted after the index took it is left out; the next sync of the index removes it.
            var news = ids.Count == 0
                ? new List<NewsViewModel>()
                : this.newsRepository.All()
                    .Where(x => ids.Contains(x.Id))
                    .OrderByDescending(x => x.CreatedOn)
                    .ThenByDescending(x => x.Id)
                    .To<NewsViewModel>()
                    .ToList();
            var viewModel = new NewsListViewModel
                        {
                            News = news,
                            CurrentPage = id,
                            PagesCount = (int)Math.Ceiling(newsCount / (decimal)ItemsPerPage),
                            NewsCount = newsCount,
                            Search = search,
                            IsSearchUnavailable = searchResult is { IsAvailable: false },
                        };
            return this.View(viewModel);
        }

        public IActionResult ById(int id, string slug)
        {
            var news = this.newsRepository.All().Where(x => x.Id == id).To<NewsViewModel>().FirstOrDefault();
            if (news == null)
            {
                return this.NotFound();
            }

            return this.View(news);
        }
    }
}
