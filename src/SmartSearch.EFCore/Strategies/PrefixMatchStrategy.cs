using Microsoft.EntityFrameworkCore;
using SmartSearch.EFCore.Core;

namespace SmartSearch.EFCore.Strategies;

/// <summary>
/// Index-friendly starts-with search. Pushes LIKE 'term%' to SQL
/// (which can use a B-tree index), then scores:
/// full prefix = 0.9, token prefix = 0.7.
/// </summary>
public sealed class PrefixMatchStrategy : ISearchStrategy
{
    /// <inheritdoc/>
    public string Name => "prefix";

    /// <inheritdoc/>
    public async Task<IEnumerable<SearchHit<TEntity>>> SearchAsync<TEntity>(
        IQueryable<TEntity> source,
        string query,
        IReadOnlyList<FieldDescriptor> fields,
        SearchOptions options,
        CancellationToken ct = default)
        where TEntity : class
    {
        var compQuery = options.CaseSensitive ? query.Trim() : query.Trim().ToLowerInvariant();
        var fieldNames = fields.Select(f => f.Name).ToList();

        // Include both full-field starts-with (index-friendly) and contains (so token prefixes like "75" are candidates).
        var startsPredicate = ExpressionBuilder.StartsWithAny<TEntity>(fieldNames, compQuery);
        var containsPredicate = ExpressionBuilder.ContainsAny<TEntity>(fieldNames, compQuery);

        var candidates = await source
            .Where(startsPredicate)
            .Union(source.Where(containsPredicate))
            .Take(options.CandidateCap)
            .ToListAsync(ct);

        var results = new List<SearchHit<TEntity>>();

        foreach (var entity in candidates)
        {
            SearchHit<TEntity>? best = null;

            foreach (var field in fields)
            {
                var raw = field.ValueAccessor(entity!);
                if (raw == null) continue;

                var val = options.CaseSensitive ? raw : raw.ToLowerInvariant();
                double score = 0;

                if (val.StartsWith(compQuery, StringComparison.Ordinal))
                {
                    score = 0.9 * field.DefaultBoost;
                }
                else
                {
                    var tokens = val.Split([' ', '-', '_', '/'], StringSplitOptions.RemoveEmptyEntries);
                    if (tokens.Any(t => t.StartsWith(compQuery, StringComparison.Ordinal)))
                        score = 0.7 * field.DefaultBoost;
                }

                if (score > 0 && (best == null || score > best.Score))
                {
                    best = new SearchHit<TEntity>
                    {
                        Entity = entity,
                        Score = score,
                        MatchedField = field.Name,
                        MatchType = Name,
                        MatchedValue = raw
                    };
                }
            }

            if (best != null) results.Add(best);
        }

        return results;
    }
}
