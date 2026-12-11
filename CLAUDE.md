# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

PressCenters.com is an ASP.NET Core news aggregator that scrapes press releases from Bulgarian
government sites, institutions, NGOs, and state companies, then republishes them. Content is in
Bulgarian. The codebase follows the SoftUni "Simple Web Template" layered architecture.

## Commands

All commands are run from the repository root. The solution lives in `src/`.

```bash
# Build the whole solution
dotnet build src/PressCenters.sln

# Run all tests
dotnet test src/PressCenters.sln

# Run tests for a single project
dotnet test src/Tests/PressCenters.Services.Sources.Tests

# Run a single test class or method (xUnit filter)
dotnet test src/Tests/PressCenters.Services.Sources.Tests --filter "FullyQualifiedName~BnbBgSourceTests"
dotnet test src/Tests/PressCenters.Services.Sources.Tests --filter "FullyQualifiedName~BnbBgSourceTests.GetNewsShouldReturnResults"

# Run the web app (requires SQL Server + a DefaultConnection connection string)
dotnet run --project src/Web/PressCenters.Web

# Run the Sandbox console app (ad-hoc scraping, backfills, one-off maintenance)
dotnet run --project src/Tests/Sandbox
```

All projects target **net10.0**. Visual Studio 2022 is the primary IDE (`.sln`, `.csproj.user`,
`.vs/` present). CI runs on GitHub Actions (`.github/workflows/ci.yml`): `dotnet build` + `dotnet test` of
`src/PressCenters.sln` in Release on `windows-latest` (Windows keeps the legacy code-page encodings
the scrapers depend on). There is also a CodeQL workflow in `.github/workflows/`.

## Architecture

### Layered structure (`src/`)

- **PressCenters.Common** — cross-cutting helpers: `GlobalConstants` (system name, default user-agent),
  `ReflectionHelpers.GetInstance<T>(typeName)`, `StringExtensions`.
- **Data/** — `PressCenters.Data.Models` (EF entities), `PressCenters.Data` (`ApplicationDbContext`,
  migrations, repositories, seeding), `PressCenters.Data.Common` (base model types + repository interfaces).
- **Services/** — `PressCenters.Services` (DTOs like `RemoteNews`, `SlugGenerator`),
  `PressCenters.Services.Data` (business services over repositories), `PressCenters.Services.Sources`
  (the scrapers — the heart of the app), `PressCenters.Services.CronJobs` (Hangfire jobs),
  `PressCenters.Services.Mapping` (reflection-based Mapster), `PressCenters.Services.Messaging` (email).
- **Web/** — `PressCenters.Web` (MVC app, admin area, Hangfire wiring in `Startup.cs`) and
  `PressCenters.Web.Infrastructure`.
- **Tests/** — xUnit test projects + the `Sandbox` console runner.

### The scraping system (most important concept)

Each news provider is a class deriving from `BaseSource` (`Services/PressCenters.Services.Sources/`),
organized into folders by category: `BgInstitutions`, `Ministries`, `Municipalities`, `BgNgos`,
`BgStateCompanies`. A source implements:

- `BaseUrl` — the site root.
- `GetLatestPublications()` — fetch the listing page, select article links, call `GetPublication(url)`
  on each. The `BaseSource.GetPublications(address, anchorSelector, ...)` helper does this generically.
- `ParseDocument(IDocument, url)` — parse one article into a `RemoteNews` (title, HTML content, post
  date, image URL). Uses **AngleSharp** for HTML parsing/CSS selectors.
- Optional: `GetAllPublications()` for full backfills (for a paged list, `GetPublicationsFromListPages(page => ..., selector, maxPages)`
  yields each news once and stops at the first page with nothing new, as many sites repeat a page past the last one),
  `ExtractIdFromUrl(url)` override,
  `UseProxy => true` (routes fetches through a random relay host via
  `PressCenters.Common.ProxyUrlBuilder` over `GlobalConstants.ProxyHosts`), `UseHttp2`,
  `CheckCertificateRevocation` (the TLS handshake Cloudflare's bot challenge wants; see TROUBLESHOOTING.md),
  `IsChallengePage(content)` (a bot-protection page served with HTTP 200 makes the relay loop try the next
  relay), custom `Encoding` or `Headers`.

`BaseSource.GetPublication()` orchestrates fetch → parse → normalize (trims title/content, clamps
future dates, normalizes image URL, sets `OriginalUrl`, derives `RemoteId` via `ExtractIdFromUrl`,
which defaults to the last URL path segment).

`RemoteNews` (the scraper DTO in `PressCenters.Services`) is distinct from `News` (the EF entity).
`NewsService.AddAsync` maps one to the other and **deduplicates on `(SourceId, RemoteId)`** — if a
row with the same remote id already exists for that source, it is skipped.

`MainNews` is a separate, simpler concept: homepage "top story" providers derive from
`BaseMainNewsProvider` (`Sources/MainNews/`, e.g. BTA, CNN, Reuters, Nova) and return a single
`RemoteMainNews` headline. Sports sites (Sportal.bg) go in the seeder's `sportMainNewsSources` list
(`MainNewsSource.IsSport`, kept in sync on startup): the sidebar shows them after the others, under "Спорт".

### Source registration & scheduling (reflection-driven)

Sources are **not** auto-discovered by type scanning. They are listed in
`Data/PressCenters.Data/Seeding/SourcesSeeder.cs` as rows keyed by `TypeName` (the fully-qualified
class name). On startup `Startup.Configure` runs `dbContext.Database.Migrate()`, seeds, then
`SeedHangfireJobs` registers one recurring Hangfire job **per DB source row**:

- `GetLatestPublicationsJob` per source — every 10 minutes; resolves the source instance with
  `ReflectionHelpers.GetInstance<BaseSource>(typeName)`, fetches latest, adds new ones, downloads images.
- `MainNewsGetterJob` — every 2 minutes.
- `DbCleanupJob` — weekly.

To stop a source whose site section is gone or abandoned, add its `TypeName` to `SourcesSeeder.RetiredTypeNames`
(keep its seeder row and class): `SeedHangfireJobs` then removes its job (it removes every `GetLatestPublicationsJob_*` it did not register: a retired or soft-deleted source's, or one under a source's former short name) while the
source and its news stay on the site. Do not soft-delete such a source: `News.Source` is an optional navigation under
the soft-delete query filter, so its news would show without a source.

The Hangfire dashboard is at `/hangfire` (production only, Administrator role required).

The administration (`/Administration`, Administrator role) is for watching the site: the dashboard lists alerts (failing
or job-less sources, main news providers whose headline has not changed for 24 h, a stale or incomplete search index,
low disk, no Hangfire server in production); Sources shows each source's last run, its error and a "Run now"
(`IRecurringJobManager.Trigger`); Main news, Search index (status, query tester, analyzer, id lookup, rebuild) and
Database (files, largest tables, disk). The data comes from `Areas/Administration/Services` (`HangfireMonitor` reads
Hangfire's storage, so it works on a dev box too) and `PressCenters.Data.DatabaseStatistics`.

### Images

`NewsService.SaveImageAsync` downloads each article image, renders two lossy WebP thumbnails with `ImageThumbnails`
(**SkiaSharp**; `big_{id}.webp` shrunk to 730px wide, `small_{id}.webp` 200×120 cropped) and uploads them through
`IImageStorage` (`Services/PressCenters.Services.Data/Images/`) under the keys from `NewsImagePaths`:
`news/{newsId % 1000}/big_{id}.webp`. In production `IImageStorage` is `R2ImageStorage` (Cloudflare R2 bucket
`presscenters-images`, S3 API via AWSSDK.S3, served from `https://images.presscenters.com`); when the `R2`
config section is empty it is `LocalImageStorage` rooted at `wwwroot/images`, i.e. the pre-R2 on-disk layout.
`AddImageStorage` (Startup / Sandbox `Program`) picks the implementation and returns the public base URL,
stored in `GlobalConstants.ImagesBaseUrl`, which `NewsViewModel.Small/BigImageUrl` prepend to the key.
Main-news images stay local PNGs in `wwwroot/images/mainnews/{sourceId}.png` (150×110, also `ImageThumbnails`; the
API returns these URLs). `ImageThumbnails` decodes JPEG, PNG, GIF, WebP, BMP and ICO (no TIFF) and throws
`InvalidDataException` for anything else; `src/Directory.Build.targets` keeps SkiaSharp's ~95 MB native PDBs out of
the build/publish output.

Until October 2026 the news thumbnails were PNGs (`big_{id}.png`). `ConvertThumbnailsToWebpSandbox` (Sandbox with
`IMAGES_WEBP=1`, or the "Convert thumbnails to WebP and delete the PNGs" launch profile; see its doc comment for the
other `IMAGES_WEBP_*` variables) converts them to `.webp` in the configured storage, resumably, with a live
Spectre.Console view, and with `IMAGES_WEBP_DELETE_PNG=1` deletes each converted PNG at the end of the run. A damaged
PNG (does not decode, or is cut short) is made again from the article's original image instead, with the image URL read
from the database, which must be the production one (it checks that most of the news with thumbnails are in it; with
the local dev database the damaged PNGs are left and listed in `webp-conversion-failures.txt`). On a dev box that is the
"... (production database)" launch profile: `SANDBOX_DATABASE=Production` makes the Sandbox use
`ConnectionStrings:Production` from its git-ignored `appsettings.Production.json` (or asks for it) instead of
`DefaultConnection`, the local database. The conversion was done on 2026-10-20 (319,217 PNGs; 3 damaged ones could
not be made again, their originals being gone). A news thumbnail that is not in the storage shows the source's image
instead (`data-fallback` + the error handler in `_BaseLayout`), as a news without an image does.

The R2 credentials live only in the git-ignored `appsettings.Production.json` files (Web and Sandbox); the
repo is public, so never put them in `appsettings.json` or in code. The Sandbox loads
`appsettings.Production.json` next to its exe when present. One-time migration of the historical folder:
Sandbox with `R2:UploadRoot` set (to `<wwwroot>\images\news`) runs `UploadImagesToR2Sandbox` (resumable,
skips keys already in the bucket, never touches the database).

### Google News and search engines

Google News takes no feeds or applications any more (since 2025 it finds publications by itself; Publisher Center
feeds are ignored), so the site gives it what it reads: `robots.txt` (`HomeController`; Cloudflare prepends its own
managed block) points to `/sitemap.xml` (an index of the `/Sitemaps/Sitemap/{n}` files of all news, 50,000 each) and
to `/Sitemaps/News`, the Google News sitemap of the news of the last two days; each news page carries a canonical link,
Open Graph tags and `NewsArticle` JSON-LD (author = the source, publisher = the site, `isBasedOn` = the original);
every page allows large image previews. The XML/JSON is built by `PressCenters.Services.GoogleNews` (unit-tested).
The home page carries the site's `Organization` JSON-LD with its logo (`GlobalConstants.SystemLogoUrl`,
`wwwroot/images/logo-512.png`; also `logo-192.png`, `apple-touch-icon.png` and `favicon.ico`, made on 2026-12-07).

### Search (Lucene.NET)

The news search (`/News/List?search=...`, open to everyone since December 2026) runs on a Lucene.NET 4.8 index of the
title and text of each news (`Services/PressCenters.Services.Data/Search/`), as in the dela.bg and DurjavenVestnik
projects. It replaced SQL Server full-text search (`FREETEXT` over a `News.SearchText` column and the `NewsCatalog`
catalog, both dropped by the `LuceneSearchReplacesFullText` migration).
- `NewsSearchAnalyzer`: Lucene's Bulgarian analysis (stop words, BulStem light stemming) over text whose punctuation is
  replaced with spaces and whose digits are split from letters ("2026г." / "01.02.2026" are found by "2026").
  `NewsSearchQueryParser`: every word must match (title or text), "quoted words" are a phrase, `-word` excludes; a
  letter stem of 5+ characters is matched as a prefix, as the stemmer gives "конкуренция" and "конкуренцията" different
  stems. Results are the newest first; the page's news are then read from SQL by id.
- `NewsSearchIndex` (singleton) keeps no text, only the id and the sort values, in `NewsSearch:IndexPath` (default
  `App_Data/lucene` under the app folder; ~200 MB for 302k news). `NewsSearchIndexWorker` (hosted service in the web
  app) builds it when it is missing or of another `SchemaVersion` (bump it when the analyzer or fields change; ~5 min
  in production, searches show "индексът се изгражда" meanwhile), then every minute takes the news with a newer `Id` or
  `ModifiedOn` (the DbContext sets `ModifiedOn` on insert too, as scraped news come with their `CreatedOn`; this also
  catches the Sandbox's writes to the production DB; the newest `ModifiedOn` taken never goes past the clock, as a
  writer whose clock runs ahead would hide the next changes) and hourly compares the ids and `ModifiedOn` of every news
  with the database (`IX_News_ModifiedOn` includes `IsDeleted` for it), which repairs whatever the sync missed. The sync
  state is in the index's commit data. A writer is opened per sync, so an overlapping IIS worker process just skips a sync while
  the other holds `write.lock`; an interrupted rebuild is rolled back (`IndexWriter.Dispose` would commit it).
- `/Administration/Dashboard` shows the index status and requests a full rebuild. The index can be deleted at any time.
- `/News/List` without a search reads the page's ids from `IX_News_IsDeleted_CreatedOn_Id` first, then those rows:
  with `Content` inside the `OFFSET` query, crawlers' deep pages scanned the whole table.

### Data access & mapping

- Repository pattern: `IRepository<T>` and `IDeletableEntityRepository<T>` (soft-delete via
  `BaseDeletableModel`), implemented by `EfRepository` / `EfDeletableEntityRepository`. `AllWithDeleted()`
  bypasses the soft-delete filter.
- SQL Server via EF Core; migrations in `Data/PressCenters.Data/Migrations`. The app auto-migrates and
  seeds on startup, so a reachable SQL Server is required to run the web app or Sandbox.
- Mapster mappings are wired by reflection (`MappingConfig`): a view model opts in by implementing
  `IMapFrom<TEntity>`, `IMapTo<T>`, or `IHaveCustomMappings`. Projection uses `IQueryable.To<T>()`
  (`ProjectToType` over `MappingConfig.GlobalConfig`). Mapster auto-flattens single-level navigations
  (e.g. `SourceName` ← `Source.Name`); collection counts and other computed values need an explicit
  `IHaveCustomMappings.CreateMappings` (e.g. `SourceViewModel.NewsCount` ← `Source.News.Count()`).

## Adding a new source (common task)

1. Create a class under the appropriate `Services/PressCenters.Services.Sources/<Category>/` folder
   deriving from `BaseSource`; implement `BaseUrl`, `GetLatestPublications()`, and `ParseDocument()`.
2. Add a row to `SourcesSeeder.cs` with the fully-qualified `TypeName`, short/long names, description,
   site URL, and a default image under `wwwroot/images/sources/`.
3. Add a test class under `Tests/PressCenters.Services.Sources.Tests/<Category>/` (see conventions below).

No further wiring is needed — the Hangfire job is registered automatically from the seeded DB row on the
next startup.

## Testing conventions

Source tests are **live integration tests**: they make real HTTP requests to the target websites, so
they are network-dependent and will break when a site changes its markup or removes an article. Each
source test class typically has:

- `ExtractIdFromUrlShouldWorkCorrectly` — `[Theory]`/`[InlineData]` asserting `RemoteId` extraction
  (this is why `BaseSource` exposes `internal` members to the test project via `InternalsVisibleTo`).
- `ParseRemoteNewsShouldWorkCorrectly` — calls `GetPublication(knownUrl)` and asserts title, date,
  `RemoteId`, and `Contains`/`DoesNotContain` on the parsed content.
- `GetNewsShouldReturnResults` — asserts `GetLatestPublications()` returns the expected count.

Test stack: xUnit (xunit.v3) + Moq.

When a source test fails or a source stops producing news, **triage before "fixing"** — most "dead"
sources are actually reachable (CMS migration, changed listing URL, HTTP/2-only anti-bot, or just quiet),
not offline. See `src/Services/PressCenters.Services.Sources/TROUBLESHOOTING.md` for the diagnostic
playbook (reachability layers, HTTP/2 vs HTTP/1.1, relay/TLS gotchas, WordPress/Elementor parsing).

## Code style

StyleCop.Analyzers is enabled solution-wide (`Rules.ruleset`, `stylecop.json`, `Settings.StyleCop`).
Build treats analyzer findings seriously, so match the existing style:

- `using` directives go **inside** the namespace, `System.*` first, blank line between groups.
- Qualify instance members with `this.`.
- Files end with a newline.
- StyleCop company name is "PressCenters" (file-header copyright text is configured but headers are not
  enforced on most files — follow the surrounding files in the folder you edit).
