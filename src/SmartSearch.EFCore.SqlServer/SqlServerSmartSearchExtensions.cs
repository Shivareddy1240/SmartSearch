using Microsoft.Extensions.DependencyInjection;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Strategies;

namespace SmartSearch.EFCore.SqlServer;

/// <summary>
/// Extension methods for wiring up the SQL Server full-text provider.
/// Call after <c>AddSmartSearch&lt;TContext&gt;()</c>.
/// </summary>
public static class SqlServerSmartSearchExtensions
{
    /// <summary>
    /// Replaces the default <see cref="FullTextStrategy"/> with the SQL Server
    /// native <see cref="SqlServerFullTextStrategy"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddSmartSearch&lt;AppDbContext&gt;().UseSqlServerFullText();
    /// </code>
    /// </example>
    public static IServiceCollection UseSqlServerFullText(this IServiceCollection services)
    {
        var descriptor = services.FirstOrDefault(d =>
            d.ServiceType == typeof(ISearchStrategy) &&
            d.ImplementationType == typeof(FullTextStrategy));

        if (descriptor != null) services.Remove(descriptor);

        services.AddScoped<ISearchStrategy, SqlServerFullTextStrategy>();
        return services;
    }
}
