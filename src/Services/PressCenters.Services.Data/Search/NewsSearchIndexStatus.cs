namespace PressCenters.Services.Data.Search
{
    using System;

    public class NewsSearchIndexStatus
    {
        public string IndexPath { get; set; }

        /// <summary>
        /// Gets or sets the news in the index the searches use; null while there is no index.
        /// </summary>
        public int? DocumentsCount { get; set; }

        public long SizeInBytes { get; set; }

        public bool IsRebuilding { get; set; }

        public int RebuildProcessed { get; set; }

        public int RebuildTotal { get; set; }

        public bool IsRebuildRequested { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the last sync found the index locked by another process: an
        /// overlapping IIS worker process while the application pool recycles.
        /// </summary>
        public bool IsLockedByAnotherProcess { get; set; }

        public DateTime? LastSyncUtc { get; set; }

        public DateTime? LastRebuildUtc { get; set; }

        public TimeSpan? LastRebuildDuration { get; set; }

        public string LastError { get; set; }
    }
}
