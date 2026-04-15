using FluentAssertions;
using SmartSearch.EFCore.Core;
using Xunit;

namespace SmartSearch.EFCore.Tests.Unit;

public class FieldDescriptorTests
{
    [Fact]
    public void DiscoverAll_FindsAllStringProperties()
    {
        var fields = FieldDescriptor.DiscoverAll<Product>().ToList();
        // Product has: Name, Sku, Description, Category
        fields.Should().HaveCount(4);
        fields.Select(f => f.Name).Should().Contain(["Name", "Sku", "Description", "Category"]);
    }

    [Fact]
    public void DiscoverAll_IgnoresNonStringProperties()
    {
        var fields = FieldDescriptor.DiscoverAll<Product>().ToList();
        fields.Select(f => f.Name).Should().NotContain("Id");
    }

    [Fact]
    public void Resolve_FiltersToRequestedFields()
    {
        var fields = FieldDescriptor.Resolve<Product>(["Name", "Sku"]);
        fields.Should().HaveCount(2);
        fields.Select(f => f.Name).Should().BeEquivalentTo(["Name", "Sku"]);
    }

    [Fact]
    public void Resolve_AppliesBoostsCorrectly()
    {
        var boosts = new Dictionary<string, double> { ["Name"] = 3.0 };
        var fields = FieldDescriptor.Resolve<Product>(["Name", "Sku"], boosts);

        fields.First(f => f.Name == "Name").DefaultBoost.Should().Be(3.0);
        fields.First(f => f.Name == "Sku").DefaultBoost.Should().Be(1.0);
    }

    [Fact]
    public void Resolve_IsCaseInsensitiveForFieldNames()
    {
        var fields = FieldDescriptor.Resolve<Product>(["name", "SKU"]);
        fields.Should().HaveCount(2);
    }

    [Fact]
    public void ValueAccessor_ExtractsValueFromEntity()
    {
        var fields  = FieldDescriptor.Resolve<Product>(["Name"]);
        var product = new Product { Id = 1, Name = "Aspirin" };
        fields[0].ValueAccessor(product).Should().Be("Aspirin");
    }

    [Fact]
    public void ValueAccessor_ReturnsNullForNullProperty()
    {
        var fields  = FieldDescriptor.Resolve<Product>(["Sku"]);
        var product = new Product { Id = 1, Name = "Test", Sku = null };
        fields[0].ValueAccessor(product).Should().BeNull();
    }

    [Fact]
    public void FieldDescriptor_ThrowsOnNullOrEmptyName()
    {
        Action act = () => new FieldDescriptor("", _ => null);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void FieldDescriptor_ClampsNegativeBoostToOne()
    {
        var fd = new FieldDescriptor("Name", _ => null, defaultBoost: -5.0);
        fd.DefaultBoost.Should().Be(1.0);
    }
}
