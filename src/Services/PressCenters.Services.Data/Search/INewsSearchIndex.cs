namespace PressCenters.Services.Data.Search
{
    using System.Collections.Generic;

    public interface INewsSearchIndex
    {
        /// <summary>
        /// The ids of one page of the news that match <paramref name="search"/> (see <see cref="NewsSearchQueryParser"/>),
        /// the newest first, and their total count. Null when the text has nothing to search for.
        /// </summary>
        NewsSearchResult Search(string search, int skip, int take);

        /// <summary>
        /// The first <paramref name="take"/> results of <paramref name="search"/> with the Lucene query it was parsed into
        /// and the time it took, for the administration. Null when the text has nothing to search for.
        /// </summary>
        NewsSearchExplanation Explain(string search, int take);

        /// <summary>
        /// The terms the index keeps for <paramref name="text"/> (lower case, without stop words, stemmed).
        /// </summary>
        IReadOnlyList<string> Analyze(string text);

        /// <summary>
        /// Whether the news is in the index the searches use; null while there is no index.
        /// </summary>
        bool? Contains(int newsId);

        NewsSearchIndexStatus GetStatus();

        /// <summary>
        /// Builds the index again from the database at the next sync. Searches use the current index until the new
        /// one is complete.
        /// </summary>
        void RequestRebuild();
    }
}
