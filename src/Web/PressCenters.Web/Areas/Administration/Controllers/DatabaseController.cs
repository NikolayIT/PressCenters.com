namespace PressCenters.Web.Areas.Administration.Controllers
{
    using System;
    using System.IO;
    using System.Linq;

    using Microsoft.AspNetCore.Mvc;

    using PressCenters.Data;
    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;
    using PressCenters.Services.Data.Search;
    using PressCenters.Web.Areas.Administration.ViewModels.Database;

    public class DatabaseController : AdministrationController
    {
        private const int TablesCount = 15;

        private readonly DatabaseStatistics databaseStatistics;

        private readonly IDeletableEntityRepository<News> newsRepository;

        private readonly INewsSearchIndex searchIndex;

        public DatabaseController(
            DatabaseStatistics databaseStatistics,
            IDeletableEntityRepository<News> newsRepository,
            INewsSearchIndex searchIndex)
        {
            this.databaseStatistics = databaseStatistics;
            this.newsRepository = newsRepository;
            this.searchIndex = searchIndex;
        }

        public IActionResult Index()
        {
            // One scan of News for all the counts (these columns are nvarchar(max), there is no index to use).
            var quality = this.newsRepository.AllAsNoTracking()
                .GroupBy(x => 1)
                .Select(g => new
                {
                    Count = g.Count(),
                    WithoutImage = g.Count(x => x.ImageUrl == null || x.ImageUrl == string.Empty),
                    WithoutOriginalUrl = g.Count(x => x.OriginalUrl == null || x.OriginalUrl == string.Empty),
                    WithoutRemoteId = g.Count(x => x.RemoteId == null || x.RemoteId == string.Empty),
                })
                .FirstOrDefault();

            var model = new IndexViewModel
            {
                Files = this.databaseStatistics.GetFiles(),
                Tables = this.databaseStatistics.GetLargestTables(TablesCount),
                SearchIndexBytes = this.searchIndex.GetStatus().SizeInBytes,
                NewsCount = quality?.Count ?? 0,
                NewsWithoutImage = quality?.WithoutImage ?? 0,
                NewsWithoutOriginalUrl = quality?.WithoutOriginalUrl ?? 0,
                NewsWithoutRemoteId = quality?.WithoutRemoteId ?? 0,
            };

            // The site's disk; in production the database files are on the same one.
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(AppContext.BaseDirectory));
                model.DriveName = drive.Name;
                model.DiskFreeBytes = drive.AvailableFreeSpace;
                model.DiskTotalBytes = drive.TotalSize;
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
            {
                model.DriveName = ex.Message;
            }

            return this.View(model);
        }
    }
}
