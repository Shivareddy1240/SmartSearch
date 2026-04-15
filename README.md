# SmartSearch.EFCore

A high-performance, pluggable smart search NuGet package for **.NET 9 + EF Core** applications. Designed to search 10M+ record tables with minimal latency using exact, prefix, fuzzy, and full-text strategies — with relevance ranking, field boosting, caching, profiling, and pagination built in.

---

## Packages

| Package | Description |
|---|---|
| `SmartSearch.EFCore` | Core library — all strategies, ranking, caching, DI |
| `SmartSearch.EFCore.SqlServer` | SQL Server native `CONTAINS` / full-text provider |
| `SmartSearch.EFCore.PostgreSQL` | PostgreSQL `pg_trgm` / `ILike` full-text provider |

---

## Quick Start

### 1. Install

```bash
dotnet add package SmartSearch.EFCore
# Optional: provider-specific full-text
dotnet add package SmartSearch.EFCore.SqlServer
dotnet add package SmartSearch.EFCore.PostgreSQL
```

### 2. Register in Program.cs

```csharp
builder.Services.AddSmartSearch<AppDbContext>(o =>
{
    o.FuzzyMaxDistance       = 2;    // tolerate up to 2-character typos
    o.DefaultCacheTtlSeconds = 30;   // cache results for 30 seconds
    o.DefaultCandidateCap    = 10_000; // max DB rows for in-memory scoring
    o.EnableLoggingProfiler  = true; // log timing via ILogger
});

// Optional: SQL Server full-text (call after AddSmartSearch)
builder.Services.UseSqlServerFullText();

// Optional: PostgreSQL pg_trgm (call after AddSmartSearch)
builder.Services.UsePostgreSqlFullText(similarityThreshold: 0.3);
```

### 3. Inject and search

```csharp
[ApiController]
[Route("[controller]")]
public class ProductsController : ControllerBase
{
    private readonly SmartSearchService<AppDbContext> _search;

    public ProductsController(SmartSearchService<AppDbContext> search)
        => _search = search;

    [HttpGet("search")]
    public async Task<IActionResult> Search(
        [FromQuery] string q,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _search.SearchAsync<Product>(new SearchOptions
        {
            Query       = q,
            Fields      = ["Name", "Sku", "Description", "Category"],
            FieldBoosts = { ["Name"] = 2.5, ["Sku"] = 2.0 },
            Mode        = SearchMode.Auto,
            Page        = page,
            PageSize    = pageSize
        });

        return Ok(result);
    }
}
```

### 4. Or use the fluent IQueryable extension

```csharp
var results = await db.Products
    .SmartSearchAsync(
        "amoxacillin",              // tolerates typos
        fields: ["Name", "Sku"],
        fieldBoosts: new() { ["Name"] = 2.0 },
        mode: SearchMode.Auto,
        page: 1,
        pageSize: 20);
```

---

## Search Modes

| Mode | SQL behaviour | Best for |
|---|---|---|
| `Auto` | Prefix for ≤2 chars, Fuzzy otherwise | General user-facing search |
| `Exact` | `LIKE '%term%'` | SKU lookups, code fields |
| `Prefix` | `LIKE 'term%'` (index-friendly) | Autocomplete, starts-with |
| `Fuzzy` | Prefix prefilter + Levenshtein in-memory | Misspelled names, drug searches |
| `FullText` | Native FTS (SQL Server / PostgreSQL) | Long descriptions, narrative text |

---

## SearchOptions Reference

```csharp
new SearchOptions
{
    Query            = "amoxicillin",  // required — the search term
    Fields           = ["Name","Sku"], // which properties to search (empty = all strings)
    FieldBoosts      = { ["Name"] = 2.5 }, // multiply score for hits in this field
    Mode             = SearchMode.Auto,
    Page             = 1,
    PageSize         = 20,             // clamped to max 200
    MinScore         = 0.0,            // filter hits below this relevance score
    CandidateCap     = 10_000,         // max rows fetched before in-memory scoring
    CacheTtlSeconds  = 30,             // 0 = use global default
    BypassCache      = false,
    CaseSensitive    = false
}
```

---

## SearchResult Response Shape

```json
{
  "totalCount": 42,
  "totalPages": 3,
  "page": 1,
  "pageSize": 20,
  "hasNextPage": true,
  "hasPreviousPage": false,
  "elapsed": "00:00:00.0124500",
  "strategyUsed": "fuzzy",
  "fromCache": false,
  "hits": [
    {
      "entity": { "id": 1, "name": "Amoxicillin 500mg", "sku": "AMX-500" },
      "score": 0.87,
      "matchedField": "Name",
      "matchType": "fuzzy",
      "matchedValue": "Amoxicillin 500mg"
    }
  ]
}
```

---

## Scoped Query Factory

Restrict search to a subset of rows (tenant isolation, category filter, soft-delete):

```csharp
var result = await _search.SearchAsync<Product>(
    new SearchOptions { Query = "500mg", Fields = ["Name"] },
    queryFactory: db => db.Products
        .Where(p => p.TenantId == currentTenantId && !p.IsDeleted)
        .Include(p => p.Category)
);
```

---

## Field Boosts

Boosts multiply the base relevance score for matches in that field:

```csharp
FieldBoosts = {
    ["Name"]        = 3.0,   // exact name match scores 3× higher
    ["Sku"]         = 2.0,   // SKU match scores 2× higher
    ["Description"] = 0.5    // description match scores 0.5×
}
```

---

## Caching

Results are cached using `IMemoryCache` (or `IDistributedCache` when wired manually):

```csharp
// Global TTL via AddSmartSearch options
o.DefaultCacheTtlSeconds = 60;

// Per-request TTL override
new SearchOptions { CacheTtlSeconds = 300 }

// Skip cache for admin / debug calls
new SearchOptions { BypassCache = true }

// Disable globally (e.g. integration tests)
o.DisableCache = true;
```

---

## Custom Profiler (OpenTelemetry / AppInsights)

```csharp
// Implement ISearchProfiler
public class OpenTelemetrySearchProfiler : ISearchProfiler
{
    private static readonly Histogram<double> _searchDuration =
        Meter.CreateHistogram<double>("smartsearch.duration.ms");

    public void OnSearchCompleted(SearchProfileEntry entry)
    {
        _searchDuration.Record(
            entry.Elapsed.TotalMilliseconds,
            new TagList
            {
                { "entity",   entry.EntityType },
                { "strategy", entry.Strategy   },
                { "cache",    entry.FromCache   }
            });
    }
}

// Register (after AddSmartSearch)
builder.Services.UseSearchProfiler<OpenTelemetrySearchProfiler>();
```

---

## Custom Strategy

```csharp
public class ElasticSearchStrategy : ISearchStrategy
{
    public string Name => "elasticsearch";

    public async Task<IEnumerable<SearchHit<TEntity>>> SearchAsync<TEntity>(
        IQueryable<TEntity> source, string query,
        IReadOnlyList<FieldDescriptor> fields,
        SearchOptions options, CancellationToken ct)
        where TEntity : class
    {
        // call Elasticsearch, return SearchHit<TEntity> list
    }
}

// Register
builder.Services.AddSearchStrategy<ElasticSearchStrategy>();
```

---

## Database Index Recommendations

For optimal performance on 10M+ rows:

### SQL Server

```sql
-- Standard B-tree index for prefix / exact search
CREATE INDEX IX_Products_Name ON Products (Name);
CREATE INDEX IX_Products_Name_Sku ON Products (Name, Sku);

-- Full-text catalog (required for SqlServer provider)
CREATE FULLTEXT CATALOG ProductsCatalog AS DEFAULT;
CREATE FULLTEXT INDEX ON Products (Name, Description)
    KEY INDEX PK_Products ON ProductsCatalog;
```

### PostgreSQL

```sql
-- pg_trgm extension + GIN index for trigram fuzzy + ILike
CREATE EXTENSION IF NOT EXISTS pg_trgm;
CREATE INDEX IX_Products_Name_Trgm ON Products USING GIN (Name gin_trgm_ops);
CREATE INDEX IX_Products_Desc_Trgm ON Products USING GIN ("Description" gin_trgm_ops);

-- Standard btree for prefix
CREATE INDEX IX_Products_Name_Btree ON Products (Name text_pattern_ops);
```

---

## Performance Design at 10M+ Rows

| Layer | Technique | Effect |
|---|---|---|
| SQL prefilter | `LIKE 'term%'` pushes work to DB index | Avoids full table scan |
| Candidate cap | `.Take(10_000)` before in-memory scoring | Bounds memory use |
| `AsNoTracking` | EF tracking disabled on all queries | ~30% faster reads |
| Rolling DP array | Levenshtein uses `O(n)` space (not `O(m×n)`) | Lower memory per call |
| Result cache | `IMemoryCache` keyed on `(entity, query, mode, page)` | Eliminates repeat DB hits |
| Field boost post-processing | Boosts applied after DB fetch (not in SQL) | No SQL complexity |

---

## Project Structure

```
SmartSearch/
├── src/
│   ├── SmartSearch.EFCore/
│   │   ├── Core/
│   │   │   ├── SearchOptions.cs          — Options model + SearchMode enum
│   │   │   ├── SearchResult.cs           — SearchResult<T> + SearchHit<T>
│   │   │   ├── FieldDescriptor.cs        — Property metadata + reflection helpers
│   │   │   ├── ISearchStrategy.cs        — Strategy contract
│   │   │   └── ExpressionBuilder.cs      — EF-translatable LINQ predicates
│   │   ├── Strategies/
│   │   │   ├── ExactMatchStrategy.cs     — Full equality + substring (LIKE '%q%')
│   │   │   ├── PrefixMatchStrategy.cs    — Starts-with (LIKE 'q%')
│   │   │   ├── FuzzyMatchStrategy.cs     — Levenshtein + prefix prefilter
│   │   │   └── FullTextStrategy.cs       — Base FTS (falls back to prefix)
│   │   ├── Ranking/
│   │   │   └── RelevanceRanker.cs        — Dedup, boost, paginate
│   │   ├── Services/
│   │   │   └── SmartSearchService.cs     — Main service (inject this)
│   │   ├── Extensions/
│   │   │   ├── ServiceCollectionExtensions.cs — DI registration
│   │   │   └── QueryableExtensions.cs    — .SmartSearchAsync() on IQueryable
│   │   ├── Caching/                      — Cache key strategy
│   │   ├── Profiling/
│   │   │   ├── ISearchProfiler.cs        — Profiler contract
│   │   │   └── LoggingSearchProfiler.cs  — Default ILogger profiler
│   │   └── Configuration/
│   │       └── SmartSearchOptions.cs     — Global defaults
│   ├── SmartSearch.EFCore.SqlServer/     — SQL Server CONTAINS provider
│   └── SmartSearch.EFCore.PostgreSQL/    — PostgreSQL pg_trgm provider
├── tests/
│   └── SmartSearch.EFCore.Tests/
│       ├── Unit/
│       │   ├── StrategyTests.cs          — 15 unit tests for all strategies
│       │   └── RelevanceRankerTests.cs   — 5 unit tests for ranking
│       └── Integration/
│           ├── SmartSearchServiceTests.cs — 14 integration tests (InMemory DB)
│           └── QueryableExtensionTests.cs — 4 extension method tests
└── samples/
    └── SmartSearch.Sample/
        └── Program.cs                    — Minimal API with 3 search endpoints
```

---

## Running Tests

```bash
dotnet test tests/SmartSearch.EFCore.Tests/ --logger "console;verbosity=normal"
```

Expected output: **38 tests, all passing**.

---

## License

MIT
