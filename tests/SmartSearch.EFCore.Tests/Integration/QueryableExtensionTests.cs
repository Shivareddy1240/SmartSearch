using FluentAssertions;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Extensions;
using Xunit;

namespace SmartSearch.EFCore.Tests.Integration;

public class QueryableExtensionTests : IClassFixture<SearchTestFixture>
{
    private readonly SearchTestFixture _fx;
    public QueryableExtensionTests(SearchTestFixture fx) => _fx = fx;

    [Fact]
    public async Task SmartSearchAsync_WorksOnDbSet()
    {
        var result = await _fx.Db.Products
            .SmartSearchAsync("Omeprazole", fields: ["Name"], mode: SearchMode.Prefix);

        result.Hits.Should().ContainSingle();
        result.Hits[0].Entity.Name.Should().StartWith("Omeprazole");
    }

    [Fact]
    public async Task SmartSearchAsync_DiscoverAllFieldsWhenNoneSpecified()
    {
        var result = await _fx.Db.Products
            .SmartSearchAsync("Antibiotics", mode: SearchMode.Exact);

        result.Hits.Should().NotBeEmpty();
        result.Hits.Should().AllSatisfy(h =>
            h.Entity.Category.Should().Be("Antibiotics"));
    }

    [Fact]
    public async Task SmartSearchAsync_PaginatesCorrectly()
    {
        var page1 = await _fx.Db.Products
            .SmartSearchAsync("mg", fields: ["Name"], mode: SearchMode.Exact,
                page: 1, pageSize: 3);

        var page2 = await _fx.Db.Products
            .SmartSearchAsync("mg", fields: ["Name"], mode: SearchMode.Exact,
                page: 2, pageSize: 3);

        page1.Hits.Should().HaveCount(3);
        page1.Hits.Select(h => h.Entity.Id)
            .Intersect(page2.Hits.Select(h => h.Entity.Id))
            .Should().BeEmpty();
    }

    [Fact]
    public async Task SmartSearchAsync_ReturnsCorrectMetadata()
    {
        var result = await _fx.Db.Products
            .SmartSearchAsync("Amoxicillin", fields: ["Name"], mode: SearchMode.Exact);

        result.TotalCount.Should().Be(2);
        result.StrategyUsed.Should().NotBeNullOrEmpty();
        result.Elapsed.Should().BeGreaterThan(TimeSpan.Zero);
        result.FromCache.Should().BeFalse();
    }
}
