using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartSearch.EFCore.Configuration;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Profiling;
using SmartSearch.EFCore.Services;
using SmartSearch.EFCore.Strategies;

namespace SmartSearch.EFCore.Extensions;

/// <summary>
/// Extension methods for registering SmartSearch services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers all SmartSearch services for <typeparamref name="TContext"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddSmartSearch&lt;AppDbContext&gt;(o =>
    /// {
    ///     o.FuzzyMaxDistance       = 2;
    ///     o.DefaultCacheTtlSeconds = 60;
    /// });
    /// </code>
    /// </example>
    public static IServiceCollection AddSmartSearch<TContext>(
        this IServiceCollection services,
        Action<SmartSearchOptions>? configure = null)
        where TContext : DbContext
    {
        var opts = new SmartSearchOptions();
        configure?.Invoke(opts);

        services.Configure<SmartSearchOptions>(o =>
        {
            o.DefaultCacheTtlSeconds = opts.DefaultCacheTtlSeconds;
            o.DefaultCandidateCap = opts.DefaultCandidateCap;
            o.FuzzyMaxDistance = opts.FuzzyMaxDistance;
            o.DisableCache = opts.DisableCache;
            o.EnableLoggingProfiler = opts.EnableLoggingProfiler;
        });

        services.AddMemoryCache();

        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISearchStrategy, ExactMatchStrategy>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISearchStrategy, PrefixMatchStrategy>());
        // Use the generic overload that records the concrete implementation type
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISearchStrategy, FuzzyMatchStrategy>(
            _ => new FuzzyMatchStrategy(opts.FuzzyMaxDistance)));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISearchStrategy, FullTextStrategy>());

        if (opts.EnableLoggingProfiler)
            services.TryAddSingleton<ISearchProfiler, LoggingSearchProfiler>();

        services.AddScoped<SmartSearchService<TContext>>();

        return services;
    }

    /// <summary>
    /// Replaces the default <see cref="ISearchProfiler"/> with a custom implementation.
    /// Call after <see cref="AddSmartSearch{TContext}"/>.
    /// </summary>
    public static IServiceCollection UseSearchProfiler<TProfiler>(
        this IServiceCollection services)
        where TProfiler : class, ISearchProfiler
    {
        services.Replace(ServiceDescriptor.Singleton<ISearchProfiler, TProfiler>());
        return services;
    }

    /// <summary>
    /// Adds a custom <see cref="ISearchStrategy"/> to the pipeline.
    /// Call after <see cref="AddSmartSearch{TContext}"/>.
    /// </summary>
    public static IServiceCollection AddSearchStrategy<TStrategy>(
        this IServiceCollection services)
        where TStrategy : class, ISearchStrategy
    {
        services.AddScoped<ISearchStrategy, TStrategy>();
        return services;
    }
}
