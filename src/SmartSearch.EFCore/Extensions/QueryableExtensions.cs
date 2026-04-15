using Microsoft.EntityFrameworkCore;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Ranking;
using SmartSearch.EFCore.Strategies;

namespace SmartSearch.EFCore.Extensions;

/// <summary>
/// Fluent extension methods on <see cref="IQueryable{T}"/> for one-shot searches
/// without registering the full DI pipeline (useful in tests and scripts).
/// </summary>
public static class QueryableExtensions
{
    /// <summary>
    /// Performs a smart search directly on an <see cref="IQueryable{TEntity}"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// var results = await db.Products.SmartSearchAsync("amoxacillin",
    ///     fields: ["Name", "Sku"], page: 1, pageSize: 20);
    /// </code>
    /// </example>
    public static async Task<SearchResult<TEntity>> SmartSearchAsync<TEntity>(
        this IQueryable<TEntity> source,
        string query,
        IEnumerable<string>? fields = null,
        Dictionary<string, double>? fieldBoosts = null,
        SearchMode mode = SearchMode.Auto,
        int page = 1,
        int pageSize = 20,
        double minScore = 0.0,
        int candidateCap = 10_000,
        CancellationToken ct = default)
        where TEntity : class
    {
        var options = new SearchOptions
        {
            Query        = query,
            Fields       = fields?.ToList() ?? [],
            FieldBoosts  = fieldBoosts ?? [],
            Mode         = mode,
            Page         = page,
            PageSize     = pageSize,
            MinScore     = minScore,
            CandidateCap = candidateCap,
            BypassCache  = true
        };

        options.Validate();

        var fieldDescriptors = options.Fields.Count > 0
            ? FieldDescriptor.Resolve<TEntity>(options.Fields, options.FieldBoosts)
            : FieldDescriptor.DiscoverAll<TEntity>().ToList();

        var effectiveMode = mode == SearchMode.Auto
            ? (query.Trim().Length <= 2 ? SearchMode.Prefix : SearchMode.Fuzzy)
            : mode;

        ISearchStrategy strategy = effectiveMode switch
        {
            SearchMode.Exact    => new ExactMatchStrategy(),
            SearchMode.Prefix   => new PrefixMatchStrategy(),
            SearchMode.FullText => new FullTextStrategy(),
            _                   => new FuzzyMatchStrategy()
        };

        var start   = DateTime.UtcNow;
        var hits    = await strategy.SearchAsync(source.AsNoTracking(), query, fieldDescriptors, options, ct);
        var elapsed = DateTime.UtcNow - start;

        return RelevanceRanker.Rank(hits, options, strategy.Name, elapsed);
    }
}
