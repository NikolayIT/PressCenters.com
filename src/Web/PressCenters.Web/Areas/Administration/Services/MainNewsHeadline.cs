namespace PressCenters.Web.Areas.Administration.Services
{
    using System;

    public class MainNewsHeadline
    {
        public string Title { get; set; }

        public string OriginalUrl { get; set; }

        /// <summary>
        /// Gets or sets when the headline was taken (UTC: the DbContext sets it on insert).
        /// </summary>
        public DateTime CreatedOn { get; set; }
    }
}
