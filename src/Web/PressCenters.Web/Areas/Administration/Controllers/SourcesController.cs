namespace PressCenters.Web.Areas.Administration.Controllers
{
    using System.Linq;

    using Hangfire;

    using Microsoft.AspNetCore.Mvc;

    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;
    using PressCenters.Data.Seeding;
    using PressCenters.Services.CronJobs;
    using PressCenters.Web.Areas.Administration.Services;

    public class SourcesController : AdministrationController
    {
        private readonly IDeletableEntityRepository<Source> sourcesRepository;

        private readonly SourcesHealth sourcesHealth;

        private readonly IRecurringJobManager recurringJobManager;

        public SourcesController(
            IDeletableEntityRepository<Source> sourcesRepository,
            SourcesHealth sourcesHealth,
            IRecurringJobManager recurringJobManager)
        {
            this.sourcesRepository = sourcesRepository;
            this.sourcesHealth = sourcesHealth;
            this.recurringJobManager = recurringJobManager;
        }

        public IActionResult Index() => this.View(this.sourcesHealth.GetSources());

        // Runs the source's job now instead of at its next 10 minutes, e.g. to check a fix after a deploy.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RunNow(int id)
        {
            var source = this.sourcesRepository.AllAsNoTracking().FirstOrDefault(x => x.Id == id);
            if (source == null || SourcesSeeder.RetiredTypeNames.Contains(source.TypeName))
            {
                return this.NotFound();
            }

            this.recurringJobManager.Trigger(GetLatestPublicationsJob.GetRecurringJobId(source));
            this.TempData["Message"] = $"{source.ShortName}: the job is queued. Its result shows here once it has run.";
            return this.RedirectToAction(nameof(this.Index));
        }
    }
}
