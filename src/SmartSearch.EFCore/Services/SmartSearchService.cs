using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartSearch.EFCore.Configuration;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Profiling;
using SmartSearch.EFCore.Ranking;
using SmartSearch.EFCore.Strategies;

namespace SmartSearch.EFCore.Services;

/// <summary>
/// The primary search service. Inject this into controllers or application services.
/// </summary>
/// <typeparam name="TContext">Your application's <see cref="DbContext"/>.</typeparam>
public sealed class SmartSearchService<TContext> where TContext : DbContext
{
    private readonly TContext _db;
    private readonly IMemoryCache _cache;
    private readonly IEnumerable<ISearchStrategy> _strategies;
    private readonly ISearchProfiler? _profiler;
    private readonly SmartSearchOptions _globalOptions;
    private readonly ILogger<SmartSearchService<TContext>> _logger;

    /// <summary>Creates a new <see cref="SmartSearchService{TContext}"/> with required dependencies.</summary>
    public SmartSearchService(
        TContext db,
        IMemoryCache cache,
        IEnumerable<ISearchStrategy> strategies,
        IOptions<SmartSearchOptions> globalOptions,
        ILogger<SmartSearchService<TContext>> logger,
        ISearchProfiler? profiler = null)
    {
        _db            = db;
        _cache         = cache;
        _strategies    = strategies;
        _profiler      = profiler;
        _globalOptions = globalOptions.Value;
        _logger        = logger;
    }

    // =========================================================================
    // Public API
    // =========================================================================

    /// <summary>
    /// Executes a search against <typeparamref name="TEntity"/>.
    /// </summary>
    /// <param name="options">Search parameters.</param>
    /// <param name="queryFactory">
    /// Optional delegate to customise the base query (add .Include(), tenant filters, etc.).
    /// When null, uses <c>dbContext.Set&lt;TEntity&gt;().AsNoTracking()</c>.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    public async Task<SearchResult<TEntity>> SearchAsync<TEntity>(
        SearchOptions options,
        Func<TContext, IQueryable<TEntity>>? queryFactory = null,
        CancellationToken ct = default)
        where TEntity : class
    {
        options.Validate();
        ApplyGlobalDefaults(options);

        var entityName = typeof(TEntity).Name;
        var cacheKey   = BuildCacheKey<TEntity>(options);

        // Cache read
        if (!options.BypassCache && !_globalOptions.DisableCache
            && _cache.TryGetValue(cacheKey, out SearchResult<TEntity>? cached))
        {
            _profiler?.OnSearchCompleted(new SearchProfileEntry
            {
                EntityType = entityName,
                Query      = options.Query,
                Strategy   = cached!.StrategyUsed,
                FromCache  = true,
                Elapsed    = cached.Elapsed,
                HitCount   = cached.Hits.Count,
                TotalCount = cached.TotalCount
            });

            return cached! with { FromCache = true };
        }

        var sw = Stopwatch.StartNew();

        // Resolve fields
        var fields = options.Fields.Count > 0
            ? FieldDescriptor.Resolve<TEntity>(options.Fields, options.FieldBoosts)
            : FieldDescriptor.DiscoverAll<TEntity>().ToList();

        if (fields.Count == 0)
        {
            _logger.LogWarning("[SmartSearch] No searchable string properties found on {Entity}.", entityName);
            return SearchResult<TEntity>.Empty(options.Page, options.PageSize);
        }

        // Build source query
        var source = queryFactory != null
            ? queryFactory(_db)
            : _db.Set<TEntity>().AsNoTracking();

        // Select and execute strategy
        var strategy = SelectStrategy(options);

        IEnumerable<SearchHit<TEntity>> hits;
        try
        {
            hits = await strategy.SearchAsync(source, options.Query, fields, options, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[SmartSearch] Strategy '{Strategy}' failed for '{Entity}' with query '{Query}'.",
                strategy.Name, entityName, options.Query);
            throw;
        }

        sw.Stop();

        // Rank, deduplicate, paginate
        var result = RelevanceRanker.Rank(hits, options, strategy.Name, sw.Elapsed);

        // Cache write
        if (!options.BypassCache && !_globalOptions.DisableCache)
        {
            var ttl = options.CacheTtlSeconds > 0
                ? TimeSpan.FromSeconds(options.CacheTtlSeconds)
                : TimeSpan.FromSeconds(_globalOptions.DefaultCacheTtlSeconds);

            _cache.Set(cacheKey, result, ttl);
        }

        // Profile
        _profiler?.OnSearchCompleted(new SearchProfileEntry
        {
            EntityType = entityName,
            Query      = options.Query,
            Strategy   = strategy.Name,
            FromCache  = false,
            Elapsed    = sw.Elapsed,
            HitCount   = result.Hits.Count,
            TotalCount = result.TotalCount
        });

        return result;
    }

    /// <summary>
    /// Convenience overload using a fluent action to configure options.
    /// </summary>
    public Task<SearchResult<TEntity>> SearchAsync<TEntity>(
        Action<SearchOptions> configure,
        Func<TContext, IQueryable<TEntity>>? queryFactory = null,
        CancellationToken ct = default)
        where TEntity : class
    {
        var opts = new SearchOptions();
        configure(opts);
        return SearchAsync(opts, queryFactory, ct);
    }

    // =========================================================================
    // Internals
    // =========================================================================

    private ISearchStrategy SelectStrategy(SearchOptions options)
    {
        var target = options.Mode == SearchMode.Auto
            ? (options.Query.Trim().Length <= 2 ? SearchMode.Prefix : SearchMode.Fuzzy)
            : options.Mode;

        var name = target switch
        {
            SearchMode.Exact    => "exact",
            SearchMode.Prefix   => "prefix",
            SearchMode.Fuzzy    => "fuzzy",
            SearchMode.FullText => "fulltext",
            _                   => "fuzzy"
        };

        return _strategies.FirstOrDefault(s => s.Name == name)
               ?? _strategies.First();
    }

    private void ApplyGlobalDefaults(SearchOptions options)
    {
        if (options.CandidateCap == 10_000 && _globalOptions.DefaultCandidateCap != 10_000)
            options.CandidateCap = _globalOptions.DefaultCandidateCap;
    }

    private static string BuildCacheKey<TEntity>(SearchOptions options) =>
        $"ss:{typeof(TEntity).Name}:{options.Query.ToLowerInvariant()}" +
        $":{options.Mode}:{options.Page}:{options.PageSize}" +
        $":{string.Join(",", options.Fields.OrderBy(f => f))}";
}
