namespace PressCenters.Services.Data.Search
{
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;

    public static class NewsSearchServiceCollectionExtensions
    {
        /// <summary>
        /// Registers the Lucene index of the news (<see cref="INewsSearchIndex"/>), configured by the "NewsSearch"
        /// section, and <see cref="NewsSearchIndexWorker"/>, which builds it and keeps it up to date.
        /// </summary>
        public static IServiceCollection AddNewsSearch(this IServiceCollection services, IConfiguration configuration)
        {
            var options = configuration.GetSection(NewsSearchOptions.SectionName).Get<NewsSearchOptions>()
                ?? new NewsSearchOptions();
            services.AddSingleton(options);
            services.AddSingleton<NewsSearchIndex>();
            services.AddSingleton<INewsSearchIndex>(x => x.GetRequiredService<NewsSearchIndex>());
            services.AddHostedService<NewsSearchIndexWorker>();
            return services;
        }
    }
}
