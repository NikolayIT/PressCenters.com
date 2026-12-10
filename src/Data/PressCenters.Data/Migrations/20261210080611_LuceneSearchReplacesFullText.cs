#nullable disable

namespace PressCenters.Data.Migrations
{
    using Microsoft.EntityFrameworkCore.Migrations;

    /// <summary>
    /// The search moved from SQL Server full-text search (FREETEXT over News.SearchText, the distinct words of the news
    /// kept in an extra column, and the NewsCatalog full-text catalog) to a Lucene.NET index outside the database
    /// (PressCenters.Services.Data.Search). Drops both, about 1.15 GB in production, and adds the ModifiedOn index the
    /// Lucene index syncs and reconciles by.
    /// </summary>
    public partial class LuceneSearchReplacesFullText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The full-text index (created by hand in production, absent elsewhere) must go before its column, and outside
            // a transaction: SQL Server does not allow DROP FULLTEXT INDEX / CATALOG in one. So EF logs that this migration
            // is not atomic; IF EXISTS makes it safe to run again if the application stops between these and the rest.
            migrationBuilder.Sql(
                @"IF EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'[dbo].[News]'))
    DROP FULLTEXT INDEX ON [dbo].[News];",
                suppressTransaction: true);
            migrationBuilder.Sql(
                @"IF EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = N'NewsCatalog')
    DROP FULLTEXT CATALOG [NewsCatalog];",
                suppressTransaction: true);

            // Only marks the column as dropped; the weekly DbCleanupJob rebuild of PK_News frees its pages.
            migrationBuilder.DropColumn(
                name: "SearchText",
                table: "News");

            migrationBuilder.CreateIndex(
                name: "IX_News_ModifiedOn",
                table: "News",
                column: "ModifiedOn")
                .Annotation("SqlServer:Include", new[] { "IsDeleted" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The column comes back empty and without the full-text index: the search of the earlier code finds nothing
            // until UpdateSearchTextSandbox (in the git history) fills it and the index is created again.
            migrationBuilder.DropIndex(
                name: "IX_News_ModifiedOn",
                table: "News");

            migrationBuilder.AddColumn<string>(
                name: "SearchText",
                table: "News",
                type: "nvarchar(max)",
                nullable: true);
        }
    }
}
