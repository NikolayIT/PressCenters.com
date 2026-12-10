namespace PressCenters.Web.Areas.Administration.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hangfire.States;

    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;
    using PressCenters.Data.Seeding;
    using PressCenters.Services.CronJobs;

    /// <summary>
    /// The news of each source and the state of its Hangfire job: which sources fail, and which have gone quiet.
    /// </summary>
    public class SourcesHealth
    {
        private readonly IDeletableEntityRepository<Source> sourcesRepository;

        private readonly IDeletableEntityRepository<News> newsRepository;

        private readonly HangfireMonitor hangfire;

        public SourcesHealth(
            IDeletableEntityRepository<Source> sourcesRepository,
            IDeletableEntityRepository<News> newsRepository,
            HangfireMonitor hangfire)
        {
            this.sourcesRepository = sourcesRepository;
            this.newsRepository = newsRepository;
            this.hangfire = hangfire;
        }

        /// <summary>
        /// The sources, the ones that need attention first (failing, then quiet), each group the longest quiet first.
        /// </summary>
        public IList<SourceHealth> GetSources()
        {
            // One grouped query (News.CreatedOn is the publication date, in local time).
            var since = DateTime.Now - SourceHealth.QuietAfter;
            var news = this.newsRepository.AllAsNoTracking()
                .Where(x => x.SourceId != null)
                .GroupBy(x => x.SourceId.Value)
                .Select(g => new
                {
                    SourceId = g.Key,
                    Count = g.Count(),
                    Recent = g.Count(x => x.CreatedOn >= since),
                    LastCreatedOn = g.Max(x => x.CreatedOn),
                    LastId = g.Max(x => x.Id),
                })
                .ToDictionary(x => x.SourceId);
            var jobs = this.hangfire.GetRecurringJobs();

            var sources = new List<SourceHealth>();
            foreach (var source in this.sourcesRepository.AllAsNoTracking().ToList())
            {
                news.TryGetValue(source.Id, out var stats);
                jobs.TryGetValue(GetLatestPublicationsJob.GetRecurringJobId(source), out var job);
                sources.Add(new SourceHealth
                {
                    Id = source.Id,
                    ShortName = source.ShortName,
                    Name = source.Name,
                    Url = source.Url,
                    TypeName = source.TypeName,
                    IsRetired = SourcesSeeder.RetiredTypeNames.Contains(source.TypeName),
                    NewsCount = stats?.Count ?? 0,
                    RecentNewsCount = stats?.Recent ?? 0,
                    LastNewsOn = stats?.LastCreatedOn,
                    LastAddedNewsId = stats?.LastId,
                    JobId = job?.Id,
                    LastJobState = job?.LastJobState,
                    LastRunUtc = job?.LastExecution,
                    NextRunUtc = job?.NextExecution,
                    Error = job?.LastJobState == FailedState.StateName ? this.hangfire.GetFailureMessage(job.LastJobId) : null,
                });
            }

            return sources.OrderBy(x => x.Status).ThenBy(x => x.LastNewsOn ?? DateTime.MinValue).ToList();
        }
    }
}
