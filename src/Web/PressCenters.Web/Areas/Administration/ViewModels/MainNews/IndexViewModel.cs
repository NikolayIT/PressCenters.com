namespace PressCenters.Web.Areas.Administration.ViewModels.MainNews
{
    using System.Collections.Generic;

    using Hangfire.Storage;

    using PressCenters.Web.Areas.Administration.Services;

    public class IndexViewModel
    {
        public IList<MainNewsSourceHealth> Sources { get; set; }

        /// <summary>
        /// Gets or sets the recurring MainNewsGetterJob (every 2 minutes, all providers); null when there is none.
        /// </summary>
        public RecurringJobDto Job { get; set; }
    }
}
