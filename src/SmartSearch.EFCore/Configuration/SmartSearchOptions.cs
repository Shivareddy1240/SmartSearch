namespace SmartSearch.EFCore.Configuration;

/// <summary>
/// Global defaults for all searches executed through <c>SmartSearchService</c>.
/// Configured via <c>services.AddSmartSearch(o => { ... })</c>.
/// </summary>
public sealed class SmartSearchOptions
{
    /// <summary>
    /// Default cache TTL in seconds applied to every search result.
    /// Individual requests can override this via <see cref="Core.SearchOptions.CacheTtlSeconds"/>.
    /// Default 30 seconds.
    /// </summary>
    public int DefaultCacheTtlSeconds { get; set; } = 30;

    /// <summary>
    /// Default candidate cap (max rows fetched from DB before in-memory scoring).
    /// Default 10,000.
    /// </summary>
    public int DefaultCandidateCap { get; set; } = 10_000;

    /// <summary>
    /// Default maximum Levenshtein edit distance for fuzzy matching.
    /// Default 2.
    /// </summary>
    public int FuzzyMaxDistance { get; set; } = 2;

    /// <summary>
    /// When <c>true</c>, caching is disabled globally. Useful for integration test environments.
    /// </summary>
    public bool DisableCache { get; set; } = false;

    /// <summary>
    /// When <c>true</c>, registers the <c>LoggingSearchProfiler</c> to emit timing logs.
    /// Default <c>true</c>.
    /// </summary>
    public bool EnableLoggingProfiler { get; set; } = true;
}
