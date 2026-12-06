namespace PressCenters.Services.Sources.Ministries
{
    // Retired: nothing has been added to the section since 2024-12-28 (see SourcesSeeder.RetiredTypeNames).
    public class MeGovernmentBgHotNewsSource : MeGovernmentBgBaseSource
    {
        protected override string NewsListUrl => "bg/hot-news.html";

        protected override int NewsListPagesCount => 18;
    }
}
