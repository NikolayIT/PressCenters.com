namespace PressCenters.Web.Areas.Administration.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;

    /// <summary>
    /// The latest headline of each main news provider (the tiles of the home page). MainNewsGetterJob does not fail for
    /// a broken provider, it only writes to its console, so a provider whose headline stopped changing is the sign.
    /// </summary>
    public class MainNewsHealth
    {
        private readonly IDeletableEntityRepository<MainNewsSource> mainNewsSourcesRepository;

        public MainNewsHealth(IDeletableEntityRepository<MainNewsSource> mainNewsSourcesRepository)
        {
            this.mainNewsSourcesRepository = mainNewsSourcesRepository;
        }

        /// <summary>
        /// The providers, the longest unchanged first.
        /// </summary>
        public IList<MainNewsSourceHealth> GetSources() =>
            this.mainNewsSourcesRepository.AllAsNoTracking()
                .Select(x => new MainNewsSourceHealth
                {
                    Id = x.Id,
                    Name = x.Name,
                    Url = x.Url,
                    TypeName = x.TypeName,

                    // The newest headline: a TOP(1) seek per provider on IX_MainNews_SourceId_IsDeleted.
                    Last = x.MainNews.OrderByDescending(n => n.Id)
                        .Select(n => new MainNewsHeadline { Title = n.Title, OriginalUrl = n.OriginalUrl, CreatedOn = n.CreatedOn })
                        .FirstOrDefault(),
                })
                .ToList()
                .OrderBy(x => x.Last?.CreatedOn ?? DateTime.MinValue)
                .ToList();
    }
}
