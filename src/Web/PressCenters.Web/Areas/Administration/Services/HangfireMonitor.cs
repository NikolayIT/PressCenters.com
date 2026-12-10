namespace PressCenters.Web.Areas.Administration.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using Hangfire;
    using Hangfire.States;
    using Hangfire.Storage;
    using Hangfire.Storage.Monitoring;

    /// <summary>
    /// The state of the Hangfire jobs for the administration, read from Hangfire's storage (the HangFire tables), so it
    /// works on a development machine too, where no Hangfire server runs.
    /// </summary>
    public class HangfireMonitor
    {
        private readonly JobStorage storage;

        public HangfireMonitor(JobStorage storage)
        {
            this.storage = storage;
        }

        public IReadOnlyDictionary<string, RecurringJobDto> GetRecurringJobs()
        {
            using var connection = this.storage.GetConnection();
            return connection.GetRecurringJobs().ToDictionary(x => x.Id, StringComparer.Ordinal);
        }

        public StatisticsDto GetStatistics() => this.storage.GetMonitoringApi().GetStatistics();

        /// <summary>
        /// The exception message of the job's last Failed state, or null.
        /// </summary>
        public string GetFailureMessage(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                return null;
            }

            // The history is the newest state first.
            var failed = this.storage.GetMonitoringApi().JobDetails(jobId)?.History?
                .FirstOrDefault(x => x.StateName == FailedState.StateName);
            if (failed == null)
            {
                return null;
            }

            return failed.Data != null && failed.Data.TryGetValue("ExceptionMessage", out var message)
                ? message
                : failed.Reason;
        }
    }
}
