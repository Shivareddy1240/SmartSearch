using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using SmartSearch.EFCore.Core;
using SmartSearch.EFCore.Extensions;
using SmartSearch.EFCore.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<SampleDbContext>(opt =>
    opt.UseInMemoryDatabase("SmartSearchSample"));

builder.Services.AddSmartSearch<SampleDbContext>(o =>
{
    o.FuzzyMaxDistance = 2;
    o.DefaultCacheTtlSeconds = 30;
    o.DefaultCandidateCap = 10_000;
    o.EnableLoggingProfiler = true;
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SmartSearch Sample API",
        Version = "v1"
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SampleDbContext>();
    SampleSeeder.Seed(db);
}

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "SmartSearch Sample API v1");
    c.RoutePrefix = string.Empty;
});

app.MapGet("/products/search", async (
    string q,
    string? mode,
    string? fields,
    int page = 1,
    int pageSize = 10,
    SmartSearchService<SampleDbContext> search = default!) =>
{
    var searchMode = Enum.TryParse<SearchMode>(mode, true, out var m)
        ? m
        : SearchMode.Auto;

    var fieldList = string.IsNullOrWhiteSpace(fields)
        ? new List<string> { "Name", "Sku", "Description", "Category" }
        : fields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    var result = await search.SearchAsync<SampleProduct>(new SearchOptions
    {
        Query = q,
        Fields = fieldList,
        FieldBoosts = new Dictionary<string, double>
        {
            ["Name"] = 2.5,
            ["Sku"] = 2.0
        },
        Mode = searchMode,
        Page = page,
        PageSize = pageSize
    });

    return Results.Ok(new
    {
        result.TotalCount,
        result.TotalPages,
        result.Page,
        result.PageSize,
        result.HasNextPage,
        result.HasPreviousPage,
        ElapsedMs = result.Elapsed.TotalMilliseconds,
        result.StrategyUsed,
        result.FromCache,
        Hits = result.Hits.Select(h => new
        {
            h.Entity.Id,
            h.Entity.Name,
            h.Entity.Sku,
            h.Entity.Category,
            h.Score,
            h.MatchedField,
            h.MatchType
        })
    });
});

app.MapGet("/products/search/category/{category}", async (
    string category,
    string q,
    SmartSearchService<SampleDbContext> search = default!) =>
{
    var result = await search.SearchAsync<SampleProduct>(
        new SearchOptions
        {
            Query = q,
            Fields = ["Name", "Sku"],
            Mode = SearchMode.Auto,
            PageSize = 20
        },
        queryFactory: db => db.Products.Where(p => p.Category == category));

    return Results.Ok(result);
});

app.MapGet("/users/search", async (
    string q,
    string? fields,
    SmartSearchService<SampleDbContext> search = default!) =>
{
    var fieldList = string.IsNullOrWhiteSpace(fields)
        ? new List<string> { "Username", "Email", "FullName", "DiagCode" }
        : fields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    var result = await search.SearchAsync<SampleUser>(new SearchOptions
    {
        Query = q,
        Fields = fieldList,
        FieldBoosts = new Dictionary<string, double>
        {
            ["Username"] = 2.0,
            ["Email"] = 1.5,
            ["DiagCode"] = 2.5
        },
        Mode = SearchMode.Auto,
        PageSize = 20
    });

    return Results.Ok(result);
});

app.MapGet("/products/search/quick", async (SampleDbContext db, string q) =>
{
    var result = await db.Products.SmartSearchAsync(
        q,
        fields: ["Name", "Sku", "Description", "Category"],
        page: 1,
        pageSize: 10);

    return Results.Ok(result);
});

app.MapGet("/health", () => Results.Ok(new { status = "healthy", utc = DateTime.UtcNow }));
app.MapGet("/debug/users", (SampleDbContext db) =>
{
    return db.Users.ToList();
});

app.MapGet("/debug/products", (SampleDbContext db) =>
{
    return db.Products.ToList();
});

app.Run();

// ---------------------------------------------------------------------------
// Domain models
// ---------------------------------------------------------------------------

public class SampleProduct
{
    public int Id { get; set; }

    [Searchable]
    public string Name { get; set; } = string.Empty;

    [Searchable]
    public string? Sku { get; set; }

    [Searchable]
    public string? Description { get; set; }

    [Searchable]
    public string? Category { get; set; }

    public bool IsActive { get; set; } = true;
}

public class SampleUser
{
    public int Id { get; set; }

    [Searchable]
    public string Username { get; set; } = string.Empty;

    [Searchable]
    public string Email { get; set; } = string.Empty;

    [Searchable]
    public string? FullName { get; set; }

    [Searchable]
    public string? DiagCode { get; set; }
}

public class SampleDbContext : DbContext
{
    public SampleDbContext(DbContextOptions<SampleDbContext> options) : base(options) { }

    public DbSet<SampleProduct> Products => Set<SampleProduct>();
    public DbSet<SampleUser> Users => Set<SampleUser>();
}

public static class SampleSeeder
{
    public static void Seed(SampleDbContext db)
    {
        if (db.Products.Any()) return;

        db.Products.AddRange(
            new SampleProduct { Id = 1, Name = "Amoxicillin 500mg", Sku = "AMX-500", Category = "Antibiotics", Description = "Penicillin-type antibiotic" },
            new SampleProduct { Id = 2, Name = "Amoxicillin 250mg", Sku = "AMX-250", Category = "Antibiotics", Description = "Paediatric antibiotic suspension" },
            new SampleProduct { Id = 3, Name = "Ibuprofen 400mg", Sku = "IBU-400", Category = "Analgesics", Description = "NSAID anti-inflammatory" },
            new SampleProduct { Id = 4, Name = "Paracetamol 500mg", Sku = "PAR-500", Category = "Analgesics", Description = "Mild pain and fever relief" },
            new SampleProduct { Id = 5, Name = "Metformin 500mg", Sku = "MET-500", Category = "Antidiabetics", Description = "First-line type 2 diabetes management" },
            new SampleProduct { Id = 6, Name = "Atorvastatin 20mg", Sku = "ATO-020", Category = "Statins", Description = "LDL cholesterol reduction" },
            new SampleProduct { Id = 7, Name = "Lisinopril 10mg", Sku = "LIS-010", Category = "ACE Inhibitors", Description = "Hypertension and heart failure" },
            new SampleProduct { Id = 8, Name = "Aspirin 75mg", Sku = "ASP-075", Category = "Analgesics", Description = "Antiplatelet blood thinner" },
            new SampleProduct { Id = 9, Name = "Omeprazole 20mg", Sku = "OME-020", Category = "PPIs", Description = "Proton pump inhibitor for GERD" },
            new SampleProduct { Id = 10, Name = "Cetirizine 10mg", Sku = "CET-010", Category = "Antihistamines", Description = "Second-gen antihistamine" }
        );

        db.Users.AddRange(
            new SampleUser { Id = 1, Username = "shivareddy", Email = "shiva@example.com", FullName = "Shiva Reddy", DiagCode = "A10" },
            new SampleUser { Id = 2, Username = "john.doe", Email = "john@example.com", FullName = "John Doe", DiagCode = "B20" },
            new SampleUser { Id = 3, Username = "jane_smith", Email = "jane@example.com", FullName = "Jane Smith", DiagCode = "A10" }
        );


        db.SaveChanges();
    }
}
