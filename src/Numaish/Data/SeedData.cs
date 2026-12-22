using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Numaish.Models;

namespace Numaish.Data;

public static class SeedData
{
    private static readonly string[] Roles =
    [
        "Visitor",
        "Artist"
    ];

    private static readonly string[] CategoryNames =
    [
        "Painting",
        "Drawing",
        "Sketch",
        "Calligraphy",
        "Photography",
        "Digital Art",
        "Sculpture",
        "Craft",
        "Miniature Art",
        "Mixed Media"
    ];

    private static readonly string[] MediumNames =
    [
        "Oil",
        "Acrylic",
        "Watercolor",
        "Pencil",
        "Charcoal",
        "Ink",
        "Digital",
        "Photography",
        "Clay",
        "Wood",
        "Mixed Media"
    ];

    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to seed role '{role}': {errors}");
                }
            }
        }

        var db = provider.GetRequiredService<ApplicationDbContext>();

        var existingCategories = await db.Categories
            .Select(c => c.Name)
            .ToListAsync();

        var existingCategorySet = new HashSet<string>(existingCategories, StringComparer.OrdinalIgnoreCase);
        foreach (var name in CategoryNames)
        {
            if (!existingCategorySet.Contains(name))
            {
                db.Categories.Add(new Category
                {
                    Name = name,
                    IsActive = true
                });
            }
        }

        var existingMediums = await db.Mediums
            .Select(m => m.Name)
            .ToListAsync();

        var existingMediumSet = new HashSet<string>(existingMediums, StringComparer.OrdinalIgnoreCase);
        foreach (var name in MediumNames)
        {
            if (!existingMediumSet.Contains(name))
            {
                db.Mediums.Add(new Medium
                {
                    Name = name,
                    IsActive = true
                });
            }
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync();
        }
    }
}
