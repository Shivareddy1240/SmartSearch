using System.Reflection;

namespace SmartSearch.EFCore.Core;

/// <summary>
/// Describes a single searchable property on an entity, including its value
/// accessor and default boost weight.
/// </summary>
public sealed class FieldDescriptor
{
    /// <summary>Property name on the entity (e.g. "Name", "Email").</summary>
    public string Name { get; }

    /// <summary>Compiled accessor that extracts the string value from an entity instance.</summary>
    public Func<object, string?> ValueAccessor { get; }

    /// <summary>
    /// Base boost weight applied when this field matches.
    /// Multiplied by the per-request boost from <see cref="SearchOptions.FieldBoosts"/>
    /// if one is supplied.
    /// </summary>
    public double DefaultBoost { get; }

    /// <summary>
    /// Creates a <see cref="FieldDescriptor"/> with a given name, value accessor, and optional boost.
    /// </summary>
    public FieldDescriptor(string name, Func<object, string?> valueAccessor, double defaultBoost = 1.0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(valueAccessor);

        Name          = name;
        ValueAccessor = valueAccessor;
        DefaultBoost  = defaultBoost > 0 ? defaultBoost : 1.0;
    }

    // -------------------------------------------------------------------------
    // Factory helpers
    // -------------------------------------------------------------------------

    /// <summary>
    /// Builds a <see cref="FieldDescriptor"/> from a <see cref="PropertyInfo"/>
    /// using a pre-compiled getter for maximum throughput.
    /// </summary>
    public static FieldDescriptor FromProperty(PropertyInfo pi, double boost = 1.0)
    {
        ArgumentNullException.ThrowIfNull(pi);

        var getter = pi.GetGetMethod()
            ?? throw new InvalidOperationException($"Property '{pi.Name}' has no public getter.");

        return new FieldDescriptor(
            pi.Name,
            obj => getter.Invoke(obj, null) as string,
            boost);
    }

    /// <summary>
    /// Discovers all public string instance properties on <typeparamref name="TEntity"/>
    /// and returns one <see cref="FieldDescriptor"/> per property.
    /// </summary>
    public static IEnumerable<FieldDescriptor> DiscoverAll<TEntity>()
        => typeof(TEntity)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(string) && p.CanRead)
            .Select(p => FromProperty(p));

    /// <summary>
    /// Filters discovered descriptors to only those whose names appear in
    /// <paramref name="fieldNames"/> (case-insensitive).
    /// </summary>
    public static IReadOnlyList<FieldDescriptor> Resolve<TEntity>(
        IEnumerable<string> fieldNames,
        Dictionary<string, double>? boosts = null)
    {
        var names = new HashSet<string>(fieldNames, StringComparer.OrdinalIgnoreCase);
        boosts ??= [];

        return typeof(TEntity)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(string)
                     && p.CanRead
                     && (names.Count == 0 || names.Contains(p.Name)))
            .Select(p =>
            {
                var boost = boosts.TryGetValue(p.Name, out var b) ? b : 1.0;
                return FromProperty(p, boost);
            })
            .ToList();
    }
}
