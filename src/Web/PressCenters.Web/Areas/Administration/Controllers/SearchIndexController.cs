namespace PressCenters.Web.Areas.Administration.Controllers
{
    using System.Collections.Generic;
    using System.Linq;

    using Microsoft.AspNetCore.Mvc;

    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;
    using PressCenters.Services.Data.Search;
    using PressCenters.Web.Areas.Administration.ViewModels.SearchIndex;

    public class SearchIndexController : AdministrationController
    {
        private const int ResultsCount = 20;

        private readonly INewsSearchIndex searchIndex;

        private readonly IDeletableEntityRepository<News> newsRepository;

        public SearchIndexController(INewsSearchIndex searchIndex, IDeletableEntityRepository<News> newsRepository)
        {
            this.searchIndex = searchIndex;
            this.newsRepository = newsRepository;
        }

        public IActionResult Index(string search, string text, int? newsId)
        {
            var model = new IndexViewModel
            {
                Status = this.searchIndex.GetStatus(),
                DatabaseNewsCount = this.newsRepository.AllAsNoTracking().Count(),
                Search = search,
                Text = text,
                NewsId = newsId,
            };

            if (!string.IsNullOrWhiteSpace(search))
            {
                model.Explanation = this.searchIndex.Explain(search, ResultsCount);
                var ids = model.Explanation?.Result.Ids ?? new List<int>();
                var rows = this.GetNews(ids).ToDictionary(x => x.Id);

                // In the order of the index; an id the database no longer has is shown without a title.
                model.Results = ids.Select(x => rows.GetValueOrDefault(x) ?? new SearchResultRow { Id = x }).ToList();
            }

            if (!string.IsNullOrEmpty(text))
            {
                model.NormalizedText = NewsSearchAnalyzer.Normalize(text);
                model.Terms = this.searchIndex.Analyze(text);
            }

            if (newsId != null)
            {
                model.IsNewsInIndex = this.searchIndex.Contains(newsId.Value);
                model.News = this.GetNews(new[] { newsId.Value }).FirstOrDefault();
            }

            return this.View(model);
        }

        // Builds the index again from the database; the searches use the current one until the new one is complete.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Rebuild()
        {
            this.searchIndex.RequestRebuild();
            this.TempData["Message"] = "The search index is being built again (a few minutes); the searches use the current one meanwhile.";
            return this.RedirectToAction(nameof(this.Index));
        }

        private List<SearchResultRow> GetNews(IReadOnlyCollection<int> ids) =>
            ids.Count == 0
                ? new List<SearchResultRow>()
                : this.newsRepository.AllAsNoTrackingWithDeleted()
                    .Where(x => ids.Contains(x.Id))
                    .Select(x => new SearchResultRow
                    {
                        Id = x.Id,
                        Title = x.Title,
                        SourceShortName = x.Source.ShortName,
                        CreatedOn = x.CreatedOn,
                        ModifiedOn = x.ModifiedOn,
                        IsDeleted = x.IsDeleted,
                    })
                    .ToList();
    }
}
