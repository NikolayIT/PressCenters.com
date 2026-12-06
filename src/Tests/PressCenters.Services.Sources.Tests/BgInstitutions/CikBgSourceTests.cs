namespace PressCenters.Services.Sources.Tests.BgInstitutions
{
    using System;
    using System.Linq;

    using AngleSharp.Html.Parser;

    using PressCenters.Services.Sources.BgInstitutions;

    using Xunit;

    public class CikBgSourceTests
    {
        // The markup of https://www.cik.bg/bg/messages (shortened): each release is shown whole, with no page of its own.
        private const string MessagesPage = @"<html><body><ul class=""breadcrumb""></ul>
<article id=""message-336871"" class=""message-block""><div class=""message-title-block""><div class=""data""><time datetime=""2026-11-19"">19.11.2026</time></div><h4 class=""message-title"">Съобщение</h4></div><div class=""message-text""><p style=""text-align: center;""><strong>ЦИК участва в представянето на доклада на СЕМ</strong></p>
<p style=""text-align: justify;""><strong>&nbsp;</strong></p>
<p style=""text-align: justify;"">Централната избирателна комисия участва в представянето на доклада на Съвета за електронни медии.</p></div></article>
<article id=""message-335151"" class=""message-block""><div class=""message-title-block""><div class=""data""><time datetime=""2026-10-26"">26.10.2026</time></div><h4 class=""message-title"">Съобщение</h4></div><div class=""message-text""><p><strong>ДО<br>ВСИЧКИ РАЙОННИ<br />ИЗБИРАТЕЛНИ КОМИСИИ</strong></p><p>В Централната избирателна комисия са постъпили сигнали.</p></div></article>
<article id=""message-334321"" class=""message-block""><div class=""message-title-block""><div class=""data""><time datetime=""2026-10-23"">23.10.2026</time></div><h4 class=""message-title"">Съобщение</h4></div><div class=""message-text""><p style=""text-align: center;""><strong>ДО</strong></p><p style=""text-align: center;""><b>Всички РИК, СИК, областни управители и кметове на общини</b></p><p>Текст на съобщението.</p></div></article>
<article id=""message-335241"" class=""message-block""><div class=""message-title-block""><div class=""data""><time datetime=""2026-10-28"">28.10.2026</time></div><h4 class=""message-title"">Съобщение</h4></div><div class=""message-text""><p>Централната избирателна комисия информира, че на 28 октомври 2026 г. (сряда) от 10.30 часа ще се проведе жребий. Жребият е публичен.</p></div></article>
<article id=""message-329161"" class=""message-block""><div class=""message-title-block""><div class=""data""><time datetime=""2026-10-02"">02.10.2026</time></div><h4 class=""message-title"">Съобщение</h4></div><div class=""message-text""><p>ЦИК на основание чл. 57 от Изборния кодекс насрочва консултации. Следващо изречение.</p></div></article>
<article id=""message-301101"" class=""message-block""><div class=""message-title-block""><div class=""data""><time datetime=""2012-07-17"">17.07.2012</time></div><h4 class=""message-title"">Съобщение</h4></div><div class=""message-text""><p style=""text-align: center;""><strong>С Ъ О Б Щ Е Н И Е</strong></p><p>Централната избирателна комисия напомня, че срокът за регистрация изтича днес. Още текст.</p></div></article>
<article id=""message-301102"" class=""message-block""><div class=""message-title-block""><div class=""data""><time datetime=""2012-07-16"">16.07.2012</time></div><h4 class=""message-title"">Съобщение</h4></div><div class=""message-text""><p>ВАЖНО!</p><p>Изборните книжа се получават от общинската администрация. Друго изречение.</p></div></article>
<article class=""message-block""><div class=""message-title-block""><div class=""data""><time datetime=""2026-10-01"">01.10.2026</time></div></div><div class=""message-text""><p>Без идентификатор.</p></div></article>
</body></html>";

        [Fact]
        public void ParseMessagesShouldReadTheReleasesFromTheList()
        {
            var provider = new CikBgSource();
            var news = provider.ParseMessages(new HtmlParser().ParseDocument(MessagesPage));

            Assert.Equal(new[] { "336871", "335151", "334321", "335241", "329161", "301101", "301102" }, news.Select(x => x.RemoteId));
            Assert.All(news, x => Assert.Equal($"https://www.cik.bg/bg/messages#message-{x.RemoteId}", x.OriginalUrl));
            Assert.Equal(new DateTime(2026, 11, 19), news[0].PostDate);

            // A bold heading is the title, and is not repeated in the content.
            Assert.Equal("ЦИК участва в представянето на доклада на СЕМ", news[0].Title);
            Assert.DoesNotContain("ЦИК участва в представянето", news[0].Content);
            Assert.Contains("Централната избирателна комисия участва в представянето на доклада", news[0].Content);

            // Its lines are kept apart, also when they are separate bold paragraphs.
            Assert.Equal("ДО ВСИЧКИ РАЙОННИ ИЗБИРАТЕЛНИ КОМИСИИ", news[1].Title);
            Assert.Equal("ДО Всички РИК, СИК, областни управители и кметове на общини", news[2].Title);
            Assert.DoesNotContain("областни управители", news[2].Content);

            // Otherwise the title is the first sentence, not cut at an abbreviation.
            Assert.Equal("Централната избирателна комисия информира, че на 28 октомври 2026 г. (сряда) от 10.30 часа ще се проведе жребий.", news[3].Title);
            Assert.Equal("ЦИК на основание чл. 57 от Изборния кодекс насрочва консултации.", news[4].Title);
            Assert.Contains("Жребият е публичен.", news[3].Content);

            // A short opening line, bold or not, is not the title: the first sentence after it is, and the line stays.
            Assert.Equal("Централната избирателна комисия напомня, че срокът за регистрация изтича днес.", news[5].Title);
            Assert.Contains("С Ъ О Б Щ Е Н И Е", news[5].Content);
            Assert.Equal("Изборните книжа се получават от общинската администрация.", news[6].Title);
            Assert.Contains("ВАЖНО!", news[6].Content);
        }

        [Fact]
        public void GetNewsShouldReturnResults()
        {
            var provider = new CikBgSource();
            var result = provider.GetLatestPublications().ToList();
            Assert.True(result.Count >= 10);
            Assert.All(result, x => Assert.Matches(@"^\d+$", x.RemoteId));
            Assert.All(result, x => Assert.False(string.IsNullOrWhiteSpace(x.Title)));
            Assert.All(result, x => Assert.False(string.IsNullOrWhiteSpace(x.Content)));
        }

        [Fact]
        public void GetAllNewsShouldReadTheSecondPage()
        {
            var provider = new CikBgSource();
            var result = provider.GetAllPublications().Take(25).ToList();
            Assert.Equal(25, result.Count);
            Assert.Equal(25, result.Select(x => x.RemoteId).Distinct().Count());
        }
    }
}
