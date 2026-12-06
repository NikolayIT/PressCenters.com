namespace PressCenters.Services.Sources.Ministries
{
    // Retired: the section is gone since the site's 2026 redesign (see SourcesSeeder.RetiredTypeNames).
    public class MhGovernmentBgMinisterskiSuvetSource : MhGovernmentBgBaseSource
    {
        protected override string NewsListUrl => "bg/novini/ministerski-savet/";

        protected override int NewsListPagesCount => 50;
    }
}
