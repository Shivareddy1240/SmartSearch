namespace SmartSearch.EFCore.Core;

/// <summary>
/// Marks an entity property as searchable by SmartSearch.
/// Only public readable string properties with this attribute will be discovered by default.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class SearchableAttribute : Attribute
{
}
