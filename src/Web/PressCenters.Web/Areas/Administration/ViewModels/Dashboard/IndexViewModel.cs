namespace PressCenters.Web.Areas.Administration.ViewModels.Dashboard
{
    using System;
    using System.Collections.Generic;

    using Hangfire.Storage.Monitoring;

    using PressCenters.Data;
    using PressCenters.Services.Data.Search;

    public class IndexViewModel
    {
        public IList<AdminAlert> Alerts { get; set; }

        public int UsersCount { get; set; }

        public int NewsCount { get; set; }

        public int NewsLast24Hours { get; set; }

        public int NewsLast7Days { get; set; }

        /// <summary>
        /// Gets or sets the news published on each of the last days, the newest first.
        /// </summary>
        public IList<KeyValuePair<DateTime, int>> NewsPerDay { get; set; }

        public int SourcesCount { get; set; }

        public int FailingSourcesCount { get; set; }

        public int QuietSourcesCount { get; set; }

        public int MainNewsSourcesCount { get; set; }

        public int StaleMainNewsSourcesCount { get; set; }

        public StatisticsDto Hangfire { get; set; }

        public NewsSearchIndexStatus SearchIndex { get; set; }

        public IList<DatabaseFileSize> DatabaseFiles { get; set; }

        public long? DiskFreeBytes { get; set; }

        public long? DiskTotalBytes { get; set; }
    }
}
