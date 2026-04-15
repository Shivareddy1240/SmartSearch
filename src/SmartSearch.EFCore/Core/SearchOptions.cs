namespace SmartSearch.EFCore.Core;

/// <summary>
/// Controls how <c>SmartSearchService</c> executes a search.
/// </summary>
public sealed class SearchOptions
{
    /// <summary>The raw search term entered by the user.</summary>
    public string Query { get; set; } = string.Empty;

    /// <summary>
    /// Property names on the entity to search. Leave empty to search ALL
    /// string properties discovered via reflection.
    /// </summary>
    public List<string> Fields { get; set; } = [];

    /// <summary>
    /// Per-field relevance multipliers. E.g. <c>{ "Name": 2.5, "Sku": 2.0 }</c>
    /// makes a hit in the Name field count 2.5x more than a hit in a plain field.
    /// </summary>
    public Dictionary<string, double> FieldBoosts { get; set; } = [];

    /// <summary>
    /// Chooses which matching algorithm to use.
    /// <see cref="SearchMode.Auto"/> picks Prefix for short queries (2 chars or fewer),
    /// Fuzzy otherwise.
    /// </summary>
    public SearchMode Mode { get; set; } = SearchMode.Auto;

    /// <summary>1-based page number.</summary>
    public int Page { get; set; } = 1;

    /// <summary>Maximum records per page (default 20, max 200).</summary>
    public int PageSize { get; set; } = 20;

    /// <summary>
    /// Minimum relevance score (0-1). Hits below this threshold are discarded
    /// before pagination.
    /// </summary>
    public double MinScore { get; set; } = 0.0;

    /// <summary>
    /// When <c>true</c> the search is case-sensitive. Default is <c>false</c>
    /// (all comparisons are lowercased in-memory).
    /// </summary>
    public bool CaseSensitive { get; set; } = false;

    /// <summary>
    /// Maximum number of candidate rows pulled from the database for
    /// in-memory strategies (Fuzzy). Prevents loading the entire table.
    /// Default 10,000.
    /// </summary>
    public int CandidateCap { get; set; } = 10_000;

    /// <summary>
    /// When <c>true</c>, caching is skipped for this request.
    /// Useful for admin or debug endpoints.
    /// </summary>
    public bool BypassCache { get; set; } = false;

    /// <summary>
    /// How long in seconds to cache results for this query.
    /// 0 = use the global default configured via <c>SmartSearchOptions</c>.
    /// </summary>
    public int CacheTtlSeconds { get; set; } = 0;

    /// <summary>Validates field values and clamps page size.</summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Query))
            throw new ArgumentException("Query must not be empty.", nameof(Query));

        Page         = Math.Max(1, Page);
        PageSize     = Math.Clamp(PageSize, 1, 200);
        CandidateCap = Math.Max(100, CandidateCap);
        MinScore     = Math.Clamp(MinScore, 0.0, 1.0);
    }
}

/// <summary>Search algorithm to apply.</summary>
public enum SearchMode
{
    /// <summary>
    /// Automatically selects Prefix for 1-2 character queries,
    /// Fuzzy for longer ones.
    /// </summary>
    Auto,

    /// <summary>Full equality and substring match (SQL LIKE '%term%').</summary>
    Exact,

    /// <summary>Starts-with match (SQL LIKE 'term%') — index-friendly.</summary>
    Prefix,

    /// <summary>
    /// Levenshtein distance fuzzy match. Pulls a candidate set via a
    /// prefix prefilter then scores in-memory.
    /// </summary>
    Fuzzy,

    /// <summary>
    /// Provider-specific full-text search (SQL Server CONTAINS / FreeText,
    /// PostgreSQL to_tsvector). Falls back to Prefix when no provider is registered.
    /// </summary>
    FullText
}
