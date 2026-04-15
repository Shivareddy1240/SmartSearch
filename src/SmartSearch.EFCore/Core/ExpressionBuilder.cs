using System.Linq.Expressions;
using System.Reflection;

namespace SmartSearch.EFCore.Core;

/// <summary>
/// Builds EF-Core-translatable LINQ expression predicates for common
/// string search patterns. All predicates use <c>string.Contains</c> or
/// <c>string.StartsWith</c> which EF Core translates to SQL LIKE expressions.
/// </summary>
public static class ExpressionBuilder
{
    private static readonly MethodInfo _toLower =
        typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;

    private static readonly MethodInfo _contains =
        typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;

    private static readonly MethodInfo _startsWith =
        typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!;

    /// <summary>
    /// Builds: <c>e => e.Prop1.ToLower().Contains(term) || e.Prop2.ToLower().Contains(term) || ...</c>
    /// </summary>
    public static Expression<Func<TEntity, bool>> ContainsAny<TEntity>(
        IEnumerable<string> propertyNames, string term)
    {
        var param    = Expression.Parameter(typeof(TEntity), "e");
        var termExpr = Expression.Constant(term.ToLowerInvariant());
        var body     = BuildOrChain(param, propertyNames, termExpr, _contains);
        return Expression.Lambda<Func<TEntity, bool>>(body, param);
    }

    /// <summary>
    /// Builds: <c>e => e.Prop1.ToLower().StartsWith(term) || e.Prop2.ToLower().StartsWith(term) || ...</c>
    /// </summary>
    public static Expression<Func<TEntity, bool>> StartsWithAny<TEntity>(
        IEnumerable<string> propertyNames, string term)
    {
        var param    = Expression.Parameter(typeof(TEntity), "e");
        var termExpr = Expression.Constant(term.ToLowerInvariant());
        var body     = BuildOrChain(param, propertyNames, termExpr, _startsWith);
        return Expression.Lambda<Func<TEntity, bool>>(body, param);
    }

    // -------------------------------------------------------------------------

    private static Expression BuildOrChain(
        ParameterExpression param,
        IEnumerable<string> propertyNames,
        ConstantExpression termExpr,
        MethodInfo stringMethod)
    {
        Expression? body = null;

        foreach (var name in propertyNames)
        {
            var prop = Expression.Property(param, name);
            if (prop.Type != typeof(string)) continue;

            var notNull = Expression.NotEqual(prop, Expression.Constant(null, typeof(string)));
            var lower   = Expression.Call(prop, _toLower);
            var call    = Expression.Call(lower, stringMethod, termExpr);
            var clause  = Expression.AndAlso(notNull, call);

            body = body == null ? clause : Expression.OrElse(body, clause);
        }

        return body ?? Expression.Constant(false);
    }
}
