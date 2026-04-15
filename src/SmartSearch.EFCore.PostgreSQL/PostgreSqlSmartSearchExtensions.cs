using Microsoft.Extensions.DependencyInjection;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Strategies;

namespace SmartSearch.EFCore.PostgreSQL;

/// <summary>
/// Extension methods for wiring up the PostgreSQL full-text provider.
/// Call after <c>AddSmartSearch&lt;TContext&gt;()</c>.
/// </summary>
public static class PostgreSqlSmartSearchExtensions
{
    /// <summary>
    /// Replaces the default <see cref="FullTextStrategy"/> with the
    /// PostgreSQL pg_trgm-based <see cref="PostgreSqlFullTextStrategy"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddSmartSearch&lt;AppDbContext&gt;()
    ///     .UsePostgreSqlFullText(similarityThreshold: 0.3);
    /// </code>
    /// </example>
    public static IServiceCollection UsePostgreSqlFullText(
        this IServiceCollection services,
        double similarityThreshold = 0.3)
    {
        var descriptor = services.FirstOrDefault(d =>
            d.ServiceType == typeof(ISearchStrategy) &&
            d.ImplementationType == typeof(FullTextStrategy));

        if (descriptor != null) services.Remove(descriptor);

        services.AddScoped<ISearchStrategy>(_ =>
            new PostgreSqlFullTextStrategy(similarityThreshold));

        return services;
    }
}
