namespace PressCenters.Services.Data.Search
{
    using System;

    /// <summary>
    /// The columns of a news that the index reads from the database.
    /// </summary>
    public class NewsSearchItem
    {
        public int Id { get; set; }

        public string Title { get; set; }

        public string Content { get; set; }

        public DateTime CreatedOn { get; set; }

        public DateTime? ModifiedOn { get; set; }

        public bool IsDeleted { get; set; }
    }
}
