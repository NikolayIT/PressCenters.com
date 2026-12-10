namespace PressCenters.Web.Areas.Administration.Controllers
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using Hangfire.States;

    using Microsoft.AspNetCore.Hosting;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.Extensions.Hosting;

    using PressCenters.Data;
    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;
    using PressCenters.Services.CronJobs;
    using PressCenters.Services.Data.Search;
    using PressCenters.Web.Areas.Administration.Services;
    using PressCenters.Web.Areas.Administration.ViewModels.Dashboard;

    public class DashboardController : AdministrationController
    {
        private const int NewsPerDayDays = 14;

        // The index may lag the database by the news of the last minute; more than this means it misses news.
        private const int SearchIndexMaxDifference = 50;

        private const long LowDiskBytes = 10L * 1024 * 1024 * 1024;

        // The worker syncs the search index every minute; this much later it has stopped (or another process holds it).
        private static readonly TimeSpan SearchSyncLateAfter = TimeSpan.FromMinutes(10);

        private readonly IDeletableEntityRepository<News> newsRepository;

        private readonly IDeletableEntityRepository<ApplicationUser> usersRepository;

        private readonly INewsSearchIndex searchIndex;

        private readonly SourcesHealth sourcesHealth;

        private readonly MainNewsHealth mainNewsHealth;

        private readonly HangfireMonitor hangfire;

        private readonly DatabaseStatistics databaseStatistics;

        private readonly IWebHostEnvironment environment;

        public DashboardController(
            IDeletableEntityRepository<News> newsRepository,
            IDeletableEntityRepository<ApplicationUser> usersRepository,
            INewsSearchIndex searchIndex,
            SourcesHealth sourcesHealth,
            MainNewsHealth mainNewsHealth,
            HangfireMonitor hangfire,
            DatabaseStatistics databaseStatistics,
            IWebHostEnvironment environment)
        {
            this.newsRepository = newsRepository;
            this.usersRepository = usersRepository;
            this.searchIndex = searchIndex;
            this.sourcesHealth = sourcesHealth;
            this.mainNewsHealth = mainNewsHealth;
            this.hangfire = hangfire;
            this.databaseStatistics = databaseStatistics;
            this.environment = environment;
        }

        public IActionResult Index()
        {
            // News.CreatedOn is the publication date in local time.
            var now = DateTime.Now;
            var dayAgo = now.AddHours(-24);
            var weekAgo = now.AddDays(-7);
            var news = this.newsRepository.AllAsNoTracking();
            var firstDay = DateTime.Today.AddDays(1 - NewsPerDayDays);
            var perDay = news.Where(x => x.CreatedOn >= firstDay)
                .GroupBy(x => x.CreatedOn.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToDictionary(x => x.Date, x => x.Count);
            var sources = this.sourcesHealth.GetSources();
            var mainNews = this.mainNewsHealth.GetSources();
            var drive = GetDrive();

            var model = new IndexViewModel
            {
                UsersCount = this.usersRepository.AllAsNoTracking().Count(),
                NewsCount = news.Count(),
                NewsLast24Hours = news.Count(x => x.CreatedOn >= dayAgo && x.CreatedOn <= now),
                NewsLast7Days = news.Count(x => x.CreatedOn >= weekAgo && x.CreatedOn <= now),
                NewsPerDay = Enumerable.Range(0, NewsPerDayDays)
                    .Select(x => DateTime.Today.AddDays(-x))
                    .Select(x => new KeyValuePair<DateTime, int>(x, perDay.GetValueOrDefault(x)))
                    .ToList(),
                SourcesCount = sources.Count(x => x.Status != SourceStatus.Retired),
                FailingSourcesCount = sources.Count(x => x.Status == SourceStatus.Failing),
                QuietSourcesCount = sources.Count(x => x.Status == SourceStatus.Quiet),
                MainNewsSourcesCount = mainNews.Count,
                StaleMainNewsSourcesCount = mainNews.Count(x => x.IsStale),
                Hangfire = this.hangfire.GetStatistics(),
                SearchIndex = this.searchIndex.GetStatus(),
                DatabaseFiles = this.databaseStatistics.GetFiles(),
                DiskFreeBytes = drive?.AvailableFreeSpace,
                DiskTotalBytes = drive?.TotalSize,
            };
            model.Alerts = this.GetAlerts(model, sources, mainNews);
            return this.View(model);
        }

        private static DriveInfo GetDrive()
        {
            try
            {
                return new DriveInfo(Path.GetPathRoot(AppContext.BaseDirectory));
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        // The first names; the page behind the alert has them all.
        private static string Names(IEnumerable<string> names)
        {
            const int Shown = 15;
            var list = names.ToList();
            var text = string.Join(", ", list.Take(Shown));
            return list.Count > Shown ? $"{text} and {list.Count - Shown} more" : text;
        }

        private List<AdminAlert> GetAlerts(
            IndexViewModel model,
            IList<SourceHealth> sources,
            IList<MainNewsSourceHealth> mainNews)
        {
            var alerts = new List<AdminAlert>();
            if (this.environment.IsProduction() && model.Hangfire.Servers == 0)
            {
                alerts.Add(new AdminAlert("danger", "No Hangfire server is running: no news are fetched.", "Dashboard"));
            }

            // The jobs that are not a source's: a failed weekly cleanup is not retried (DbCleanupJob).
            var jobs = this.hangfire.GetRecurringJobs();
            foreach (var jobId in new[] { DbCleanupJob.RecurringJobId, MainNewsGetterJob.RecurringJobId })
            {
                if (jobs.TryGetValue(jobId, out var job) && job.LastJobState == FailedState.StateName)
                {
                    var error = this.hangfire.GetFailureMessage(job.LastJobId);
                    alerts.Add(new AdminAlert("danger", $"The last run of {jobId} failed: {error}", "Dashboard"));
                }
            }

            var failing = sources.Where(x => x.Status == SourceStatus.Failing).ToList();
            if (failing.Count > 0)
            {
                alerts.Add(new AdminAlert(
                    "danger",
                    $"{failing.Count} sources failed on their last run: {Names(failing.Select(x => x.ShortName))}.",
                    "Sources"));
            }

            var noJob = sources.Where(x => x.Status == SourceStatus.NoJob).ToList();
            if (noJob.Count > 0)
            {
                alerts.Add(new AdminAlert(
                    "warning",
                    $"{noJob.Count} sources have no Hangfire job: {Names(noJob.Select(x => x.ShortName))}.",
                    "Sources"));
            }

            var staleMainNews = mainNews.Where(x => x.IsStale).ToList();
            if (staleMainNews.Count > 0)
            {
                var hours = MainNewsSourceHealth.StaleAfter.TotalHours;
                var names = Names(staleMainNews.Select(x => x.Name));
                var text = $"{staleMainNews.Count} main news providers have not changed their headline for {hours:0} hours: {names}.";
                alerts.Add(new AdminAlert("warning", text, "MainNews"));
            }

            var index = model.SearchIndex;
            if (index.LastError != null)
            {
                alerts.Add(new AdminAlert("danger", $"The search index failed to sync: {index.LastError}", "SearchIndex"));
            }

            if (index.DocumentsCount == null)
            {
                alerts.Add(new AdminAlert("warning", "There is no search index yet: it is being built.", "SearchIndex"));
            }
            else if (index.LastSyncUtc == null || DateTime.UtcNow - index.LastSyncUtc > SearchSyncLateAfter)
            {
                var locked = index.IsLockedByAnotherProcess ? " (another process holds it)" : string.Empty;
                var text = $"The search index has not synced for over {SearchSyncLateAfter.TotalMinutes:0} minutes{locked}.";
                alerts.Add(new AdminAlert("warning", text, "SearchIndex"));
            }
            else if (!index.IsRebuilding && Math.Abs(index.DocumentsCount.Value - model.NewsCount) > SearchIndexMaxDifference)
            {
                alerts.Add(new AdminAlert(
                    "warning",
                    $"The search index has {index.DocumentsCount:N0} news, the database {model.NewsCount:N0}.",
                    "SearchIndex"));
            }

            if (model.DiskFreeBytes < LowDiskBytes)
            {
                alerts.Add(new AdminAlert(
                    "danger",
                    $"Only {model.DiskFreeBytes / 1073741824.0:N1} GB free on the site's disk.",
                    "Database"));
            }

            var quiet = sources.Where(x => x.Status == SourceStatus.Quiet).ToList();
            if (quiet.Count > 0)
            {
                var days = SourceHealth.QuietAfter.TotalDays;
                var text = $"{quiet.Count} sources have published nothing for {days:0} days: {Names(quiet.Select(x => x.ShortName))}.";
                alerts.Add(new AdminAlert("secondary", text, "Sources"));
            }

            return alerts;
        }
    }
}
