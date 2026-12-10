namespace PressCenters.Web.Areas.Administration.Services
{
    using System;

    public class MainNewsSourceHealth
    {
        /// <summary>
        /// A provider whose headline has not changed for this long is probably broken (its site changed its markup).
        /// </summary>
        public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(24);

        public int Id { get; set; }

        public string Name { get; set; }

        public string Url { get; set; }

        public string TypeName { get; set; }

        public MainNewsHeadline Last { get; set; }

        public bool IsStale => this.Last == null || DateTime.UtcNow - this.Last.CreatedOn > StaleAfter;
    }
}
