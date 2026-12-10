namespace PressCenters.Services.Data.Search
{
    using System;

    public class NewsSearchExplanation
    {
        public string Query { get; set; }

        public NewsSearchResult Result { get; set; }

        public TimeSpan Elapsed { get; set; }
    }
}
