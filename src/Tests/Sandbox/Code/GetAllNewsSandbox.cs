namespace Sandbox.Code
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using PressCenters.Common;
    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;
    using PressCenters.Services.Data;
    using PressCenters.Services.Sources;

    public class GetAllNewsSandbox
    {
        public async Task Work(IServiceProvider serviceProvider)
        {
            var newsService = serviceProvider.GetService<INewsService>();
            var sourcesRepository = serviceProvider.GetService<IDeletableEntityRepository<Source>>();
            var newsRepository = serviceProvider.GetService<IDeletableEntityRepository<News>>();

            // Controlled entirely via environment variables so the same build can be pointed at a local test
            // database or production without editing code:
            //   BACKFILL_SOURCES        comma-separated TypeName substrings to run (required; nothing runs otherwise)
            //   BACKFILL_MAX_PER_SOURCE  cap on inserts per source (default: no cap) -- use for local smoke tests
            //   BACKFILL_STOP_EXISTING   stop a source after this many consecutive already-existing items
            //                            (default 40; 0 = never stop = full backfill). GetAllPublications yields
            //                            newest-first, so this fills a recent "tail" gap and stops once it reaches
            //                            news already in the DB. Set 0 to also fill old internal gaps.
            //   BACKFILL_IMAGES          "1" to also download+resize images into the configured image storage
            //                            (R2 when appsettings.Production.json has the R2 section, else Images:LocalRoot)
            //   BACKFILL_UPDATE_EXISTING "1" to re-parse the news already in the database too: one whose title, content or
            //                            image address now parses differently is updated (never its date; a changed
            //                            image is downloaded again with BACKFILL_IMAGES). For after a parser fix, with
            //                            BACKFILL_STOP_EXISTING=0.
            var targets = (Environment.GetEnvironmentVariable("BACKFILL_SOURCES") ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (targets.Length == 0)
            {
                Console.WriteLine("BACKFILL_SOURCES is empty -- nothing to do.");
                return;
            }

            var maxPerSource = int.TryParse(Environment.GetEnvironmentVariable("BACKFILL_MAX_PER_SOURCE"), out var mx) ? mx : int.MaxValue;
            var stopExisting = int.TryParse(Environment.GetEnvironmentVariable("BACKFILL_STOP_EXISTING"), out var se) ? se : 40;
            var downloadImages = Environment.GetEnvironmentVariable("BACKFILL_IMAGES") == "1";
            var updateExisting = Environment.GetEnvironmentVariable("BACKFILL_UPDATE_EXISTING") == "1";

            // Politeness delay between articles (ms). Bulk bursts get the relay/target site to rate-limit
            // (502/403), so space the requests out for large backfills.
            var delayMs = int.TryParse(Environment.GetEnvironmentVariable("BACKFILL_DELAY_MS"), out var dm) ? dm : 0;

            // Bypass the proxy relay (fetch directly). The relay is for the prod server's blocked IP; this
            // machine reaches many of those sites directly, which is faster and dodges relay rate limiting.
            var noProxy = Environment.GetEnvironmentVariable("BACKFILL_NO_PROXY") == "1";

            foreach (var source in sourcesRepository.All().ToList())
            {
                if (!targets.Any(t => source.TypeName.Contains(t)))
                {
                    continue;
                }

                var provider = ReflectionHelpers.GetInstance<BaseSource>(source.TypeName);
                provider.DisableProxy = noProxy;
                Console.WriteLine($"=== {source.TypeName} (id {source.Id}) backfill start (stopExisting={stopExisting}, max={maxPerSource}, images={downloadImages}, noProxy={noProxy}, updateExisting={updateExisting}) ===");
                int inserted = 0, skipped = 0, updated = 0, errors = 0, consecutiveExisting = 0;
                try
                {
                    foreach (var remoteNews in provider.GetAllPublications())
                    {
                        int? newsId;
                        try
                        {
                            newsId = await newsService.AddAsync(remoteNews, source.Id);
                        }
                        catch (Exception e)
                        {
                            errors++;
                            Console.WriteLine($"  ADD ERROR ({remoteNews?.OriginalUrl}): {e.Message}");
                            continue;
                        }

                        if (newsId.HasValue)
                        {
                            inserted++;
                            consecutiveExisting = 0;
                            if (downloadImages && !string.IsNullOrWhiteSpace(remoteNews.ImageUrl))
                            {
                                try
                                {
                                    await newsService.SaveImageAsync(
                                        remoteNews.ImageUrl,
                                        newsId.Value,
                                        provider.UseProxy && !noProxy,
                                        provider.CheckCertificateRevocation);
                                }
                                catch (Exception e)
                                {
                                    Console.WriteLine($"  IMAGE ERROR (#{newsId}): {e.Message}");
                                }
                            }

                            if (inserted % 25 == 0 || inserted <= 3)
                            {
                                var t = remoteNews.Title ?? string.Empty;
                                Console.WriteLine($"  +{inserted} [{remoteNews.PostDate:yyyy-MM-dd}] {t.Substring(0, Math.Min(60, t.Length))}");
                            }

                            if (inserted >= maxPerSource)
                            {
                                Console.WriteLine($"  reached BACKFILL_MAX_PER_SOURCE ({maxPerSource}) -> stop.");
                                break;
                            }
                        }
                        else
                        {
                            skipped++;
                            consecutiveExisting++;
                            if (updateExisting)
                            {
                                try
                                {
                                    var remoteId = remoteNews.RemoteId?.Trim();
                                    var existing = newsRepository.AllWithDeleted()
                                        .Where(x => x.SourceId == source.Id && x.RemoteId == remoteId)
                                        .Select(x => new { x.Id, x.Title, x.Content, x.ImageUrl })
                                        .FirstOrDefault();
                                    if (existing != null && (existing.Title != remoteNews.Title?.Trim()
                                                             || existing.Content != remoteNews.Content?.Trim()
                                                             || existing.ImageUrl != remoteNews.ImageUrl?.Trim()))
                                    {
                                        await newsService.UpdateAsync(existing.Id, remoteNews);
                                        updated++;
                                        Console.WriteLine($"  ~#{existing.Id} {existing.Title} => {remoteNews.Title}");
                                        if (downloadImages && existing.ImageUrl != remoteNews.ImageUrl?.Trim()
                                                           && !string.IsNullOrWhiteSpace(remoteNews.ImageUrl))
                                        {
                                            await newsService.SaveImageAsync(
                                                remoteNews.ImageUrl,
                                                existing.Id,
                                                provider.UseProxy && !noProxy,
                                                provider.CheckCertificateRevocation);
                                        }
                                    }
                                }
                                catch (Exception e)
                                {
                                    errors++;
                                    Console.WriteLine($"  UPDATE ERROR ({remoteNews?.OriginalUrl}): {e.Message}");
                                }
                            }

                            if (stopExisting > 0 && consecutiveExisting >= stopExisting)
                            {
                                Console.WriteLine($"  reached {stopExisting} consecutive existing items -> caught up, stop.");
                                break;
                            }
                        }

                        if (delayMs > 0)
                        {
                            await Task.Delay(delayMs);
                        }
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine($"  GETALL ERROR: {e.Message}");
                }

                Console.WriteLine($"=== {source.TypeName}: inserted={inserted}, skipped(existing)={skipped}, updated={updated}, errors={errors} ===");
            }
        }
    }
}
