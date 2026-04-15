namespace SmartSearch.EFCore.Core;

/// <summary>
/// Paged result returned by <c>SmartSearchService</c>.
/// </summary>
/// <typeparam name="T">Entity type.</typeparam>
public sealed record SearchResult<T>
{
    /// <summary>Matched entities for the current page, ordered by relevance.</summary>
    public IReadOnlyList<SearchHit<T>> Hits { get; init; } = [];

    /// <summary>Total matching records across all pages (after MinScore filtering).</summary>
    public int TotalCount { get; init; }

    /// <summary>Current 1-based page number.</summary>
    public int Page { get; init; }

    /// <summary>Requested page size.</summary>
    public int PageSize { get; init; }

    /// <summary>Total number of pages.</summary>
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;

    /// <summary>Whether a next page exists.</summary>
    public bool HasNextPage => Page < TotalPages;

    /// <summary>Whether a previous page exists.</summary>
    public bool HasPreviousPage => Page > 1;

    /// <summary>Wall-clock time spent executing the search.</summary>
    public TimeSpan Elapsed { get; init; }

    /// <summary>Strategy that produced these results (e.g. "exact", "fuzzy", "fulltext").</summary>
    public string StrategyUsed { get; init; } = string.Empty;

    /// <summary>Whether results were served from cache.</summary>
    public bool FromCache { get; init; }

    /// <summary>Returns an empty result set with zero hits.</summary>
    public static SearchResult<T> Empty(int page, int pageSize) => new()
    {
        Hits         = [],
        TotalCount   = 0,
        Page         = page,
        PageSize     = pageSize,
        Elapsed      = TimeSpan.Zero,
        StrategyUsed = "none"
    };
}

/// <summary>A single search hit with its entity and relevance metadata.</summary>
/// <typeparam name="T">Entity type.</typeparam>
public sealed record SearchHit<T>
{
    /// <summary>The matched entity.</summary>
    public T Entity { get; init; } = default!;

    /// <summary>
    /// Relevance score in the range [0, infinity).
    /// Scores above 1 are possible when field boosts are applied.
    /// </summary>
    public double Score { get; init; }

    /// <summary>Property name that produced the best match for this entity.</summary>
    public string MatchedField { get; init; } = string.Empty;

    /// <summary>Strategy that matched this entity ("exact", "prefix", "fuzzy", "fulltext").</summary>
    public string MatchType { get; init; } = string.Empty;

    /// <summary>The field value that was matched (useful for highlighting).</summary>
    public string MatchedValue { get; init; } = string.Empty;
}
