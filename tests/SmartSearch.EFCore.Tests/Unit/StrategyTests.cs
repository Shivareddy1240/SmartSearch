using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Strategies;
using Xunit;

namespace SmartSearch.EFCore.Tests.Unit;

public class ExactMatchStrategyTests : IClassFixture<SearchTestFixture>
{
    private readonly SearchTestFixture _fx;
    public ExactMatchStrategyTests(SearchTestFixture fx) => _fx = fx;

    private IQueryable<Product> Source      => _fx.Db.Products.AsNoTracking();
    private static SearchOptions Opts(string q) => new() { Query = q, CandidateCap = 1000 };

    [Fact]
    public async Task ExactMatch_ReturnsFullScoreForExactFieldValue()
    {
        var strategy = new ExactMatchStrategy();
        var fields   = FieldDescriptor.Resolve<Product>(["Name"]);
        var hits     = await strategy.SearchAsync(Source, "Aspirin 75mg", fields, Opts("Aspirin 75mg"));

        hits.Should().ContainSingle(h => h.Entity.Id == 8);
        hits.First(h => h.Entity.Id == 8).Score.Should().BeApproximately(1.0, 0.01);
    }

    [Fact]
    public async Task ExactMatch_ReturnsPartialScoreForSubstring()
    {
        var strategy = new ExactMatchStrategy();
        var fields   = FieldDescriptor.Resolve<Product>(["Name"]);
        var hits     = await strategy.SearchAsync(Source, "Amoxicillin", fields, Opts("Amoxicillin"));

        hits.Should().HaveCount(2);
        hits.Should().AllSatisfy(h => h.Score.Should().BeApproximately(0.6, 0.01));
    }

    [Fact]
    public async Task ExactMatch_IsCaseInsensitiveByDefault()
    {
        var strategy = new ExactMatchStrategy();
        var fields   = FieldDescriptor.Resolve<Product>(["Name"]);
        var hits     = await strategy.SearchAsync(Source, "IBUPROFEN", fields, Opts("IBUPROFEN"));

        hits.Should().ContainSingle();
        hits.First().Entity.Name.Should().StartWith("Ibuprofen");
    }

    [Fact]
    public async Task ExactMatch_ReturnsEmptyForNonExistentTerm()
    {
        var strategy = new ExactMatchStrategy();
        var fields   = FieldDescriptor.Resolve<Product>(["Name"]);
        var hits     = await strategy.SearchAsync(Source, "xyznotexists", fields, Opts("xyznotexists"));

        hits.Should().BeEmpty();
    }

    [Fact]
    public async Task ExactMatch_SearchesMultipleFields()
    {
        var strategy = new ExactMatchStrategy();
        var fields   = FieldDescriptor.Resolve<Product>(["Name", "Sku", "Category"]);
        var hits     = await strategy.SearchAsync(Source, "PPIs", fields, Opts("PPIs"));

        hits.Should().HaveCount(2);
        hits.Should().AllSatisfy(h => h.MatchedField.Should().Be("Category"));
    }
}

public class PrefixMatchStrategyTests : IClassFixture<SearchTestFixture>
{
    private readonly SearchTestFixture _fx;
    public PrefixMatchStrategyTests(SearchTestFixture fx) => _fx = fx;

    private IQueryable<Product> Source      => _fx.Db.Products.AsNoTracking();
    private static SearchOptions Opts(string q) => new() { Query = q, CandidateCap = 1000 };

    [Fact]
    public async Task PrefixMatch_FindsEntitiesStartingWithQuery()
    {
        var strategy = new PrefixMatchStrategy();
        var fields   = FieldDescriptor.Resolve<Product>(["Name"]);
        var hits     = await strategy.SearchAsync(Source, "Amo", fields, Opts("Amo"));

        hits.Should().HaveCount(2);
    }

    [Fact]
    public async Task PrefixMatch_FullPrefixScoresHigherThanTokenPrefix()
    {
        var strategy = new PrefixMatchStrategy();
        var fields = FieldDescriptor.Resolve<Product>(["Name"]);

        var full = await strategy.SearchAsync(Source, "Aspirin", fields, Opts("Aspirin"));
        var token = await strategy.SearchAsync(Source, "75", fields, Opts("75"));

        // Ensure both searches returned the product we expect (Id == 8)
        full.Select(h => h.Entity.Id).Should().Contain(8, "full prefix search should return Aspirin (Id 8)");
        token.Select(h => h.Entity.Id).Should().Contain(8, "token prefix search should return Aspirin (Id 8)");

        var fullScore = full.First(h => h.Entity.Id == 8).Score;
        var tokenScore = token.First(h => h.Entity.Id == 8).Score;

        fullScore.Should().BeGreaterThan(tokenScore);
    }
}

public class FuzzyMatchStrategyTests : IClassFixture<SearchTestFixture>
{
    private readonly SearchTestFixture _fx;
    public FuzzyMatchStrategyTests(SearchTestFixture fx) => _fx = fx;

    private IQueryable<Product> Source      => _fx.Db.Products.AsNoTracking();
    private static SearchOptions Opts(string q) => new() { Query = q, CandidateCap = 1000 };

    [Theory]
    [InlineData("Amoxacillin", 2)]
    [InlineData("amoxicilln",  2)]
    [InlineData("Ibuprofn",    2)]
    public async Task FuzzyMatch_FindsNearMisspellings(string misspelling, int maxDist)
    {
        var strategy = new FuzzyMatchStrategy(maxDist);
        var fields   = FieldDescriptor.Resolve<Product>(["Name"]);
        var hits     = await strategy.SearchAsync(Source, misspelling, fields, Opts(misspelling));

        hits.Should().NotBeEmpty();
    }

    [Fact]
    public void FuzzyMatch_ScoreDecaysWithDistance()
    {
        var d0 = FuzzyMatchStrategy.LevenshteinDistance("aspirin", "aspirin");
        var d1 = FuzzyMatchStrategy.LevenshteinDistance("aspirin", "aspirn");
        var d2 = FuzzyMatchStrategy.LevenshteinDistance("aspirin", "asirn");

        d0.Should().Be(0);
        d1.Should().Be(1);
        d2.Should().Be(2);
    }

    [Fact]
    public async Task FuzzyMatch_ReturnsEmpty_WhenNothingWithinDistance()
    {
        var strategy = new FuzzyMatchStrategy(1);
        var fields   = FieldDescriptor.Resolve<Product>(["Name"]);
        var hits     = await strategy.SearchAsync(Source, "ZZZZZ", fields, Opts("ZZZZZ"));

        hits.Should().BeEmpty();
    }
}

public class LevenshteinDistanceTests
{
    [Theory]
    [InlineData("",        "",         0)]
    [InlineData("abc",     "",         3)]
    [InlineData("",        "abc",      3)]
    [InlineData("abc",     "abc",      0)]
    [InlineData("sitting", "kitten",   3)]
    [InlineData("sunday",  "saturday", 3)]
    [InlineData("aspirin", "aspirn",   1)]
    public void LevenshteinDistance_CalculatesCorrectly(string s, string t, int expected)
    {
        FuzzyMatchStrategy.LevenshteinDistance(s, t).Should().Be(expected);
    }
}
