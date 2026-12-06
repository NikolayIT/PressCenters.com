namespace PressCenters.Services.Sources.Tests.BgInstitutions
{
    using System;
    using System.Linq;

    using PressCenters.Services.Sources.BgInstitutions;

    using Xunit;

    public class BulnaoGovernmentBgSourceTests
    {
        [Theory]
        [InlineData("https://www.bulnao.government.bg/bg/novini/pressyobshteniq/nad-2100-odita-e-izvrshila-smetnata-palata-za-perioda-2020-2025-g/", "nad-2100-odita-e-izvrshila-smetnata-palata-za-perioda-2020-2025-g")]
        public void ExtractIdFromUrlShouldWorkCorrectly(string url, string id)
        {
            var provider = new BulnaoGovernmentBgSource();
            var result = provider.ExtractIdFromUrl(url);
            Assert.Equal(id, result);
        }

        [Fact]
        public void ParseRemoteNewsShouldWorkCorrectly()
        {
            const string NewsUrl = "https://www.bulnao.government.bg/bg/novini/pressyobshteniq/nad-2100-odita-e-izvrshila-smetnata-palata-za-perioda-2020-2025-g/";
            var provider = new BulnaoGovernmentBgSource();
            var news = provider.GetPublication(NewsUrl);
            Assert.Equal(NewsUrl, news.OriginalUrl);
            Assert.Equal("Над 2100 одита е извършила Сметната палата за периода 2020-2025 г.", news.Title);
            Assert.Contains("Близо 1800 от тях са финансови одити", news.Content);
            Assert.DoesNotContain("Сподели в:", news.Content);
            Assert.DoesNotContain("18.11.2026", news.Content);
            Assert.Equal(new DateTime(2026, 11, 18), news.PostDate);
            Assert.Equal("https://www.bulnao.government.bg/media/original_images/1_GjIH5gV.jpg", news.ImageUrl);
            Assert.Equal("nad-2100-odita-e-izvrshila-smetnata-palata-za-perioda-2020-2025-g", news.RemoteId);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new BulnaoGovernmentBgSource();
            var result = provider.GetLatestPublications();
            Assert.Equal(5, result.Count());
        }

        [Fact]
        public void GetAllNewsShouldReadTheListing()
        {
            var provider = new BulnaoGovernmentBgSource();
            var result = provider.GetAllPublications().Take(3).ToList();
            Assert.Equal(3, result.Count);
            Assert.All(result, x => Assert.Contains("/bg/novini/pressyobshteniq/", x.OriginalUrl));
        }
    }
}
