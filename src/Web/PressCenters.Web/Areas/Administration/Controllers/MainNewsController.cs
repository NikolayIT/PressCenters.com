namespace PressCenters.Web.Areas.Administration.Controllers
{
    using Hangfire;

    using Microsoft.AspNetCore.Mvc;

    using PressCenters.Services.CronJobs;
    using PressCenters.Web.Areas.Administration.Services;
    using PressCenters.Web.Areas.Administration.ViewModels.MainNews;

    public class MainNewsController : AdministrationController
    {
        private readonly MainNewsHealth mainNewsHealth;

        private readonly HangfireMonitor hangfire;

        private readonly IRecurringJobManager recurringJobManager;

        public MainNewsController(
            MainNewsHealth mainNewsHealth,
            HangfireMonitor hangfire,
            IRecurringJobManager recurringJobManager)
        {
            this.mainNewsHealth = mainNewsHealth;
            this.hangfire = hangfire;
            this.recurringJobManager = recurringJobManager;
        }

        public IActionResult Index()
        {
            this.hangfire.GetRecurringJobs().TryGetValue(MainNewsGetterJob.RecurringJobId, out var job);
            return this.View(new IndexViewModel { Sources = this.mainNewsHealth.GetSources(), Job = job });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RunNow()
        {
            this.recurringJobManager.Trigger(MainNewsGetterJob.RecurringJobId);
            this.TempData["Message"] = "The main news job is queued.";
            return this.RedirectToAction(nameof(this.Index));
        }
    }
}
