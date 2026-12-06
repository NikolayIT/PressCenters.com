namespace PressCenters.Services.Data.Tests
{
    using System;
    using System.Linq;

    using Microsoft.EntityFrameworkCore;

    using PressCenters.Data;
    using PressCenters.Data.Seeding;

    using Xunit;

    public class SourcesSeederTests
    {
        // A retired source keeps its row (and so its news keep their source); only its recurring job is removed. A
        // misspelled entry would leave the job running, and a removed seeder row would leave the news without a source.
        [Fact]
        public void RetiredTypeNamesShouldBeSeededSources()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            using var dbContext = new ApplicationDbContext(options);

            new SourcesSeeder().Seed(dbContext, null);
            dbContext.SaveChanges();

            Assert.NotEmpty(SourcesSeeder.RetiredTypeNames);
            var seededTypeNames = dbContext.Sources.Select(x => x.TypeName).ToList();
            Assert.All(SourcesSeeder.RetiredTypeNames, x => Assert.Contains(x, seededTypeNames));
            Assert.Equal(SourcesSeeder.RetiredTypeNames.Count, SourcesSeeder.RetiredTypeNames.Distinct().Count());
        }
    }
}
