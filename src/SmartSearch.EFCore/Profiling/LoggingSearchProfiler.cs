using Microsoft.Extensions.Logging;

namespace SmartSearch.EFCore.Profiling;

/// <summary>
/// Default <see cref="ISearchProfiler"/> that writes timing info to <see cref="ILogger"/>.
/// Replace with an OpenTelemetry or Application Insights implementation in production.
/// </summary>
public sealed class LoggingSearchProfiler : ISearchProfiler
{
    private readonly ILogger<LoggingSearchProfiler> _logger;

    /// <summary>Creates a new instance with the given logger.</summary>
    public LoggingSearchProfiler(ILogger<LoggingSearchProfiler> logger)
        => _logger = logger;

    /// <inheritdoc/>
    public void OnSearchCompleted(SearchProfileEntry entry)
    {
        if (entry.FromCache)
        {
            _logger.LogDebug(
                "[SmartSearch] {Entity} '{Query}' => cache hit ({Hits}/{Total} hits)",
                entry.EntityType, entry.Query, entry.HitCount, entry.TotalCount);
        }
        else
        {
            _logger.LogInformation(
                "[SmartSearch] {Entity} '{Query}' via {Strategy} => {Hits}/{Total} hits in {Ms}ms",
                entry.EntityType, entry.Query, entry.Strategy,
                entry.HitCount, entry.TotalCount,
                entry.Elapsed.TotalMilliseconds.ToString("F1"));
        }
    }
}
