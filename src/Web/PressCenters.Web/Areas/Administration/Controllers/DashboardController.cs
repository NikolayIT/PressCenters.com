namespace PressCenters.Web.Areas.Administration.Controllers
{
    using System.Linq;

    using Microsoft.AspNetCore.Mvc;

    using PressCenters.Data.Common;
    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;
    using PressCenters.Services.Data.Search;
    using PressCenters.Web.Areas.Administration.ViewModels.Dashboard;

    public class DashboardController : AdministrationController
    {
        private readonly IDeletableEntityRepository<News> newsRepository;

        private readonly IDeletableEntityRepository<ApplicationUser> usersRepository;

        private readonly IDbQueryRunner queryRunner;

        private readonly INewsSearchIndex searchIndex;

        public DashboardController(
            IDeletableEntityRepository<News> newsRepository,
            IDeletableEntityRepository<ApplicationUser> usersRepository,
            IDbQueryRunner queryRunner,
            INewsSearchIndex searchIndex)
        {
            this.newsRepository = newsRepository;
            this.usersRepository = usersRepository;
            this.queryRunner = queryRunner;
            this.searchIndex = searchIndex;
        }

        public IActionResult Index()
        {
            var viewModel = new IndexViewModel
                            {
                                UsersCount = this.usersRepository.All().Count(),
                                CountNullNewsImageUrls = this.newsRepository.All().Count(x => string.IsNullOrWhiteSpace(x.ImageUrl)),
                                CountNullNewsOriginalUrl = this.newsRepository.All().Count(x => string.IsNullOrWhiteSpace(x.OriginalUrl)),
                                CountNullNewsRemoteId = this.newsRepository.All().Count(x => string.IsNullOrWhiteSpace(x.RemoteId)),
                                SearchIndex = this.searchIndex.GetStatus(),
                            };
            return this.View(viewModel);
        }

        // Builds the search index again from the database (a few minutes); the searches use the current one meanwhile.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RebuildSearchIndex()
        {
            this.searchIndex.RequestRebuild();
            return this.RedirectToAction(nameof(this.Index));
        }
    }
}
