using Microsoft.EntityFrameworkCore;
using SmartSearch.EFCore.Core;

namespace SmartSearch.EFCore.Strategies;

/// <summary>
/// Searches by full equality and substring containment.
/// Pushes a LIKE '%term%' filter to the database, then scores
/// in-memory: exact match = 1.0, substring match = 0.6.
/// </summary>
public sealed class ExactMatchStrategy : ISearchStrategy
{
    /// <inheritdoc/>
    public string Name => "exact";

    /// <inheritdoc/>
    public async Task<IEnumerable<SearchHit<TEntity>>> SearchAsync<TEntity>(
        IQueryable<TEntity> source,
        string query,
        IReadOnlyList<FieldDescriptor> fields,
        SearchOptions options,
        CancellationToken ct = default)
        where TEntity : class
    {
        var compQuery  = options.CaseSensitive ? query.Trim() : query.Trim().ToLowerInvariant();
        var fieldNames = fields.Select(f => f.Name).ToList();

        var predicate  = ExpressionBuilder.ContainsAny<TEntity>(fieldNames, compQuery);
        var candidates = await source
            .Where(predicate)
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

                double score;
                if (val == compQuery)
                    score = 1.0 * field.DefaultBoost;
                else if (val.Contains(compQuery))
                    score = 0.6 * field.DefaultBoost;
                else
                    continue;

                if (best == null || score > best.Score)
                {
                    best = new SearchHit<TEntity>
                    {
                        Entity       = entity,
                        Score        = score,
                        MatchedField = field.Name,
                        MatchType    = Name,
                        MatchedValue = raw
                    };
                }
            }

            if (best != null) results.Add(best);
        }

        return results;
    }
}
