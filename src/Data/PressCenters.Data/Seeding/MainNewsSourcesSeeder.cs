namespace PressCenters.Data.Seeding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using PressCenters.Data.Models;

    public class MainNewsSourcesSeeder : ISeeder
    {
        public void Seed(ApplicationDbContext dbContext, IServiceProvider serviceProvider)
        {
            var mainNewsSources = new List<(string Name, string Url, string TypeName)>
                                  {
                                      ("БНТ", "https://bntnews.bg",
                                          "PressCenters.Services.Sources.MainNews.NewsBntBgMainNewsProvider"),
                                      ("bTV", "https://btvnovinite.bg",
                                          "PressCenters.Services.Sources.MainNews.BtvNoviniteMainNewsProvider"),
                                      ("Nova", "https://nova.bg",
                                          "PressCenters.Services.Sources.MainNews.NovaBgMainNewsProvider"),
                                      /*("News.bg", "https://news.bg",
                                          "PressCenters.Services.Sources.MainNews.NewsBgMainNewsProvider"),*/
                                      ("Dnes.bg", "https://www.dnes.bg",
                                          "PressCenters.Services.Sources.MainNews.DnesBgMainNewsProvider"),
                                      /*("Novini.bg", "https://novini.bg",
                                          "PressCenters.Services.Sources.MainNews.NoviniBgMainNewsProvider"),*/
                                      /*("Vesti.bg", "https://www.vesti.bg",
                                          "PressCenters.Services.Sources.MainNews.VestiBgMainNewsProvider"),*/
                                      ("CNN", "https://edition.cnn.com",
                                          "PressCenters.Services.Sources.MainNews.CnnMainNewsProvider"),
                                      ("Dnevnik.bg", "https://www.dnevnik.bg",
                                          "PressCenters.Services.Sources.MainNews.DnevnikBgMainNewsProvider"),
                                      ("Euronews", "https://www.euronews.com",
                                          "PressCenters.Services.Sources.MainNews.EuronewsMainNewsProvider"),
                                      ("BTA.bg", "http://www.bta.bg/bg",
                                          "PressCenters.Services.Sources.MainNews.BtaBgMainNewsProvider"),
                                      ("Mediapool.bg", "https://www.mediapool.bg",
                                          "PressCenters.Services.Sources.MainNews.MediapoolBgMainNewsProvider"),
                                      /*("AP", "https://www.apnews.com",
                                          "PressCenters.Services.Sources.MainNews.ApMainNewsProvider"),*/
                                      ("БНР", "https://bnr.bg",
                                          "PressCenters.Services.Sources.MainNews.BnrBgMainNewsProvider"),
                                      ("The Guardian", "https://www.theguardian.com",
                                          "PressCenters.Services.Sources.MainNews.GuardianMainNewsProvider"),
                                      /*("Reuters", "https://www.reuters.com",
                                          "PressCenters.Services.Sources.MainNews.ReutersMainNewsProvider"),*/
                                  };

            // Shown after the others, under a "Спорт" heading of their own.
            var sportMainNewsSources = new List<(string Name, string Url, string TypeName)>
                                       {
                                           ("Sportal.bg", "https://sportal.bg",
                                               "PressCenters.Services.Sources.MainNews.SportalBgMainNewsProvider"),
                                       };

            var allMainNewsSources = mainNewsSources.Select(x => (Source: x, IsSport: false))
                .Concat(sportMainNewsSources.Select(x => (Source: x, IsSport: true)));
            foreach (var (mainNewsSource, isSport) in allMainNewsSources)
            {
                var existing = dbContext.MainNewsSources.FirstOrDefault(x => x.TypeName == mainNewsSource.TypeName);
                if (existing == null)
                {
                    dbContext.MainNewsSources.Add(
                        new MainNewsSource
                        {
                            TypeName = mainNewsSource.TypeName,
                            Name = mainNewsSource.Name,
                            Url = mainNewsSource.Url,
                            IsSport = isSport,
                        });
                }
                else if (existing.IsSport != isSport)
                {
                    existing.IsSport = isSport;
                }
            }

            // Commenting a provider out above only stops seeding it: an existing row keeps its homepage tile and keeps
            // being fetched by MainNewsGetterJob. Soft-delete the rows of the providers taken off the homepage.
            var removedTypeNames = new[]
                                   {
                                       "PressCenters.Services.Sources.MainNews.ApMainNewsProvider",
                                   };
            var removedSources = dbContext.MainNewsSources.Where(x => removedTypeNames.Contains(x.TypeName)).ToList();
            foreach (var removedSource in removedSources)
            {
                removedSource.IsDeleted = true;
                removedSource.DeletedOn = DateTime.UtcNow;
            }
        }
    }
}
