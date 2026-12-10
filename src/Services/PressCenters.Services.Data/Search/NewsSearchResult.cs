namespace PressCenters.Services.Data.Search
{
    using System;
    using System.Collections.Generic;

    public class NewsSearchResult
    {
        public NewsSearchResult(int totalCount, IReadOnlyList<int> ids)
        {
            this.IsAvailable = true;
            this.TotalCount = totalCount;
            this.Ids = ids;
        }

        private NewsSearchResult()
        {
            this.Ids = Array.Empty<int>();
        }

        /// <summary>
        /// Gets the result while there is no index yet (it is being built for the first time).
        /// </summary>
        public static NewsSearchResult Unavailable { get; } = new NewsSearchResult();

        public bool IsAvailable { get; }

        public int TotalCount { get; }

        /// <summary>
        /// Gets the ids of the news of the requested page, the newest first.
        /// </summary>
        public IReadOnlyList<int> Ids { get; }
    }
}
