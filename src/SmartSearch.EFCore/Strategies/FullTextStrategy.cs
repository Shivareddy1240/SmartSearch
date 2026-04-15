using SmartSearch.EFCore.Core;

namespace SmartSearch.EFCore.Strategies;

/// <summary>
/// Base full-text strategy. Falls back to <see cref="PrefixMatchStrategy"/>
/// when no provider-specific FTS implementation is registered.
/// Install SmartSearch.EFCore.SqlServer or SmartSearch.EFCore.PostgreSQL
/// to get native full-text search.
/// </summary>
public class FullTextStrategy : ISearchStrategy
{
    private readonly PrefixMatchStrategy _fallback = new();

    /// <inheritdoc/>
    public virtual string Name => "fulltext";

    /// <inheritdoc/>
    public virtual Task<IEnumerable<SearchHit<TEntity>>> SearchAsync<TEntity>(
        IQueryable<TEntity> source,
        string query,
        IReadOnlyList<FieldDescriptor> fields,
        SearchOptions options,
        CancellationToken ct = default)
        where TEntity : class
    {
        return _fallback.SearchAsync(source, query, fields, options, ct);
    }
}
