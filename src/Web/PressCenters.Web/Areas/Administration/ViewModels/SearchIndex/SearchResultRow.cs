namespace PressCenters.Web.Areas.Administration.ViewModels.SearchIndex
{
    using System;

    public class SearchResultRow
    {
        public int Id { get; set; }

        public string Title { get; set; }

        public string SourceShortName { get; set; }

        public DateTime CreatedOn { get; set; }

        public DateTime? ModifiedOn { get; set; }

        public bool IsDeleted { get; set; }
    }
}
