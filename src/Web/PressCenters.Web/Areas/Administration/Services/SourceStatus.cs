namespace PressCenters.Web.Areas.Administration.Services
{
    /// <summary>
    /// In the order the sources page lists them: the ones that need attention first.
    /// </summary>
    public enum SourceStatus
    {
        /// <summary>The last run of its job failed.</summary>
        Failing,

        /// <summary>No job (Hangfire lost it, or it is registered at the next start).</summary>
        NoJob,

        /// <summary>No news published for <see cref="SourceHealth.QuietAfter"/>.</summary>
        Quiet,

        /// <summary>Works.</summary>
        Ok,

        /// <summary>In SourcesSeeder.RetiredTypeNames: no job, its news stay.</summary>
        Retired,
    }
}
