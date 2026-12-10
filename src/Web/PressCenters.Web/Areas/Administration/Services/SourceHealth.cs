namespace PressCenters.Web.Areas.Administration.Services
{
    using System;

    using Hangfire.States;

    public class SourceHealth
    {
        /// <summary>
        /// A source with no news published for this long is quiet: its site may have moved its news (see
        /// TROUBLESHOOTING.md), or it just publishes rarely.
        /// </summary>
        public static readonly TimeSpan QuietAfter = TimeSpan.FromDays(30);

        public int Id { get; set; }

        public string ShortName { get; set; }

        public string Name { get; set; }

        public string Url { get; set; }

        public string TypeName { get; set; }

        public bool IsRetired { get; set; }

        public int NewsCount { get; set; }

        /// <summary>
        /// Gets or sets the news published in the last <see cref="QuietAfter"/>.
        /// </summary>
        public int RecentNewsCount { get; set; }

        /// <summary>
        /// Gets or sets the publication date (local time) of the newest news.
        /// </summary>
        public DateTime? LastNewsOn { get; set; }

        /// <summary>
        /// Gets or sets the id of the news added last (a backfilled old news can be newer than the latest published).
        /// </summary>
        public int? LastAddedNewsId { get; set; }

        /// <summary>
        /// Gets or sets the id of its recurring Hangfire job; null when there is none.
        /// </summary>
        public string JobId { get; set; }

        public string LastJobState { get; set; }

        public DateTime? LastRunUtc { get; set; }

        public DateTime? NextRunUtc { get; set; }

        /// <summary>
        /// Gets or sets the exception message of the last run when it failed.
        /// </summary>
        public string Error { get; set; }

        public SourceStatus Status =>
            this.IsRetired ? SourceStatus.Retired
            : this.LastJobState == FailedState.StateName ? SourceStatus.Failing
            : this.JobId == null ? SourceStatus.NoJob
            : this.LastNewsOn == null || this.LastNewsOn < DateTime.Now - QuietAfter ? SourceStatus.Quiet
            : SourceStatus.Ok;
    }
}
