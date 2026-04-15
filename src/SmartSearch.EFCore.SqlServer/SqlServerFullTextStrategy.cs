using Microsoft.EntityFrameworkCore;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Strategies;

namespace SmartSearch.EFCore.SqlServer;

/// <summary>
/// Full-text search strategy for SQL Server using EF.Functions.Contains().
/// Requires a Full-Text Index on the searched column.
/// Falls back to <see cref="PrefixMatchStrategy"/> for very short queries.
/// </summary>
public sealed class SqlServerFullTextStrategy : FullTextStrategy
{
    /// <inheritdoc/>
    public override string Name => "fulltext-sqlserver";

    /// <inheritdoc/>
    public override async Task<IEnumerable<SearchHit<TEntity>>> SearchAsync<TEntity>(
        IQueryable<TEntity> source,
        string query,
        IReadOnlyList<FieldDescriptor> fields,
        SearchOptions options,
        CancellationToken ct = default)
        where TEntity : class
    {
        if (query.Trim().Length < 2)
            return await base.SearchAsync(source, query, fields, options, ct);

        var results  = new List<SearchHit<TEntity>>();
        var ftsQuery = BuildFtsQuery(query);

        foreach (var field in fields)
        {
            try
            {
                var fieldName = field.Name;
                var filtered  = source.Where(e =>
                    EF.Functions.Contains(EF.Property<string>(e, fieldName), ftsQuery));

                var hits = await filtered.Take(options.CandidateCap).ToListAsync(ct);

                results.AddRange(hits.Select(entity => new SearchHit<TEntity>
                {
                    Entity       = entity,
                    Score        = 0.95 * field.DefaultBoost,
                    MatchedField = field.Name,
                    MatchType    = Name,
                    MatchedValue = field.ValueAccessor(entity!) ?? string.Empty
                }));
            }
            catch (InvalidOperationException)
            {
                // Column has no FTS index — skip silently for this field
            }
        }

        return results.Count > 0
            ? results
            : await base.SearchAsync(source, query, fields, options, ct);
    }

    /// <summary>
    /// Converts user input into a SQL Server FTS predicate.
    /// "amox" becomes <c>"amox*"</c>; "amox 500" becomes <c>"amox*" AND "500*"</c>.
    /// </summary>
    private static string BuildFtsQuery(string query)
    {
        var tokens = query
            .Trim()
            .Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Select(t => $"\"{t}*\"");
        return string.Join(" AND ", tokens);
    }
}
