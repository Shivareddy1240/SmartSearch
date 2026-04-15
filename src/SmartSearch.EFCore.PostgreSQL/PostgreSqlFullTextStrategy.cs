using Microsoft.EntityFrameworkCore;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Strategies;

namespace SmartSearch.EFCore.PostgreSQL;

/// <summary>
/// Full-text search strategy for PostgreSQL using ILike and trigram similarity.
/// Requires: <c>CREATE EXTENSION IF NOT EXISTS pg_trgm;</c>
/// and a GIN index: <c>CREATE INDEX ... USING GIN (Name gin_trgm_ops);</c>
/// </summary>
public sealed class PostgreSqlFullTextStrategy : FullTextStrategy
{
    private readonly double _similarityThreshold;

    /// <summary>
    /// Creates a new instance.
    /// </summary>
    /// <param name="similarityThreshold">Minimum trigram similarity score (0-1). Default 0.3.</param>
    public PostgreSqlFullTextStrategy(double similarityThreshold = 0.3)
    {
        _similarityThreshold = Math.Clamp(similarityThreshold, 0.1, 1.0);
    }

    /// <inheritdoc/>
    public override string Name => "fulltext-postgresql";

    /// <inheritdoc/>
    public override async Task<IEnumerable<SearchHit<TEntity>>> SearchAsync<TEntity>(
        IQueryable<TEntity> source,
        string query,
        IReadOnlyList<FieldDescriptor> fields,
        SearchOptions options,
        CancellationToken ct = default)
        where TEntity : class
    {
        var pattern = $"%{query.Trim()}%";
        var results = new List<SearchHit<TEntity>>();

        foreach (var field in fields)
        {
            try
            {
                var fieldName = field.Name;
                var filtered  = source.Where(e =>
                    EF.Functions.ILike(EF.Property<string>(e, fieldName), pattern));

                var hits = await filtered.Take(options.CandidateCap).ToListAsync(ct);

                results.AddRange(hits
                    .Select(entity =>
                    {
                        var val   = field.ValueAccessor(entity!) ?? string.Empty;
                        var score = ComputeTrigramSimilarity(
                                        query.ToLowerInvariant(), val.ToLowerInvariant())
                                    * field.DefaultBoost;

                        return new SearchHit<TEntity>
                        {
                            Entity       = entity,
                            Score        = score,
                            MatchedField = field.Name,
                            MatchType    = Name,
                            MatchedValue = val
                        };
                    })
                    .Where(h => h.Score >= _similarityThreshold));
            }
            catch (InvalidOperationException)
            {
                // Extension or index not available — skip field
            }
        }

        return results.Count > 0
            ? results
            : await base.SearchAsync(source, query, fields, options, ct);
    }

    // -------------------------------------------------------------------------
    // In-memory trigram similarity approximation
    // -------------------------------------------------------------------------

    private static double ComputeTrigramSimilarity(string s, string t)
    {
        if (s.Length < 2 || t.Length < 2) return 0;
        var sg           = GetTrigrams(s);
        var tg           = GetTrigrams(t);
        var intersection = sg.Intersect(tg).Count();
        var union        = sg.Union(tg).Count();
        return union == 0 ? 0 : (double)intersection / union;
    }

    private static HashSet<string> GetTrigrams(string s)
    {
        var padded = "  " + s + " ";
        var result = new HashSet<string>();
        for (int i = 0; i < padded.Length - 2; i++)
            result.Add(padded.Substring(i, 3));
        return result;
    }
}
