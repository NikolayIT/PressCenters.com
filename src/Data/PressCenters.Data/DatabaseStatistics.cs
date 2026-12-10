namespace PressCenters.Data
{
    using System.Collections.Generic;
    using System.Linq;

    using Microsoft.EntityFrameworkCore;

    /// <summary>
    /// The sizes of the database files and tables, for the administration.
    /// </summary>
    public class DatabaseStatistics
    {
        private readonly ApplicationDbContext context;

        public DatabaseStatistics(ApplicationDbContext context)
        {
            this.context = context;
        }

        public IList<DatabaseFileSize> GetFiles() =>
            this.context.Database.SqlQuery<DatabaseFileSize>(
                    $@"SELECT [name] AS [Name], [type_desc] AS [Type], [physical_name] AS [PhysicalName],
    CAST([size] AS bigint) * 8 / 1024 AS [SizeMb],
    CAST(FILEPROPERTY([name], 'SpaceUsed') AS bigint) * 8 / 1024 AS [UsedMb]
FROM [sys].[database_files]")
                .ToList();

        public IList<DatabaseTableSize> GetLargestTables(int count) =>
            this.context.Database.SqlQuery<DatabaseTableSize>(
                    $@"SELECT TOP ({count}) [s].[name] + N'.' + [t].[name] AS [Name],
    (SELECT SUM([p2].[rows]) FROM [sys].[partitions] AS [p2]
        WHERE [p2].[object_id] = [t].[object_id] AND [p2].[index_id] < 2) AS [Rows],
    SUM([a].[total_pages]) * 8 / 1024 AS [TotalMb],
    SUM([a].[used_pages]) * 8 / 1024 AS [UsedMb]
FROM [sys].[tables] AS [t]
JOIN [sys].[schemas] AS [s] ON [s].[schema_id] = [t].[schema_id]
JOIN [sys].[partitions] AS [p] ON [p].[object_id] = [t].[object_id]
JOIN [sys].[allocation_units] AS [a] ON [a].[container_id] = [p].[partition_id]
GROUP BY [s].[name], [t].[name], [t].[object_id]
ORDER BY [TotalMb] DESC")
                .ToList();
    }
}
