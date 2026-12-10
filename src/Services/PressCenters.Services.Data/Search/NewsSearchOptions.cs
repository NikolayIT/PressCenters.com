namespace PressCenters.Services.Data.Search
{
    using System;
    using System.IO;

    /// <summary>
    /// The "NewsSearch" configuration section of the Lucene index of the news.
    /// </summary>
    public class NewsSearchOptions
    {
        public const string SectionName = "NewsSearch";

        /// <summary>
        /// Gets or sets the folder of the index. A relative path is under the application's folder; empty is
        /// App_Data/lucene there. Keep it outside wwwroot.
        /// </summary>
        public string IndexPath { get; set; }

        /// <summary>
        /// Gets or sets how often the index takes the news added, changed or deleted since the previous time.
        /// </summary>
        public TimeSpan SyncInterval { get; set; } = TimeSpan.FromMinutes(1);

        /// <summary>
        /// Gets or sets how often the ids in the index are compared with the database, which finds what the regular
        /// sync cannot see: a hard-deleted news, or one inserted or deleted with plain SQL.
        /// </summary>
        public TimeSpan ReconcileInterval { get; set; } = TimeSpan.FromHours(1);

        /// <summary>
        /// Gets or sets the threads that read the text of the news and index it in a full rebuild. The production
        /// server shares its CPUs with SQL Server and other sites, so the default is a few.
        /// </summary>
        public int RebuildParallelism { get; set; } = 2;

        public string GetFullIndexPath() =>
            Path.GetFullPath(
                Path.Combine(
                    AppContext.BaseDirectory,
                    string.IsNullOrWhiteSpace(this.IndexPath) ? Path.Combine("App_Data", "lucene") : this.IndexPath));
    }
}
