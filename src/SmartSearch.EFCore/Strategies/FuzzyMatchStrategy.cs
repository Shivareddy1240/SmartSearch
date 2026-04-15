using Microsoft.EntityFrameworkCore;
using SmartSearch.EFCore.Core;

namespace SmartSearch.EFCore.Strategies;

/// <summary>
/// Fuzzy (approximate) search using Levenshtein edit distance.
/// 1. Prefilter in SQL with a 2-char prefix LIKE to allow index usage.
/// 2. Split each candidate field value into tokens.
/// 3. Compute Levenshtein distance between the query and each token.
/// 4. Score = 1 - (distance / (maxDistance + 1)), boosted by field weight.
/// </summary>
public sealed class FuzzyMatchStrategy : ISearchStrategy
{
    private readonly int _maxDistance;

    /// <inheritdoc/>
    public string Name => "fuzzy";

    /// <summary>
    /// Creates a new instance.
    /// </summary>
    /// <param name="maxDistance">
    /// Maximum edit distance to treat as a match. Default 2 handles single
    /// typos and minor misspellings ("amoxacillin" to "amoxicillin").
    /// </param>
    public FuzzyMatchStrategy(int maxDistance = 2)
    {
        _maxDistance = Math.Max(1, maxDistance);
    }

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

        // Prefilter: 2-char prefix pushed to SQL for index use
        var prefix    = compQuery.Length >= 2 ? compQuery[..2] : compQuery;
        var predicate = ExpressionBuilder.StartsWithAny<TEntity>(fieldNames, prefix);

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

                var val    = options.CaseSensitive ? raw : raw.ToLowerInvariant();
                var tokens = val.Split([' ', '-', '_', '/', ','],
                    StringSplitOptions.RemoveEmptyEntries);

                foreach (var token in tokens)
                {
                    var dist = LevenshteinDistance(compQuery, token);
                    if (dist > _maxDistance) continue;

                    var score = Math.Max(0.0, 1.0 - (dist / (double)(_maxDistance + 1)))
                                * field.DefaultBoost;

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
            }

            if (best != null) results.Add(best);
        }

        return results;
    }

    // -------------------------------------------------------------------------
    // Levenshtein distance — O(m x n) rolling-array DP
    // -------------------------------------------------------------------------

    /// <summary>Computes the Levenshtein edit distance between two strings.</summary>
    public static int LevenshteinDistance(string s, string t)
    {
        if (s.Length == 0) return t.Length;
        if (t.Length == 0) return s.Length;
        if (s == t)        return 0;

        if (Math.Abs(s.Length - t.Length) > 4) return int.MaxValue;

        int m    = s.Length, n = t.Length;
        var prev = new int[n + 1];
        var curr = new int[n + 1];

        for (int j = 0; j <= n; j++) prev[j] = j;

        for (int i = 1; i <= m; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= n; j++)
            {
                var cost = s[i - 1] == t[j - 1] ? 0 : 1;
                curr[j]  = Math.Min(curr[j - 1] + 1,
                           Math.Min(prev[j] + 1, prev[j - 1] + cost));
            }
            (prev, curr) = (curr, prev);
        }

        return prev[n];
    }
}
