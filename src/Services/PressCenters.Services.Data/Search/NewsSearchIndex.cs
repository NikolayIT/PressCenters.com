namespace PressCenters.Services.Data.Search
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Lucene.Net.Index;
    using Lucene.Net.Search;
    using Lucene.Net.Store;

    using Microsoft.Extensions.Logging;

    using PressCenters.Data.Common.Repositories;
    using PressCenters.Data.Models;

    /// <summary>
    /// The Lucene.NET index of the title and the text of the news, behind the search. The database stays the source of
    /// truth: <see cref="Sync"/> builds the index from it when there is none and then takes what changed, so the index
    /// folder can be deleted at any time (it is built again in a few minutes).
    /// <para>
    /// A writer is opened for each sync only, never kept: while an IIS application pool recycles, the old and the new
    /// worker process both run this, and the one that does not get write.lock skips that sync and picks up the other's
    /// commits. What has been synced (the newest id and ModifiedOn) is kept in the commit data of the index itself.
    /// </para>
    /// </summary>
    public sealed class NewsSearchIndex : INewsSearchIndex, IDisposable
    {
        // Bump when the analyzer or the fields change: an index made by another version is built again.
        internal const string SchemaVersion = "2";

        private const string VersionKey = "version";

        private const string LastIdKey = "lastId";

        private const string LastModifiedOnKey = "lastModifiedOn";

        private const int BatchSize = 1000;

        // ModifiedOn is the clock of the process that saves the news (the site, or a Sandbox run on another machine), set
        // before its transaction commits, so a change can show up with a ModifiedOn a little older than one already taken.
        // Each sync takes the changes again from that far before the newest one taken.
        private static readonly TimeSpan ModifiedOnOverlap = TimeSpan.FromMinutes(2);

        private static readonly Sort NewestFirst = new Sort(
            new SortField(NewsSearchDocument.CreatedOnField, SortFieldType.INT64, true),
            new SortField(NewsSearchDocument.SortIdField, SortFieldType.INT64, true));

        private readonly NewsSearchOptions options;

        private readonly ILogger<NewsSearchIndex> logger;

        private readonly string indexPath;

        private readonly NewsSearchAnalyzer analyzer = new NewsSearchAnalyzer();

        private readonly object syncLock = new object();

        private readonly object searcherLock = new object();

        private readonly SemaphoreSlim syncRequested = new SemaphoreSlim(0, 1);

        // Null while the folder cannot be created or opened (see OpenDirectory).
        private volatile FSDirectory directory;

        private SearcherManager searcherManager;

        private DateTime? lastReconcileUtc;

        private volatile bool rebuildRequested;

        private volatile bool isRebuilding;

        private volatile bool isLockedByAnotherProcess;

        private volatile SyncInfo syncInfo = new SyncInfo(null, null, null, null);

        private int rebuildProcessed;

        private int rebuildTotal;

        private bool disposed;

        public NewsSearchIndex(NewsSearchOptions options, ILogger<NewsSearchIndex> logger)
        {
            this.options = options ?? throw new ArgumentNullException(nameof(options));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
            this.indexPath = options.GetFullIndexPath();
            this.OpenDirectory();
        }

        public NewsSearchResult Search(string search, int skip, int take)
        {
            var query = NewsSearchQueryParser.Parse(search, this.analyzer);
            return query == null ? null : this.SearchNewestFirst(query, skip, take);
        }

        public NewsSearchExplanation Explain(string search, int take)
        {
            var stopwatch = Stopwatch.StartNew();
            var query = NewsSearchQueryParser.Parse(search, this.analyzer);
            if (query == null)
            {
                return null;
            }

            var result = this.SearchNewestFirst(query, 0, take);
            return new NewsSearchExplanation { Query = query.ToString(), Result = result, Elapsed = stopwatch.Elapsed };
        }

        public IReadOnlyList<string> Analyze(string text) =>
            string.IsNullOrEmpty(text)
                ? Array.Empty<string>()
                : NewsSearchQueryParser.Analyze(this.analyzer, text).Select(x => x.Term).ToList();

        public bool? Contains(int newsId)
        {
            var manager = this.GetSearcherManager();
            if (manager == null)
            {
                return null;
            }

            var searcher = manager.Acquire();
            try
            {
                return searcher.Search(new TermQuery(NewsSearchDocument.IdTerm(newsId)), 1).TotalHits > 0;
            }
            finally
            {
                manager.Release(searcher);
            }
        }

        public NewsSearchIndexStatus GetStatus()
        {
            var info = this.syncInfo;
            var status = new NewsSearchIndexStatus
            {
                IndexPath = this.indexPath,
                SchemaVersion = SchemaVersion,
                IsRebuilding = this.isRebuilding,
                RebuildProcessed = Volatile.Read(ref this.rebuildProcessed),
                RebuildTotal = Volatile.Read(ref this.rebuildTotal),
                IsRebuildRequested = this.rebuildRequested,
                IsLockedByAnotherProcess = this.isLockedByAnotherProcess,
                LastSyncUtc = info.LastSyncUtc,
                LastRebuildUtc = info.LastRebuildUtc,
                LastRebuildDuration = info.LastRebuildDuration,
                LastError = info.LastError,
            };

            var manager = this.GetSearcherManager();
            if (manager != null)
            {
                var searcher = manager.Acquire();
                try
                {
                    var reader = searcher.IndexReader;
                    status.DocumentsCount = reader.NumDocs;
                    status.DeletedDocumentsCount = reader.MaxDoc - reader.NumDocs;
                    status.SegmentsCount = reader.Leaves.Count;
                    if (reader is DirectoryReader directoryReader)
                    {
                        var state = IndexState.From(directoryReader.IndexCommit.UserData);
                        status.IndexSchemaVersion = state.Version;
                        status.LastId = state.LastId;
                        status.LastModifiedOn = state.LastModifiedOn;
                    }
                }
                finally
                {
                    manager.Release(searcher);
                }
            }

            try
            {
                status.SizeInBytes = new DirectoryInfo(this.indexPath).EnumerateFiles().Sum(x => x.Length);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A file was deleted (merged away) while the sizes were read, or the folder cannot be read.
            }

            return status;
        }

        public void RequestRebuild()
        {
            this.rebuildRequested = true;
            this.RequestSync();
        }

        /// <summary>
        /// Brings the index up to date with the database. It is built from scratch when there is none, when it was made
        /// by another <see cref="SchemaVersion"/> or when a rebuild was requested; the searches use the previous index
        /// until the new one is committed. Otherwise the news added, changed or deleted since the previous sync are taken,
        /// and every <see cref="NewsSearchOptions.ReconcileInterval"/> the ids are compared with the database.
        /// </summary>
        public void Sync(IDeletableEntityRepository<News> newsRepository, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(newsRepository);
            lock (this.syncLock)
            {
                ObjectDisposedException.ThrowIf(this.disposed, this);
                try
                {
                    this.SyncIndex(newsRepository, cancellationToken);
                    this.syncInfo = this.syncInfo with { LastSyncUtc = DateTime.UtcNow, LastError = null };
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    this.syncInfo = this.syncInfo with { LastError = $"{DateTime.UtcNow:u}: {ex.Message}" };
                    throw;
                }
            }
        }

        public void Dispose()
        {
            lock (this.syncLock)
            {
                lock (this.searcherLock)
                {
                    if (this.disposed)
                    {
                        return;
                    }

                    this.disposed = true;
                    this.searcherManager?.Dispose();
                    this.searcherManager = null;
                }

                this.analyzer.Dispose();
                this.directory?.Dispose();
                this.syncRequested.Dispose();
            }
        }

        /// <summary>
        /// Waits <paramref name="interval"/>, or less if a rebuild is requested meanwhile.
        /// </summary>
        internal Task WaitForNextSyncAsync(TimeSpan interval, CancellationToken cancellationToken) =>
            this.syncRequested.WaitAsync(interval, cancellationToken);

        private static List<NewsSearchItem> Load(IQueryable<News> news) =>
            news.OrderBy(x => x.Id)
                .Take(BatchSize)
                .Select(x => new NewsSearchItem
                {
                    Id = x.Id,
                    Title = x.Title,
                    Content = x.Content,
                    CreatedOn = x.CreatedOn,
                    ModifiedOn = x.ModifiedOn,
                    IsDeleted = x.IsDeleted,
                })
                .ToList();

        private static void Apply(IndexWriter writer, IEnumerable<NewsSearchItem> news)
        {
            foreach (var item in news)
            {
                if (item.IsDeleted)
                {
                    writer.DeleteDocuments(NewsSearchDocument.IdTerm(item.Id));
                }
                else
                {
                    writer.UpdateDocument(NewsSearchDocument.IdTerm(item.Id), NewsSearchDocument.Create(item));
                }
            }
        }

        // The ModifiedOn ticks of each news in the index, by id.
        private static Dictionary<int, long> ReadModifiedOn(DirectoryReader reader)
        {
            var news = new Dictionary<int, long>(reader.NumDocs);
            foreach (var leaf in reader.Leaves)
            {
                var segment = leaf.AtomicReader;
                var ids = segment.GetNumericDocValues(NewsSearchDocument.SortIdField);
                var modifiedOn = segment.GetNumericDocValues(NewsSearchDocument.ModifiedOnField);
                if (ids == null || modifiedOn == null)
                {
                    continue;
                }

                var liveDocs = segment.LiveDocs;
                for (var doc = 0; doc < segment.MaxDoc; doc++)
                {
                    if (liveDocs == null || liveDocs.Get(doc))
                    {
                        news[(int)ids.Get(doc)] = modifiedOn.Get(doc);
                    }
                }
            }

            return news;
        }

        // Never later than this process's clock: a ModifiedOn from a writer whose clock runs ahead (a Sandbox run on
        // another machine) would otherwise make the next syncs skip the changes saved meanwhile.
        private static DateTime? NotInTheFuture(DateTime? modifiedOn) =>
            modifiedOn > DateTime.UtcNow ? DateTime.UtcNow : modifiedOn;

        private NewsSearchResult SearchNewestFirst(Query query, int skip, int take)
        {
            var manager = this.GetSearcherManager();
            if (manager == null)
            {
                return NewsSearchResult.Unavailable;
            }

            skip = Math.Max(skip, 0);
            take = Math.Max(take, 0);
            var searcher = manager.Acquire();
            try
            {
                // The collector allocates room for skip + take hits up front, so a page past the last one only counts.
                var maxDoc = searcher.IndexReader.MaxDoc;
                if (take == 0 || skip >= maxDoc)
                {
                    var counter = new TotalHitCountCollector();
                    searcher.Search(query, counter);
                    return new NewsSearchResult(counter.TotalHits, Array.Empty<int>());
                }

                var hits = searcher.Search(query, null, Math.Min(skip + take, maxDoc), NewestFirst);
                var ids = hits.ScoreDocs.Skip(skip)
                    .Select(x => int.Parse(searcher.Doc(x.Doc).Get(NewsSearchDocument.IdField), CultureInfo.InvariantCulture))
                    .ToList();
                return new NewsSearchResult(hits.TotalHits, ids);
            }
            finally
            {
                manager.Release(searcher);
            }
        }

        private void SyncIndex(IDeletableEntityRepository<News> newsRepository, CancellationToken cancellationToken)
        {
            if (!this.OpenDirectory())
            {
                throw new IOException($"The news search index folder {this.indexPath} cannot be created or opened.");
            }

            var rebuild = this.rebuildRequested;
            IndexWriter writer;
            try
            {
                writer = this.OpenWriter(OpenMode.CREATE_OR_APPEND);
            }
            catch (LockObtainFailedException)
            {
                // Another process writes the index (the overlapping worker process of an application pool recycle). Its
                // commits are picked up here, and the next sync tries again.
                this.isLockedByAnotherProcess = true;
                this.RefreshSearcher();
                return;
            }
            catch (CorruptIndexException ex)
            {
                // Including an index of a format this Lucene.NET cannot read. The database has everything: build it anew.
                this.logger.LogError(ex, "The news search index in {Path} cannot be opened; it will be built again.", this.indexPath);
                writer = this.OpenWriter(OpenMode.CREATE);
                rebuild = true;
            }

            this.isLockedByAnotherProcess = false;
            var committed = false;
            try
            {
                var state = IndexState.From(writer.CommitData);
                var changed = true;
                if (rebuild || state.Version != SchemaVersion)
                {
                    this.rebuildRequested = false;
                    try
                    {
                        state = this.Rebuild(writer, newsRepository, cancellationToken);
                    }
                    catch when (rebuild)
                    {
                        this.rebuildRequested = true;
                        throw;
                    }
                }
                else
                {
                    changed = this.Update(writer, newsRepository, state, cancellationToken);
                    if (this.lastReconcileUtc == null
                        || DateTime.UtcNow - this.lastReconcileUtc >= this.options.ReconcileInterval)
                    {
                        changed |= this.Reconcile(writer, newsRepository, state, cancellationToken);
                        this.lastReconcileUtc = DateTime.UtcNow;
                    }
                }

                if (changed)
                {
                    writer.SetCommitData(state.ToDictionary());
                    writer.Commit();
                }

                committed = true;
            }
            finally
            {
                if (committed)
                {
                    writer.Dispose();
                }
                else
                {
                    // IndexWriter.Dispose commits: an interrupted rebuild would replace the index with a part of it.
                    writer.Rollback();
                }
            }

            this.RefreshSearcher();
        }

        private IndexWriter OpenWriter(OpenMode openMode) =>
            new IndexWriter(
                this.directory,
                new IndexWriterConfig(NewsSearchAnalyzer.Version, this.analyzer)
                {
                    OpenMode = openMode,
                    RAMBufferSizeMB = 64,
                });

        private IndexState Rebuild(
            IndexWriter writer,
            IDeletableEntityRepository<News> newsRepository,
            CancellationToken cancellationToken)
        {
            var stopwatch = Stopwatch.StartNew();

            // Read first: what is saved while the index is built has a later ModifiedOn and is taken by the next sync.
            var lastModifiedOn = NotInTheFuture(newsRepository.AllAsNoTrackingWithDeleted().Max(x => x.ModifiedOn));
            var total = newsRepository.AllAsNoTracking().Count();
            Volatile.Write(ref this.rebuildTotal, total);
            Volatile.Write(ref this.rebuildProcessed, 0);
            this.isRebuilding = true;
            this.logger.LogInformation("Building the news search index of {Count} news in {Path}...", total, this.indexPath);
            try
            {
                writer.DeleteAll();
                var parallelOptions = new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Max(1, this.options.RebuildParallelism),
                    CancellationToken = cancellationToken,
                };
                var lastId = 0;
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var afterId = lastId;
                    var batch = Load(newsRepository.AllAsNoTrackingWithDeleted().Where(x => x.Id > afterId));
                    if (batch.Count == 0)
                    {
                        break;
                    }

                    var news = batch.Where(x => !x.IsDeleted).ToList();
                    Parallel.ForEach(news, parallelOptions, x => writer.AddDocument(NewsSearchDocument.Create(x)));
                    lastId = batch[^1].Id;
                    Interlocked.Add(ref this.rebuildProcessed, news.Count);
                }

                this.lastReconcileUtc = DateTime.UtcNow;
                this.syncInfo = this.syncInfo with { LastRebuildUtc = DateTime.UtcNow, LastRebuildDuration = stopwatch.Elapsed };
                this.logger.LogInformation(
                    "Built the news search index of {Count} news in {Elapsed}.",
                    Volatile.Read(ref this.rebuildProcessed),
                    stopwatch.Elapsed);
                return new IndexState { Version = SchemaVersion, LastId = lastId, LastModifiedOn = lastModifiedOn };
            }
            finally
            {
                this.isRebuilding = false;
            }
        }

        // Returns whether anything changed.
        private bool Update(
            IndexWriter writer,
            IDeletableEntityRepository<News> newsRepository,
            IndexState state,
            CancellationToken cancellationToken)
        {
            var changed = false;

            // Added news. A news saved through the DbContext gets ModifiedOn as well (ApplyAuditInfoRules sets it when
            // CreatedOn is given, as for every scraped news), but one inserted otherwise may not.
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var afterId = state.LastId;
                var batch = Load(newsRepository.AllAsNoTrackingWithDeleted().Where(x => x.Id > afterId));
                if (batch.Count == 0)
                {
                    break;
                }

                Apply(writer, batch);
                state.LastId = batch[^1].Id;
                changed = true;
            }

            // Changed and deleted news (the repository's Delete sets IsDeleted and, as an update, ModifiedOn).
            var since = state.LastModifiedOn - ModifiedOnOverlap ?? DateTime.MinValue;
            var lastId = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var afterId = lastId;
                var batch = Load(newsRepository.AllAsNoTrackingWithDeleted().Where(x => x.ModifiedOn > since && x.Id > afterId));
                if (batch.Count == 0)
                {
                    break;
                }

                Apply(writer, batch);
                lastId = batch[^1].Id;
                var newest = NotInTheFuture(batch.Max(x => x.ModifiedOn));
                if (state.LastModifiedOn == null || newest > state.LastModifiedOn)
                {
                    state.LastModifiedOn = newest;
                }

                changed = true;
            }

            return changed;
        }

        // Compares the ids and the ModifiedOn of the news in the index with the database: finds what the sync could not see
        // (a news hard-deleted, inserted or changed with plain SQL, inserted with a lower id after a higher one was taken,
        // or changed with a ModifiedOn older than the newest one taken). Returns whether anything changed.
        private bool Reconcile(
            IndexWriter writer,
            IDeletableEntityRepository<News> newsRepository,
            IndexState state,
            CancellationToken cancellationToken)
        {
            // A scan of IX_News_ModifiedOn, which includes IsDeleted.
            var database = newsRepository.AllAsNoTracking().Select(x => new { x.Id, x.ModifiedOn }).ToList();
            Dictionary<int, long> index;
            using (var reader = DirectoryReader.Open(writer, true))
            {
                index = ReadModifiedOn(reader);
            }

            var databaseIds = database.Select(x => x.Id).ToHashSet();
            var extra = index.Keys.Where(x => !databaseIds.Contains(x)).ToList();
            foreach (var id in extra)
            {
                writer.DeleteDocuments(NewsSearchDocument.IdTerm(id));
            }

            // A news saved after the sync above read the database is taken by the next one.
            var missing = new List<int>();
            var outdated = new List<int>();
            foreach (var news in database.Where(x => x.Id <= state.LastId && !(x.ModifiedOn > state.LastModifiedOn)))
            {
                if (!index.TryGetValue(news.Id, out var modifiedOn))
                {
                    missing.Add(news.Id);
                }
                else if (modifiedOn != (news.ModifiedOn?.Ticks ?? 0))
                {
                    outdated.Add(news.Id);
                }
            }

            foreach (var ids in missing.Concat(outdated).Order().Chunk(BatchSize))
            {
                cancellationToken.ThrowIfCancellationRequested();
                Apply(writer, Load(newsRepository.AllAsNoTrackingWithDeleted().Where(x => ids.Contains(x.Id))));
            }

            if (extra.Count == 0 && missing.Count == 0 && outdated.Count == 0)
            {
                return false;
            }

            this.logger.LogWarning(
                "The news search index missed {Missing} news, had {Outdated} outdated and {Extra} that are no longer in the database.",
                missing.Count,
                outdated.Count,
                extra.Count);
            return true;
        }

        private void RequestSync()
        {
            try
            {
                this.syncRequested.Release();
            }
            catch (SemaphoreFullException)
            {
                // Already requested.
            }
            catch (ObjectDisposedException)
            {
                // The application is stopping.
            }
        }

        // Opens the folder of the index if it is not open yet. A failure (e.g. the application pool's identity may not
        // write to App_Data) must not break the pages that take this index: the search is unavailable, the error shows in
        // the administration, and every sync tries again. Returns whether the folder is open.
        private bool OpenDirectory()
        {
            if (this.directory != null)
            {
                return true;
            }

            try
            {
                System.IO.Directory.CreateDirectory(this.indexPath);
                this.directory = FSDirectory.Open(new DirectoryInfo(this.indexPath), new NativeFSLockFactory());
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                this.logger.LogError(ex, "The news search index folder {Path} cannot be created or opened.", this.indexPath);
                this.syncInfo = this.syncInfo with { LastError = $"{DateTime.UtcNow:u}: {ex.Message}" };
                return false;
            }
        }

        private SearcherManager GetSearcherManager()
        {
            var manager = Volatile.Read(ref this.searcherManager);
            if (manager != null || this.directory == null)
            {
                return manager;
            }

            lock (this.searcherLock)
            {
                if (this.searcherManager == null && !this.disposed)
                {
                    try
                    {
                        if (DirectoryReader.IndexExists(this.directory))
                        {
                            Volatile.Write(ref this.searcherManager, new SearcherManager(this.directory, null));
                        }
                    }
                    catch (IOException ex)
                    {
                        this.logger.LogWarning(ex, "The news search index in {Path} cannot be opened.", this.indexPath);
                    }
                }

                return this.searcherManager;
            }
        }

        private void RefreshSearcher()
        {
            try
            {
                this.GetSearcherManager()?.MaybeRefresh();
            }
            catch (IOException ex)
            {
                this.logger.LogWarning(ex, "The news search index in {Path} could not be reopened.", this.indexPath);
            }
        }

        private sealed record SyncInfo(
            DateTime? LastSyncUtc,
            DateTime? LastRebuildUtc,
            TimeSpan? LastRebuildDuration,
            string LastError);

        private sealed class IndexState
        {
            public string Version { get; set; }

            public int LastId { get; set; }

            public DateTime? LastModifiedOn { get; set; }

            public static IndexState From(IDictionary<string, string> data)
            {
                var state = new IndexState();
                if (data == null)
                {
                    return state;
                }

                state.Version = data.TryGetValue(VersionKey, out var version) ? version : null;
                if (data.TryGetValue(LastIdKey, out var lastId)
                    && int.TryParse(lastId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                {
                    state.LastId = id;
                }

                if (data.TryGetValue(LastModifiedOnKey, out var lastModifiedOn)
                    && long.TryParse(lastModifiedOn, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks))
                {
                    state.LastModifiedOn = new DateTime(ticks);
                }

                return state;
            }

            public IDictionary<string, string> ToDictionary()
            {
                var data = new Dictionary<string, string>
                {
                    [VersionKey] = this.Version,
                    [LastIdKey] = this.LastId.ToString(CultureInfo.InvariantCulture),
                };
                if (this.LastModifiedOn != null)
                {
                    data[LastModifiedOnKey] = this.LastModifiedOn.Value.Ticks.ToString(CultureInfo.InvariantCulture);
                }

                return data;
            }
        }
    }
}
