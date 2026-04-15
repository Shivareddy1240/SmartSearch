namespace SmartSearch.EFCore.Profiling;

/// <summary>
/// Receives timing and diagnostic events from <c>SmartSearchService</c>.
/// Implement and register via DI to plug in custom APM or logging.
/// </summary>
public interface ISearchProfiler
{
    /// <summary>
    /// Called after every search completes (whether from cache or live query).
    /// </summary>
    void OnSearchCompleted(SearchProfileEntry entry);
}

/// <summary>Diagnostic data emitted after a search completes.</summary>
public sealed class SearchProfileEntry
{
    /// <summary>Entity type name (e.g. "Product").</summary>
    public string EntityType { get; init; } = string.Empty;

    /// <summary>Raw query term.</summary>
    public string Query { get; init; } = string.Empty;

    /// <summary>Strategy that executed (e.g. "fuzzy", "exact").</summary>
    public string Strategy { get; init; } = string.Empty;

    /// <summary>Whether the result was served from cache.</summary>
    public bool FromCache { get; init; }

    /// <summary>Total wall-clock time for the search.</summary>
    public TimeSpan Elapsed { get; init; }

    /// <summary>Number of hits returned (current page).</summary>
    public int HitCount { get; init; }

    /// <summary>Total matching records (all pages).</summary>
    public int TotalCount { get; init; }

    /// <summary>UTC timestamp when the search was initiated.</summary>
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
}
