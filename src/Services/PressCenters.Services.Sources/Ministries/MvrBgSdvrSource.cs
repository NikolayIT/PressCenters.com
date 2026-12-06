namespace PressCenters.Services.Sources.Ministries
{
    /// <summary>
    /// Столична дирекция на вътрешните работи. Its news are on mvr.bg, but not in the ministry's own news lists.
    /// </summary>
    public class MvrBgSdvrSource : MvrBgBaseSource
    {
        public override string NewsListUrl { get; } = "sdvr/информационен-център/пресцентър/новини";

        public override int NewsListPagesCount { get; } = 300;
    }
}
