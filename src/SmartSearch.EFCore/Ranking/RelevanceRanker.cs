using SmartSearch.EFCore.Core;

namespace SmartSearch.EFCore.Ranking;

/// <summary>
/// Takes raw, unranked hits from a strategy and produces a paged, ranked
/// <see cref="SearchResult{T}"/> with deduplication and field boost application.
/// </summary>
public static class RelevanceRanker
{
    /// <summary>
    /// Applies per-request field boosts, deduplicates (keeping the hit with the
    /// highest boosted score per entity), filters by <see cref="SearchOptions.MinScore"/>,
    /// and paginates.
    /// </summary>
    public static SearchResult<TEntity> Rank<TEntity>(
        IEnumerable<SearchHit<TEntity>> raw,
        SearchOptions options,
        string strategyName,
        TimeSpan elapsed,
        bool fromCache = false)
    {
        // Apply per-request field boosts on top of the strategy base score
        var boosted = raw.Select(hit =>
        {
            var boost = options.FieldBoosts.TryGetValue(hit.MatchedField, out var b) ? b : 1.0;
            return hit with { Score = hit.Score * boost };
        });

        // Deduplicate — keep best score per entity reference
        var deduped = boosted
            .GroupBy(h => h.Entity, ReferenceEqualityComparer.Instance)
            .Select(g => g.MaxBy(h => h.Score)!)
            .Where(h => h.Score >= options.MinScore)
            .OrderByDescending(h => h.Score)
            .ToList();

        var totalCount = deduped.Count;

        var page = deduped
            .Skip((options.Page - 1) * options.PageSize)
            .Take(options.PageSize)
            .ToList();

        return new SearchResult<TEntity>
        {
            Hits         = page,
            TotalCount   = totalCount,
            Page         = options.Page,
            PageSize     = options.PageSize,
            Elapsed      = elapsed,
            StrategyUsed = strategyName,
            FromCache    = fromCache
        };
    }
}
