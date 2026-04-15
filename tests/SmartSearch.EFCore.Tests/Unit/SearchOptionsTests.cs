using FluentAssertions;
using SmartSearch.EFCore.Core;
using Xunit;

namespace SmartSearch.EFCore.Tests.Unit;

public class SearchOptionsTests
{
    [Fact]
    public void Validate_ThrowsOnEmptyQuery()
    {
        var opts = new SearchOptions { Query = "   " };
        Action act = () => opts.Validate();
        act.Should().Throw<ArgumentException>().WithMessage("*Query*");
    }

    [Fact]
    public void Validate_ClampsPageSizeToMax200()
    {
        var opts = new SearchOptions { Query = "test", PageSize = 999 };
        opts.Validate();
        opts.PageSize.Should().Be(200);
    }

    [Fact]
    public void Validate_ClampsPageSizeToMin1()
    {
        var opts = new SearchOptions { Query = "test", PageSize = 0 };
        opts.Validate();
        opts.PageSize.Should().Be(1);
    }

    [Fact]
    public void Validate_ClampsPageToMin1()
    {
        var opts = new SearchOptions { Query = "test", Page = -3 };
        opts.Validate();
        opts.Page.Should().Be(1);
    }

    [Fact]
    public void Validate_ClampsMinScoreTo1WhenAbove()
    {
        var opts = new SearchOptions { Query = "test", MinScore = 5.0 };
        opts.Validate();
        opts.MinScore.Should().Be(1.0);
    }

    [Fact]
    public void Validate_ClampsMinScoreTo0WhenBelow()
    {
        var opts = new SearchOptions { Query = "test", MinScore = -1.0 };
        opts.Validate();
        opts.MinScore.Should().Be(0.0);
    }

    [Fact]
    public void Validate_CandidateCapMinimumIs100()
    {
        var opts = new SearchOptions { Query = "test", CandidateCap = 5 };
        opts.Validate();
        opts.CandidateCap.Should().Be(100);
    }

    [Fact]
    public void Validate_AllowsValidOptions()
    {
        var opts = new SearchOptions
        {
            Query        = "amoxicillin",
            Fields       = ["Name", "Sku"],
            Mode         = SearchMode.Fuzzy,
            Page         = 2,
            PageSize     = 50,
            MinScore     = 0.3,
            CandidateCap = 5_000
        };

        Action act = () => opts.Validate();
        act.Should().NotThrow();
    }
}
