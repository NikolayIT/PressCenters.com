namespace PressCenters.Services.Data.Search
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Extensions.Logging;

    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;

    /// <summary>
    /// Keeps <see cref="NewsSearchIndex"/> up to date in the web application: builds it when there is none, then every
    /// <see cref="NewsSearchOptions.SyncInterval"/> (or at once when a rebuild is requested) takes what changed. It sees
    /// every change to the News table, including those of the Sandbox runs that write to the production database.
    /// </summary>
    public class NewsSearchIndexWorker : BackgroundService
    {
        private readonly NewsSearchIndex index;

        private readonly NewsSearchOptions options;

        private readonly IServiceScopeFactory scopeFactory;

        private readonly IHostApplicationLifetime lifetime;

        private readonly ILogger<NewsSearchIndexWorker> logger;

        public NewsSearchIndexWorker(
            NewsSearchIndex index,
            NewsSearchOptions options,
            IServiceScopeFactory scopeFactory,
            IHostApplicationLifetime lifetime,
            ILogger<NewsSearchIndexWorker> logger)
        {
            this.index = index;
            this.options = options;
            this.scopeFactory = scopeFactory;
            this.lifetime = lifetime;
            this.logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Hosted services start before Startup.Configure, which migrates the database: wait for the application.
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using (this.lifetime.ApplicationStarted.Register(() => started.TrySetResult()))
            using (stoppingToken.Register(() => started.TrySetCanceled(stoppingToken)))
            {
                try
                {
                    await started.Task;
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = this.scopeFactory.CreateScope();
                    var newsRepository = scope.ServiceProvider.GetRequiredService<IDeletableEntityRepository<News>>();
                    await Task.Run(() => this.index.Sync(newsRepository, stoppingToken), stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    this.logger.LogError(ex, "Updating the news search index failed.");
                }

                try
                {
                    await this.index.WaitForNextSyncAsync(this.options.SyncInterval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }
}
