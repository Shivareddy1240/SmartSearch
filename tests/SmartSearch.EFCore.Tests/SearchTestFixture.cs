using Microsoft.EntityFrameworkCore;

namespace SmartSearch.EFCore.Tests;

// ---------------------------------------------------------------------------
// Entities
// ---------------------------------------------------------------------------

public class Product
{
    public int     Id          { get; set; }
    public string  Name        { get; set; } = string.Empty;
    public string? Sku         { get; set; }
    public string? Description { get; set; }
    public string? Category    { get; set; }
}

public class User
{
    public int     Id       { get; set; }
    public string  Username { get; set; } = string.Empty;
    public string  Email    { get; set; } = string.Empty;
    public string? FullName { get; set; }
}

// ---------------------------------------------------------------------------
// DbContext
// ---------------------------------------------------------------------------

public class TestDbContext : DbContext
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<User>    Users    => Set<User>();

    public TestDbContext(DbContextOptions<TestDbContext> options) : base(options) { }
}

// ---------------------------------------------------------------------------
// Shared xUnit fixture
// ---------------------------------------------------------------------------

public class SearchTestFixture : IDisposable
{
    public TestDbContext Db { get; }

    public SearchTestFixture()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase($"SmartSearchTests_{Guid.NewGuid()}")
            .Options;

        Db = new TestDbContext(options);
        Db.Database.EnsureCreated();
        SeedData();
    }

    private void SeedData()
    {
        Db.Products.AddRange(
            new Product { Id = 1,  Name = "Amoxicillin 500mg",  Sku = "AMX-500", Description = "Antibiotic capsule",        Category = "Antibiotics" },
            new Product { Id = 2,  Name = "Amoxicillin 250mg",  Sku = "AMX-250", Description = "Antibiotic suspension",     Category = "Antibiotics" },
            new Product { Id = 3,  Name = "Ibuprofen 400mg",    Sku = "IBU-400", Description = "Anti-inflammatory tablet",  Category = "Analgesics" },
            new Product { Id = 4,  Name = "Paracetamol 500mg",  Sku = "PAR-500", Description = "Pain relief tablet",        Category = "Analgesics" },
            new Product { Id = 5,  Name = "Metformin 500mg",    Sku = "MET-500", Description = "Diabetes management",       Category = "Antidiabetics" },
            new Product { Id = 6,  Name = "Atorvastatin 20mg",  Sku = "ATO-020", Description = "Cholesterol reduction",     Category = "Statins" },
            new Product { Id = 7,  Name = "Lisinopril 10mg",    Sku = "LIS-010", Description = "Blood pressure control",    Category = "ACE Inhibitors" },
            new Product { Id = 8,  Name = "Aspirin 75mg",       Sku = "ASP-075", Description = "Blood thinner",             Category = "Analgesics" },
            new Product { Id = 9,  Name = "Omeprazole 20mg",    Sku = "OME-020", Description = "Acid reflux treatment",     Category = "PPIs" },
            new Product { Id = 10, Name = "Cetirizine 10mg",    Sku = "CET-010", Description = "Antihistamine tablet",      Category = "Antihistamines" },
            new Product { Id = 11, Name = "Azithromycin 500mg", Sku = "AZI-500", Description = "Broad-spectrum antibiotic", Category = "Antibiotics" },
            new Product { Id = 12, Name = "Vitamin C 1000mg",   Sku = "VIT-C1K", Description = "Immune support",            Category = "Vitamins" },
            new Product { Id = 13, Name = "Amlodipine 5mg",     Sku = "AML-005", Description = "Calcium channel blocker",   Category = "CCBs" },
            new Product { Id = 14, Name = "Pantoprazole 40mg",  Sku = "PAN-040", Description = "Proton pump inhibitor",     Category = "PPIs" },
            new Product { Id = 15, Name = "Metoprolol 50mg",    Sku = "MTP-050", Description = "Beta blocker",              Category = "Beta Blockers" }
        );

        Db.Users.AddRange(
            new User { Id = 1, Username = "shivareddy",  Email = "shiva@example.com",  FullName = "Shiva Reddy" },
            new User { Id = 2, Username = "john.doe",    Email = "john@example.com", FullName = "John Doe" },
            new User { Id = 3, Username = "jane_smith",  Email = "jane@example.com", FullName = "Jane Smith" },
            new User { Id = 4, Username = "admin_user",  Email = "admin@system.com", FullName = "Admin User" },
            new User { Id = 5, Username = "shivatest",   Email = "shiva2@test.com",  FullName = "Shiva Test" }
        );

        Db.SaveChanges();
    }

    public void Dispose() => Db.Dispose();
}
