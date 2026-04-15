using FluentAssertions;
using SmartSearch.EFCore.Core;
using Xunit;

namespace SmartSearch.EFCore.Tests.Unit;

public class ExpressionBuilderTests
{
    private static readonly List<Product> Products =
    [
        new() { Id = 1, Name = "Amoxicillin 500mg", Sku = "AMX-500", Category = "Antibiotics" },
        new() { Id = 2, Name = "Ibuprofen 400mg",   Sku = "IBU-400", Category = "Analgesics" },
        new() { Id = 3, Name = "Aspirin 75mg",       Sku = "ASP-075", Category = "Analgesics" }
    ];

    [Fact]
    public void ContainsAny_MatchesSubstring()
    {
        var pred = ExpressionBuilder.ContainsAny<Product>(["Name"], "amox").Compile();
        Products.Where(pred).Should().ContainSingle(p => p.Id == 1);
    }

    [Fact]
    public void ContainsAny_IsCaseInsensitive()
    {
        var pred = ExpressionBuilder.ContainsAny<Product>(["Name"], "IBUPROFEN").Compile();
        Products.Where(pred).Should().ContainSingle(p => p.Id == 2);
    }

    [Fact]
    public void ContainsAny_SearchesMultipleFieldsWithOr()
    {
        var pred = ExpressionBuilder.ContainsAny<Product>(["Name", "Category"], "analgesics").Compile();
        Products.Where(pred).Should().HaveCount(2);
    }

    [Fact]
    public void ContainsAny_ReturnsFalseWhenNoMatch()
    {
        var pred = ExpressionBuilder.ContainsAny<Product>(["Name"], "zzznomatch").Compile();
        Products.Where(pred).Should().BeEmpty();
    }

    [Fact]
    public void StartsWithAny_MatchesPrefixOnly()
    {
        var pred = ExpressionBuilder.StartsWithAny<Product>(["Name"], "asp").Compile();
        Products.Where(pred).Should().ContainSingle(p => p.Id == 3);
    }

    [Fact]
    public void StartsWithAny_DoesNotMatchMidwordPrefix()
    {
        var pred = ExpressionBuilder.StartsWithAny<Product>(["Name"], "cillin").Compile();
        Products.Where(pred).Should().BeEmpty();
    }

    [Fact]
    public void ContainsAny_HandlesNullFieldValues()
    {
        var products = new List<Product> { new() { Id = 10, Name = "Test", Sku = null } };
        var pred     = ExpressionBuilder.ContainsAny<Product>(["Sku"], "amx").Compile();
        products.Where(pred).Should().BeEmpty();
    }
}
