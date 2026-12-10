namespace PressCenters.Services.CronJobs
{
    using System.Threading.Tasks;

    using Hangfire;

    using PressCenters.Data.Common;
    using PressCenters.Data.Models;

    public class DbCleanupJob
    {
        public const string RecurringJobId = "DbCleanupJob";

        private readonly IDbQueryRunner queryRunner;

        public DbCleanupJob(IDbQueryRunner queryRunner)
        {
            this.queryRunner = queryRunner;
        }

        // No retries: each would rebuild PK_News and PK_MainNews again on the shared server. A failure shows on the
        // administration dashboard, and the job runs again the next week.
        [AutomaticRetry(Attempts = 0)]
        public async Task Work()
        {
            await this.queryRunner.RunQueryAsync(
                $"ALTER INDEX [PK_{nameof(News)}] ON [dbo].[{nameof(News)}] REBUILD;");

            await this.queryRunner.RunQueryAsync(
                $"ALTER INDEX [PK_{nameof(MainNews)}] ON [dbo].[{nameof(MainNews)}] REBUILD;");

            // Hangfire keeps Failed jobs forever (their ExpireAt stays NULL), so permanently-broken external
            // sources (sites returning 403/409/522) drip ~1 failed job every few minutes and the table grows
            // without bound (it had reached ~5M). Purge Failed jobs older than 7 days in small batches; the FK
            // cascade also clears their HangFire.State and HangFire.JobParameter rows. Runs on the app's
            // SqlClient connection (QUOTED_IDENTIFIER ON) -- required for DML on Job's filtered index.
            await this.queryRunner.RunQueryAsync(
                @"SET NOCOUNT ON;
DECLARE @r INT = 1;
WHILE @r > 0
BEGIN
    DELETE TOP (5000) FROM [HangFire].[Job]
    WHERE [StateName] = N'Failed' AND [CreatedAt] < DATEADD(DAY, -7, GETUTCDATE());
    SET @r = @@ROWCOUNT;
END");

            // Hangfire.Console keeps a "console:refs:<console id>" hash (its Value is the job id) for the console of each
            // job. It expires with its job, but a Failed job never expires, and the Failed jobs deleted above leave their
            // refs behind for good: 5.08 million of them (0.86 GB) had piled up by December 2026. Delete those whose job
            // is gone.
            await this.queryRunner.RunQueryAsync(
                @"SET NOCOUNT ON;
DECLARE @r INT = 1;
WHILE @r > 0
BEGIN
    DELETE TOP (5000) h FROM [HangFire].[Hash] h
    WHERE h.[Key] LIKE N'console:refs:%' AND h.[ExpireAt] IS NULL
        AND NOT EXISTS (SELECT 1 FROM [HangFire].[Job] j WHERE j.[Id] = TRY_CAST(h.[Value] AS BIGINT));
    SET @r = @@ROWCOUNT;
END");
        }
    }
}
