using FluentAssertions;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Ranking;
using Xunit;

namespace SmartSearch.EFCore.Tests.Unit;

public class RelevanceRankerTests
{
    private static SearchOptions DefaultOpts(int page = 1, int pageSize = 10) => new()
    {
        Query    = "test",
        Page     = page,
        PageSize = pageSize
    };

    [Fact]
    public void Rank_DeduplicatesOnEntityReference()
    {
        var entity = new Product { Id = 1, Name = "Test" };

        var raw = new List<SearchHit<Product>>
        {
            new() { Entity = entity, Score = 0.9, MatchedField = "Name",     MatchType = "exact" },
            new() { Entity = entity, Score = 0.4, MatchedField = "Category", MatchType = "exact" }
        };

        var result = RelevanceRanker.Rank(raw, DefaultOpts(), "exact", TimeSpan.Zero);

        result.Hits.Should().HaveCount(1);
        result.Hits[0].Score.Should().BeApproximately(0.9, 0.001);
    }

    [Fact]
    public void Rank_AppliesFieldBoostsCorrectly()
    {
        var e1 = new Product { Id = 1, Name = "Amoxicillin" };
        var e2 = new Product { Id = 2, Name = "Amoxicillin 250" };

        var raw = new List<SearchHit<Product>>
        {
            new() { Entity = e1, Score = 0.6, MatchedField = "Name",     MatchType = "exact" },
            new() { Entity = e2, Score = 0.6, MatchedField = "Category", MatchType = "exact" }
        };

        var opts = DefaultOpts();
        opts.FieldBoosts["Name"] = 2.0;

        var result = RelevanceRanker.Rank(raw, opts, "exact", TimeSpan.Zero);

        result.Hits[0].Entity.Id.Should().Be(1);
        result.Hits[0].Score.Should().BeApproximately(1.2, 0.001);
    }

    [Fact]
    public void Rank_FiltersHitsBelowMinScore()
    {
        var e1 = new Product { Id = 1, Name = "A" };
        var e2 = new Product { Id = 2, Name = "B" };

        var raw = new List<SearchHit<Product>>
        {
            new() { Entity = e1, Score = 0.8, MatchedField = "Name", MatchType = "exact" },
            new() { Entity = e2, Score = 0.2, MatchedField = "Name", MatchType = "exact" }
        };

        var opts = DefaultOpts();
        opts.MinScore = 0.5;

        var result = RelevanceRanker.Rank(raw, opts, "exact", TimeSpan.Zero);

        result.Hits.Should().HaveCount(1);
        result.Hits[0].Entity.Id.Should().Be(1);
    }

    [Fact]
    public void Rank_PaginatesCorrectly()
    {
        var raw = Enumerable.Range(1, 25).Select(i => new SearchHit<Product>
        {
            Entity       = new Product { Id = i, Name = $"Product {i}" },
            Score        = 1.0 - (i * 0.01),
            MatchedField = "Name",
            MatchType    = "exact"
        }).ToList();

        var page1 = RelevanceRanker.Rank(raw, DefaultOpts(page: 1, pageSize: 10), "exact", TimeSpan.Zero);
        var page2 = RelevanceRanker.Rank(raw, DefaultOpts(page: 2, pageSize: 10), "exact", TimeSpan.Zero);
        var page3 = RelevanceRanker.Rank(raw, DefaultOpts(page: 3, pageSize: 10), "exact", TimeSpan.Zero);

        page1.Hits.Should().HaveCount(10);
        page2.Hits.Should().HaveCount(10);
        page3.Hits.Should().HaveCount(5);
        page1.TotalCount.Should().Be(25);
        page1.TotalPages.Should().Be(3);
        page1.HasNextPage.Should().BeTrue();
        page3.HasNextPage.Should().BeFalse();
        page1.HasPreviousPage.Should().BeFalse();
        page2.HasPreviousPage.Should().BeTrue();
    }

    [Fact]
    public void Rank_OrdersByScoreDescending()
    {
        var e1 = new Product { Id = 1, Name = "Low" };
        var e2 = new Product { Id = 2, Name = "High" };
        var e3 = new Product { Id = 3, Name = "Mid" };

        var raw = new List<SearchHit<Product>>
        {
            new() { Entity = e1, Score = 0.3, MatchedField = "Name", MatchType = "fuzzy" },
            new() { Entity = e2, Score = 0.9, MatchedField = "Name", MatchType = "fuzzy" },
            new() { Entity = e3, Score = 0.6, MatchedField = "Name", MatchType = "fuzzy" }
        };

        var result = RelevanceRanker.Rank(raw, DefaultOpts(), "fuzzy", TimeSpan.Zero);

        result.Hits[0].Entity.Name.Should().Be("High");
        result.Hits[1].Entity.Name.Should().Be("Mid");
        result.Hits[2].Entity.Name.Should().Be("Low");
    }
}
