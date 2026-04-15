namespace SmartSearch.EFCore.Core;

/// <summary>
/// Contract for a search algorithm. Implementations receive a pre-filtered
/// <see cref="IQueryable{T}"/> and return scored candidate hits.
/// </summary>
public interface ISearchStrategy
{
    /// <summary>Stable identifier used for strategy selection and profiling.</summary>
    string Name { get; }

    /// <summary>
    /// Searches <paramref name="source"/> for records matching <paramref name="query"/>
    /// across the given <paramref name="fields"/>.
    /// </summary>
    /// <typeparam name="TEntity">EF Core entity type.</typeparam>
    /// <param name="source">
    /// Base <see cref="IQueryable{T}"/> (already scoped by the caller — may include
    /// joins, tenant filters, soft-delete filters, etc.).
    /// </param>
    /// <param name="query">Raw search term (already validated, not empty).</param>
    /// <param name="fields">Fields to search and their boost weights.</param>
    /// <param name="options">Full <see cref="SearchOptions"/> for candidate cap etc.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Unranked hits — the caller is responsible for deduplication,
    /// field boost application, and pagination.
    /// </returns>
    Task<IEnumerable<SearchHit<TEntity>>> SearchAsync<TEntity>(
        IQueryable<TEntity> source,
        string query,
        IReadOnlyList<FieldDescriptor> fields,
        SearchOptions options,
        CancellationToken ct = default)
        where TEntity : class;
}
