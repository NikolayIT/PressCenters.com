namespace PressCenters.Services.Data.Search
{
    public interface INewsSearchIndex
    {
        /// <summary>
        /// The ids of one page of the news that match <paramref name="search"/> (see <see cref="NewsSearchQueryParser"/>),
        /// the newest first, and their total count. Null when the text has nothing to search for.
        /// </summary>
        NewsSearchResult Search(string search, int skip, int take);

        NewsSearchIndexStatus GetStatus();

        /// <summary>
        /// Builds the index again from the database at the next sync. Searches use the current index until the new
        /// one is complete.
        /// </summary>
        void RequestRebuild();
    }
}
