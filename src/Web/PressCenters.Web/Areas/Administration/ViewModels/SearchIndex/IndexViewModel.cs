namespace PressCenters.Web.Areas.Administration.ViewModels.SearchIndex
{
    using System.Collections.Generic;

    using PressCenters.Services.Data.Search;

    public class IndexViewModel
    {
        public NewsSearchIndexStatus Status { get; set; }

        public int DatabaseNewsCount { get; set; }

        public string Search { get; set; }

        /// <summary>
        /// Gets or sets the parsed query and the results of <see cref="Search"/>; null when it has nothing to search for.
        /// </summary>
        public NewsSearchExplanation Explanation { get; set; }

        public IList<SearchResultRow> Results { get; set; }

        public string Text { get; set; }

        public string NormalizedText { get; set; }

        public IReadOnlyList<string> Terms { get; set; }

        public int? NewsId { get; set; }

        public bool? IsNewsInIndex { get; set; }

        /// <summary>
        /// Gets or sets the news with <see cref="NewsId"/> as the database has it; null when there is none.
        /// </summary>
        public SearchResultRow News { get; set; }
    }
}
