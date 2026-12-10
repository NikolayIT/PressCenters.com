namespace PressCenters.Services.Data.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;

    using Lucene.Net.Documents;
    using Lucene.Net.Index;
    using Lucene.Net.Store;

    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.Logging.Abstractions;

    using PressCenters.Data;
    using PressCenters.Data.Models;
    using PressCenters.Data.Repositories;
    using PressCenters.Services.Data.Search;

    using Xunit;

    public sealed class NewsSearchIndexTests : IDisposable
    {
        private readonly string indexPath =
            Path.Combine(Path.GetTempPath(), "PressCenters.NewsSearchIndexTests", Guid.NewGuid().ToString("N"));

        private readonly ApplicationDbContext dbContext = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        private readonly EfDeletableEntityRepository<News> newsRepository;

        private readonly List<NewsSearchIndex> indexes = new List<NewsSearchIndex>();

        public NewsSearchIndexTests()
        {
            this.newsRepository = new EfDeletableEntityRepository<News>(this.dbContext);
        }

        [Fact]
        public void SearchShouldBeUnavailableUntilTheIndexIsBuilt()
        {
            var index = this.CreateIndex();

            var result = index.Search("министър", 0, 10);

            Assert.False(result.IsAvailable);
            Assert.Empty(result.Ids);
        }

        [Fact]
        public void AFolderThatCannotBeCreatedShouldLeaveTheSearchUnavailableNotThrow()
        {
            // A file where the folder should be: CreateDirectory fails as it does without the right to write there.
            System.IO.Directory.CreateDirectory(this.indexPath);
            var file = Path.Combine(this.indexPath, "file");
            File.WriteAllText(file, string.Empty);
            this.AddNews("Министър", "<p>Текст</p>", new DateTime(2026, 1, 1));

            var index = new NewsSearchIndex(
                new NewsSearchOptions { IndexPath = Path.Combine(file, "lucene") },
                NullLogger<NewsSearchIndex>.Instance);
            this.indexes.Add(index);

            Assert.False(index.Search("министър", 0, 10).IsAvailable);
            Assert.Null(index.Contains(1));
            Assert.ThrowsAny<IOException>(() => index.Sync(this.newsRepository));
            var status = index.GetStatus();
            Assert.Null(status.DocumentsCount);
            Assert.NotNull(status.LastError);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("и на за")]
        [InlineData("\"\" - ,")]
        public void SearchShouldReturnNullWhenThereIsNothingToSearchFor(string search)
        {
            this.AddNews("Министър", "<p>Текст</p>", new DateTime(2026, 1, 1));
            var index = this.CreateSyncedIndex();

            Assert.Null(index.Search(search, 0, 10));
        }

        [Fact]
        public void SearchShouldFindTheOtherFormsOfAWordInTheTitleOrTheText()
        {
            var drones = this.AddNews("Нови дронове за армията", "<p>Доставка</p>", new DateTime(2026, 1, 1));
            var drone = this.AddNews("Учение", "<p>Един <b>дрон</b> падна.</p>", new DateTime(2026, 1, 2));
            this.AddNews("Учение", "<p>Нищо общо.</p>", new DateTime(2026, 1, 3));
            var index = this.CreateSyncedIndex();

            var result = index.Search("Дрона", 0, 10);

            Assert.Equal(new[] { drone, drones }, result.Ids);
            Assert.Equal(2, result.TotalCount);
        }

        [Fact]
        public void SearchShouldFindTheFormsTheStemmerGivesAnotherStem()
        {
            var singular = this.AddNews("Защита на конкуренцията", "<p>Текст</p>", new DateTime(2026, 1, 1));
            var plural = this.AddNews("Решение", "<p>Пазари без конкуренции.</p>", new DateTime(2026, 1, 2));
            var articled = this.AddNews("Решение", "<p>Нелоялна конкуренция.</p>", new DateTime(2026, 1, 3));
            this.AddNews("Решение", "<p>Конкурентен пазар.</p>", new DateTime(2026, 1, 4));
            var index = this.CreateSyncedIndex();

            Assert.Equal(new[] { articled, plural, singular }, index.Search("конкуренция", 0, 10).Ids);
            Assert.Equal(new[] { articled, plural, singular }, index.Search("конкуренцията", 0, 10).Ids);
        }

        [Fact]
        public void SearchShouldFindANumberWrittenTogetherWithLettersOrInADate()
        {
            var budget = this.AddNews("Бюджет", "<p>Проектобюджетът за 2026г. е приет.</p>", new DateTime(2026, 1, 1));
            var date = this.AddNews("Заседание", "<p>Заседанието е на 01.02.2026 от 10 ч.</p>", new DateTime(2026, 1, 2));
            this.AddNews("Бюджет", "<p>Бюджетът за 2025 г., проект 20261.</p>", new DateTime(2026, 1, 3));
            var index = this.CreateSyncedIndex();

            Assert.Equal(new[] { date, budget }, index.Search("2026", 0, 10).Ids);

            // "г" (година) is a Bulgarian stop word, so "2026г" is the year 2026 however it is written.
            Assert.Equal(new[] { date, budget }, index.Search("2026г", 0, 10).Ids);
        }

        [Fact]
        public void SearchShouldNotGlueTheWordsOfAdjacentElements()
        {
            var news = this.AddNews("Таблица", "<table><tr><td>София</td><td>Пловдив</td></tr></table>", new DateTime(2026, 1, 1));
            var index = this.CreateSyncedIndex();

            Assert.Equal(new[] { news }, index.Search("пловдив", 0, 10).Ids);
        }

        [Fact]
        public void SearchShouldRequireEveryWordAndSupportPhrasesAndExclusions()
        {
            var phrase = this.AddNews("Пътна безопасност", "<p>Кампания.</p>", new DateTime(2026, 1, 1));
            var apart = this.AddNews("Безопасност", "<p>Ремонт на пътна отсечка.</p>", new DateTime(2026, 1, 2));
            var road = this.AddNews("Ремонт", "<p>Пътна отсечка.</p>", new DateTime(2026, 1, 3));
            var index = this.CreateSyncedIndex();

            Assert.Equal(new[] { apart, phrase }, index.Search("пътна безопасност", 0, 10).Ids);
            Assert.Equal(new[] { phrase }, index.Search("„пътна безопасност“", 0, 10).Ids);
            Assert.Equal(new[] { road }, index.Search("пътна -безопасност", 0, 10).Ids);
            Assert.Equal(new[] { road }, index.Search("-безопасност", 0, 10).Ids);
        }

        [Fact]
        public void SearchShouldPageTheNewestFirst()
        {
            var ids = Enumerable.Range(1, 25)
                .Select(x => this.AddNews($"Министър {x}", "<p>Текст</p>", new DateTime(2026, 1, 1).AddDays(x)))
                .ToList();
            var index = this.CreateSyncedIndex();

            var page = index.Search("министър", 10, 10);
            var pastTheLast = index.Search("министър", 1000, 10);

            Assert.Equal(25, page.TotalCount);
            Assert.Equal(Enumerable.Range(6, 10).Reverse().Select(x => ids[x - 1]), page.Ids);
            Assert.Equal(25, pastTheLast.TotalCount);
            Assert.Empty(pastTheLast.Ids);
        }

        [Fact]
        public void SyncShouldTakeTheAddedChangedAndDeletedNews()
        {
            var changed = this.AddNews("Стар заглавие", "<p>Текст</p>", new DateTime(2026, 1, 1));
            var deleted = this.AddNews("Изтрита новина", "<p>Текст</p>", new DateTime(2026, 1, 2));
            var index = this.CreateSyncedIndex();

            var added = this.AddNews("Добавена новина", "<p>Текст</p>", new DateTime(2026, 1, 3));
            this.dbContext.News.Find(changed).Title = "Ново заглавие";
            this.newsRepository.Delete(this.dbContext.News.Find(deleted));
            this.dbContext.SaveChanges();
            index.Sync(this.newsRepository);

            Assert.Equal(new[] { added }, index.Search("добавена", 0, 10).Ids);
            Assert.Equal(new[] { changed }, index.Search("ново заглавие", 0, 10).Ids);
            Assert.Empty(index.Search("стар", 0, 10).Ids);
            Assert.Empty(index.Search("изтрита", 0, 10).Ids);
            Assert.Equal(2, index.GetStatus().DocumentsCount);
        }

        [Fact]
        public void SyncShouldReconcileWhatItCannotSee()
        {
            this.AddNews("Първа", "<p>Текст</p>", new DateTime(2026, 1, 1));
            var hardDeleted = this.AddNews("Изтрита", "<p>Текст</p>", new DateTime(2026, 1, 2));
            this.AddNews("Последна", "<p>Текст</p>", new DateTime(2026, 1, 3));
            var index = this.CreateSyncedIndex(new NewsSearchOptions { ReconcileInterval = TimeSpan.Zero });

            // A news with a higher id is taken first; then one is inserted below it without a ModifiedOn (no CreatedOn is
            // given), as plain SQL or a slower concurrent insert could, and another one is hard-deleted.
            this.dbContext.News.Add(new News { Id = 1000, Title = "Хиляда" });
            this.dbContext.SaveChanges();
            index.Sync(this.newsRepository);
            var missed = this.dbContext.News.Add(new News { Id = 500, Title = "Петстотин" }).Entity;
            this.dbContext.News.Remove(this.dbContext.News.Find(hardDeleted));
            this.dbContext.SaveChanges();
            Assert.Null(missed.ModifiedOn);
            index.Sync(this.newsRepository);

            Assert.Empty(index.Search("изтрита", 0, 10).Ids);
            Assert.Equal(new[] { 500 }, index.Search("петстотин", 0, 10).Ids);
            Assert.Equal(4, index.GetStatus().DocumentsCount);
        }

        [Fact]
        public void AModifiedOnFromAClockAheadShouldNotHideTheNextChanges()
        {
            var news = this.AddNews("Стара версия", "<p>Текст</p>", new DateTime(2026, 1, 1));
            var index = this.CreateSyncedIndex();

            // A Sandbox run on a machine whose clock is 10 minutes ahead (no CreatedOn: the DbContext keeps ModifiedOn).
            this.dbContext.News.Add(new News { Id = 1000, Title = "От бързащ часовник", ModifiedOn = DateTime.UtcNow.AddMinutes(10) });
            this.dbContext.SaveChanges();
            index.Sync(this.newsRepository);
            Assert.True(index.GetStatus().LastModifiedOn <= DateTime.UtcNow);

            this.dbContext.News.Find(news).Title = "Нова версия";
            this.dbContext.SaveChanges();
            index.Sync(this.newsRepository);

            Assert.Equal(new[] { news }, index.Search("нова версия", 0, 10).Ids);
            Assert.Equal(new[] { 1000 }, index.Search("бързащ часовник", 0, 10).Ids);
        }

        [Fact]
        public void ReconcileShouldReindexANewsWhoseChangeTheSyncMissed()
        {
            // Changed an hour ago (no CreatedOn: the DbContext keeps ModifiedOn), before the regular sync's overlap; another
            // news makes the newest ModifiedOn taken recent.
            var news = this.dbContext.News.Add(new News { Title = "Истинско заглавие", ModifiedOn = DateTime.UtcNow.AddHours(-1) }).Entity;
            this.dbContext.SaveChanges();
            this.AddNews("Друга новина", "<p>Текст</p>", new DateTime(2026, 1, 2));
            this.CreateSyncedIndex().Dispose();

            // The index has an outdated version of the news (as if a change had been missed), with the same sync state.
            using (var directory = FSDirectory.Open(new DirectoryInfo(this.indexPath), new NativeFSLockFactory()))
            using (var writer = new IndexWriter(directory, new IndexWriterConfig(NewsSearchAnalyzer.Version, new NewsSearchAnalyzer())))
            {
                var commitData = new Dictionary<string, string>(writer.CommitData);
                var outdated = NewsSearchDocument.Create(
                    new NewsSearchItem { Id = news.Id, Title = "Остаряло заглавие", CreatedOn = news.CreatedOn, ModifiedOn = new DateTime(2020, 1, 1) });
                writer.UpdateDocument(NewsSearchDocument.IdTerm(news.Id), outdated);
                writer.SetCommitData(commitData);
                writer.Commit();
            }

            var index = this.CreateIndex(new NewsSearchOptions { ReconcileInterval = TimeSpan.Zero });
            Assert.Equal(new[] { news.Id }, index.Search("остаряло", 0, 10).Ids);
            index.Sync(this.newsRepository);

            Assert.Empty(index.Search("остаряло", 0, 10).Ids);
            Assert.Equal(new[] { news.Id }, index.Search("истинско заглавие", 0, 10).Ids);
            Assert.Null(index.GetStatus().LastRebuildUtc);
        }

        [Fact]
        public void SyncShouldSkipWhileAnotherProcessWritesTheIndex()
        {
            var first = this.AddNews("Първа новина", "<p>Текст</p>", new DateTime(2026, 1, 1));
            var index = this.CreateSyncedIndex();
            var second = this.AddNews("Втора новина", "<p>Текст</p>", new DateTime(2026, 1, 2));

            using (var directory = FSDirectory.Open(new DirectoryInfo(this.indexPath), new NativeFSLockFactory()))
            using (new IndexWriter(directory, new IndexWriterConfig(NewsSearchAnalyzer.Version, new NewsSearchAnalyzer())))
            {
                index.Sync(this.newsRepository);

                Assert.True(index.GetStatus().IsLockedByAnotherProcess);
                Assert.Equal(new[] { first }, index.Search("новина", 0, 10).Ids);
            }

            index.Sync(this.newsRepository);

            Assert.False(index.GetStatus().IsLockedByAnotherProcess);
            Assert.Equal(new[] { second, first }, index.Search("новина", 0, 10).Ids);
        }

        [Fact]
        public void AnInterruptedRebuildShouldKeepTheCurrentIndex()
        {
            var news = this.AddNews("Министър", "<p>Текст</p>", new DateTime(2026, 1, 1));
            var index = this.CreateSyncedIndex();
            index.RequestRebuild();

            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            Assert.ThrowsAny<OperationCanceledException>(() => index.Sync(this.newsRepository, cancelled.Token));

            Assert.Equal(new[] { news }, index.Search("министър", 0, 10).Ids);
            Assert.True(index.GetStatus().IsRebuildRequested);
            Assert.Equal(new[] { news }, this.CreateIndex().Search("министър", 0, 10).Ids);
        }

        [Fact]
        public void AnIndexOfAnotherVersionShouldBeBuiltAgain()
        {
            var news = this.AddNews("Министър", "<p>Текст</p>", new DateTime(2026, 1, 1));
            System.IO.Directory.CreateDirectory(this.indexPath);
            using (var directory = FSDirectory.Open(new DirectoryInfo(this.indexPath), new NativeFSLockFactory()))
            using (var writer = new IndexWriter(directory, new IndexWriterConfig(NewsSearchAnalyzer.Version, new NewsSearchAnalyzer())))
            {
                writer.AddDocument(new Document
                {
                    new StringField(NewsSearchDocument.IdField, "999", Field.Store.YES),
                    new TextField(NewsSearchDocument.TitleField, "министър", Field.Store.NO),
                });
                writer.SetCommitData(new Dictionary<string, string> { ["version"] = "0" });
                writer.Commit();
            }

            var index = this.CreateSyncedIndex();

            Assert.Equal(new[] { news }, index.Search("министър", 0, 10).Ids);
            Assert.NotNull(index.GetStatus().LastRebuildUtc);
        }

        [Fact]
        public void ANewIndexInstanceShouldContinueFromTheCommittedState()
        {
            var first = this.AddNews("Първа новина", "<p>Текст</p>", new DateTime(2026, 1, 1));
            this.CreateSyncedIndex();
            var second = this.AddNews("Втора новина", "<p>Текст</p>", new DateTime(2026, 1, 2));

            var restarted = this.CreateIndex();
            restarted.Sync(this.newsRepository);

            Assert.Equal(new[] { second, first }, restarted.Search("новина", 0, 10).Ids);
            Assert.Null(restarted.GetStatus().LastRebuildUtc);
        }

        [Fact]
        public void ExplainAnalyzeAndContainsShouldDescribeTheIndex()
        {
            var news = this.AddNews("Министерството на културата", "<p>Текст</p>", new DateTime(2026, 1, 1));
            var index = this.CreateIndex();
            Assert.Null(index.Contains(news));

            index.Sync(this.newsRepository);
            var explanation = index.Explain("министерство -спорт", 10);

            Assert.Equal("+(title:министерств* content:министерств*) -(title:спорт* content:спорт*)", explanation.Query);
            Assert.Equal(new[] { news }, explanation.Result.Ids);
            Assert.Null(index.Explain("и на", 10));
            Assert.Equal(new[] { "министерств", "култур" }, index.Analyze("Министерството на културата"));
            Assert.Empty(index.Analyze(null));
            Assert.True(index.Contains(news));
            Assert.False(index.Contains(news + 1));
        }

        [Fact]
        public void GetStatusShouldShowTheCommittedState()
        {
            var first = this.AddNews("Първа", "<p>Текст</p>", new DateTime(2026, 1, 1));
            var second = this.AddNews("Втора", "<p>Текст</p>", new DateTime(2026, 1, 2));
            var index = this.CreateSyncedIndex();
            this.dbContext.News.Find(first).Title = "Първа променена";
            this.dbContext.SaveChanges();
            index.Sync(this.newsRepository);

            var status = index.GetStatus();

            Assert.Equal(2, status.DocumentsCount);
            Assert.Equal(status.SchemaVersion, status.IndexSchemaVersion);
            Assert.Equal(second, status.LastId);
            Assert.Equal(this.dbContext.News.Max(x => x.ModifiedOn), status.LastModifiedOn);
            Assert.True(status.SegmentsCount >= 1);
            Assert.True(status.SizeInBytes > 0);
            Assert.NotNull(status.LastSyncUtc);
            Assert.Null(status.LastError);
        }

        [Theory]
        [InlineData("Бюджет 2026г.", "Бюджет 2026 г ")]
        [InlineData("01.02.2026, COVID-19", "01 02 2026 COVID 19")]
        [InlineData("ѝ, „в кавички“", "ѝ в кавички ")]
        public void NormalizeShouldSplitTheLettersFromTheDigitsAndDropPunctuation(string text, string expected)
        {
            Assert.Equal(expected, NewsSearchAnalyzer.Normalize(text));
        }

        public void Dispose()
        {
            foreach (var index in this.indexes)
            {
                index.Dispose();
            }

            this.newsRepository.Dispose();
            this.dbContext.Dispose();
            if (System.IO.Directory.Exists(this.indexPath))
            {
                System.IO.Directory.Delete(this.indexPath, true);
            }
        }

        private int AddNews(string title, string content, DateTime createdOn)
        {
            var news = new News { Title = title, Content = content, CreatedOn = createdOn };
            this.dbContext.News.Add(news);
            this.dbContext.SaveChanges();
            return news.Id;
        }

        private NewsSearchIndex CreateIndex(NewsSearchOptions options = null)
        {
            options ??= new NewsSearchOptions();
            options.IndexPath = this.indexPath;
            var index = new NewsSearchIndex(options, NullLogger<NewsSearchIndex>.Instance);
            this.indexes.Add(index);
            return index;
        }

        private NewsSearchIndex CreateSyncedIndex(NewsSearchOptions options = null)
        {
            var index = this.CreateIndex(options);
            index.Sync(this.newsRepository);
            return index;
        }
    }
}
