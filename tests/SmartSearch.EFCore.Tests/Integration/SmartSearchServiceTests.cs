using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SmartSearch.EFCore.Configuration;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Services;
using SmartSearch.EFCore.Strategies;
using Xunit;

namespace SmartSearch.EFCore.Tests.Integration;

public class SmartSearchServiceTests : IClassFixture<SearchTestFixture>
{
    private readonly SearchTestFixture _fx;

    public SmartSearchServiceTests(SearchTestFixture fx) => _fx = fx;

    private SmartSearchService<TestDbContext> BuildService(
        Action<SmartSearchOptions>? cfg = null)
    {
        var opts = new SmartSearchOptions();
        cfg?.Invoke(opts);

        var strategies = new List<ISearchStrategy>
        {
            new ExactMatchStrategy(),
            new PrefixMatchStrategy(),
            new FuzzyMatchStrategy(opts.FuzzyMaxDistance),
            new FullTextStrategy()
        };

        return new SmartSearchService<TestDbContext>(
            _fx.Db,
            new MemoryCache(new MemoryCacheOptions()),
            strategies,
            Options.Create(opts),
            NullLogger<SmartSearchService<TestDbContext>>.Instance);
    }

    // ── Basic mode tests ─────────────────────────────────────────────────────

    [Fact]
    public async Task Exact_FindsProductByFullName()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<Product>(new SearchOptions
        {
            Query  = "Aspirin 75mg",
            Fields = ["Name"],
            Mode   = SearchMode.Exact
        });

        result.Hits.Should().ContainSingle();
        result.Hits[0].Entity.Id.Should().Be(8);
        result.Hits[0].Score.Should().BeApproximately(1.0, 0.01);
        result.StrategyUsed.Should().Be("exact");
    }

    [Fact]
    public async Task Fuzzy_ToleratesMisspelling()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<Product>(new SearchOptions
        {
            Query  = "Amoxacillin",
            Fields = ["Name"],
            Mode   = SearchMode.Fuzzy
        });

        result.Hits.Should().NotBeEmpty();
        result.Hits.Should().AllSatisfy(h =>
            h.Entity.Name.Should().StartWith("Amoxicillin"));
    }

    [Fact]
    public async Task Prefix_FindsByPrefix()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<Product>(new SearchOptions
        {
            Query  = "Ator",
            Fields = ["Name"],
            Mode   = SearchMode.Prefix
        });

        result.Hits.Should().ContainSingle();
        result.Hits[0].Entity.Name.Should().StartWith("Atorvastatin");
    }

    [Fact]
    public async Task Auto_UsesPrefixForShortQuery()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<Product>(new SearchOptions
        {
            Query  = "As",
            Fields = ["Name"],
            Mode   = SearchMode.Auto
        });

        result.StrategyUsed.Should().Be("prefix");
        result.Hits.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Auto_UsesFuzzyForLongerQuery()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<Product>(new SearchOptions
        {
            Query  = "Aspirn",
            Fields = ["Name"],
            Mode   = SearchMode.Auto
        });

        result.StrategyUsed.Should().Be("fuzzy");
    }

    // ── Field boosts ─────────────────────────────────────────────────────────

    [Fact]
    public async Task FieldBoost_NameBoostedHitsRankFirst()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<Product>(new SearchOptions
        {
            Query       = "500",
            Fields      = ["Name", "Description"],
            FieldBoosts = new Dictionary<string, double> { ["Name"] = 3.0 },
            Mode        = SearchMode.Exact
        });

        result.Hits.Should().NotBeEmpty();
        result.Hits[0].MatchedField.Should().Be("Name");
    }

    // ── Pagination ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Pagination_ReturnsCorrectPages()
    {
        var svc = BuildService();

        var page1 = await svc.SearchAsync<Product>(new SearchOptions
            { Query = "mg", Fields = ["Name"], Mode = SearchMode.Exact, Page = 1, PageSize = 5 });

        var page2 = await svc.SearchAsync<Product>(new SearchOptions
            { Query = "mg", Fields = ["Name"], Mode = SearchMode.Exact, Page = 2, PageSize = 5, BypassCache = true });

        page1.Hits.Should().HaveCount(5);
        page1.TotalPages.Should().BeGreaterThan(1);

        var p1Ids = page1.Hits.Select(h => h.Entity.Id).ToHashSet();
        var p2Ids = page2.Hits.Select(h => h.Entity.Id).ToHashSet();
        p1Ids.Intersect(p2Ids).Should().BeEmpty();
    }

    // ── Caching ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Cache_SecondCallReturnsCachedResult()
    {
        var svc  = BuildService();
        var opts = new SearchOptions
            { Query = "Metformin", Fields = ["Name"], Mode = SearchMode.Exact, CacheTtlSeconds = 60 };

        var first  = await svc.SearchAsync<Product>(opts);
        var second = await svc.SearchAsync<Product>(opts);

        first.FromCache.Should().BeFalse();
        second.FromCache.Should().BeTrue();
        second.Hits.Count.Should().Be(first.Hits.Count);
    }

    [Fact]
    public async Task Cache_BypassSkipsCachedResult()
    {
        var svc  = BuildService();
        var opts = new SearchOptions
            { Query = "Vitamin", Fields = ["Name"], Mode = SearchMode.Exact, CacheTtlSeconds = 60 };

        await svc.SearchAsync<Product>(opts);

        opts.BypassCache = true;
        var result = await svc.SearchAsync<Product>(opts);
        result.FromCache.Should().BeFalse();
    }

    // ── MinScore ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task MinScore_FiltersLowConfidenceHits()
    {
        var svc = BuildService();

        var withoutFilter = await svc.SearchAsync<Product>(new SearchOptions
            { Query = "500", Fields = ["Name"], Mode = SearchMode.Exact, MinScore = 0.0 });

        var withFilter = await svc.SearchAsync<Product>(new SearchOptions
            { Query = "500", Fields = ["Name"], Mode = SearchMode.Exact, MinScore = 0.9, BypassCache = true });

        withoutFilter.TotalCount.Should().BeGreaterThan(withFilter.TotalCount);
    }

    // ── Scoped query factory ──────────────────────────────────────────────────

    [Fact]
    public async Task QueryFactory_RestrictsScopeToCategory()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<Product>(
            new SearchOptions { Query = "500", Fields = ["Name"], Mode = SearchMode.Exact },
            queryFactory: db => db.Products.Where(p => p.Category == "Antibiotics"));

        result.Hits.Should().AllSatisfy(h =>
            h.Entity.Category.Should().Be("Antibiotics"));
    }

    // ── Action overload ───────────────────────────────────────────────────────

    [Fact]
    public async Task ActionOverload_Works()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<Product>(o =>
        {
            o.Query    = "Lisinopril";
            o.Fields   = ["Name"];
            o.Mode     = SearchMode.Prefix;
            o.PageSize = 5;
        });

        result.Hits.Should().ContainSingle();
        result.Hits[0].Entity.Name.Should().StartWith("Lisinopril");
    }

    // ── User entity ───────────────────────────────────────────────────────────

    [Fact]
    public async Task UserSearch_FindsPartialUsername()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<User>(new SearchOptions
        {
            Query  = "shiva",
            Fields = ["Username", "FullName"],
            Mode   = SearchMode.Prefix
        });

        result.Hits.Should().HaveCount(2);
        result.Hits.Should().AllSatisfy(h =>
            h.Entity.Username.Should().StartWith("shiva"));
    }

    [Fact]
    public async Task UserSearch_FindsByEmailDomain()
    {
        var svc    = BuildService();
        var result = await svc.SearchAsync<User>(new SearchOptions
        {
            Query  = "example.com",
            Fields = ["Email"],
            Mode   = SearchMode.Exact
        });

        result.Hits.Should().HaveCount(2);
    }
}
