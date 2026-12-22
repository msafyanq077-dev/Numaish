using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Numaish.Models;

namespace Numaish.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<ArtistProfile> ArtistProfiles => Set<ArtistProfile>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Medium> Mediums => Set<Medium>();
    public DbSet<Artwork> Artworks => Set<Artwork>();
    public DbSet<ArtworkImage> ArtworkImages => Set<ArtworkImage>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Inquiry> Inquiries => Set<Inquiry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FullName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(u => u.CreatedAt)
                .IsRequired();
        });

        builder.Entity<ArtistProfile>(entity =>
        {
            entity.Property(p => p.DisplayName)
                .IsRequired()
                .HasMaxLength(80);

            entity.Property(p => p.Bio)
                .IsRequired()
                .HasMaxLength(1000);

            entity.Property(p => p.City)
                .IsRequired()
                .HasMaxLength(60);

            entity.Property(p => p.ProfileImageUrl).HasMaxLength(300);
            entity.Property(p => p.InstagramUrl).HasMaxLength(300);
            entity.Property(p => p.FacebookUrl).HasMaxLength(300);
            entity.Property(p => p.TikTokUrl).HasMaxLength(300);
            entity.Property(p => p.PortfolioUrl).HasMaxLength(300);
            entity.Property(p => p.WhatsAppNumber).HasMaxLength(20);

            entity.HasIndex(p => p.UserId)
                .IsUnique()
                .HasDatabaseName("IX_ArtistProfiles_UserId_Unique");

            entity.HasOne(p => p.User)
                .WithOne(u => u.ArtistProfile)
                .HasForeignKey<ArtistProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Category>(entity =>
        {
            entity.Property(c => c.Name)
                .IsRequired()
                .HasMaxLength(60);

            entity.HasIndex(c => c.Name)
                .IsUnique()
                .HasDatabaseName("IX_Categories_Name_Unique");
        });

        builder.Entity<Medium>(entity =>
        {
            entity.Property(m => m.Name)
                .IsRequired()
                .HasMaxLength(60);

            entity.HasIndex(m => m.Name)
                .IsUnique()
                .HasDatabaseName("IX_Mediums_Name_Unique");
        });

        builder.Entity<Artwork>(entity =>
        {
            entity.Property(a => a.Title)
                .IsRequired()
                .HasMaxLength(120);

            entity.Property(a => a.Description)
                .IsRequired()
                .HasMaxLength(2000);

            entity.Property(a => a.City)
                .IsRequired()
                .HasMaxLength(60);

            entity.Property(a => a.Dimensions)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(a => a.PriceType)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            entity.Property(a => a.Price)
                .HasColumnType("decimal(12,2)");

            entity.Property(a => a.Status)
                .HasConversion<string>()
                .HasMaxLength(30)
                .IsRequired();

            entity.HasIndex(a => new { a.Status, a.CategoryId, a.MediumId, a.City, a.Price, a.CreatedAt })
                .HasDatabaseName("IX_Artworks_GalleryFilter");

            entity.HasOne(a => a.Artist)
                .WithMany(p => p.Artworks)
                .HasForeignKey(a => a.ArtistId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Category)
                .WithMany(c => c.Artworks)
                .HasForeignKey(a => a.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Medium)
                .WithMany(m => m.Artworks)
                .HasForeignKey(a => a.MediumId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ArtworkImage>(entity =>
        {
            entity.Property(i => i.ImageUrl)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(i => i.ThumbUrl)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(i => i.Sha256)
                .HasMaxLength(64);

            entity.HasIndex(i => i.Sha256)
                .IsUnique()
                .HasFilter("\"Sha256\" IS NOT NULL")
                .HasDatabaseName("IX_ArtworkImages_Sha256_Unique");

            entity.HasOne(i => i.Artwork)
                .WithMany(a => a.Images)
                .HasForeignKey(i => i.ArtworkId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Report>(entity =>
        {
            entity.Property(r => r.ReporterId)
                .IsRequired();

            entity.Property(r => r.Reason)
                .HasConversion<string>()
                .HasMaxLength(40)
                .IsRequired();

            entity.Property(r => r.Details)
                .HasMaxLength(500);

            entity.HasIndex(r => new { r.ArtworkId, r.ReporterId })
                .IsUnique()
                .HasDatabaseName("IX_Reports_ArtworkId_ReporterId_Unique");

            entity.HasOne(r => r.Artwork)
                .WithMany(a => a.Reports)
                .HasForeignKey(r => r.ArtworkId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.Reporter)
                .WithMany()
                .HasForeignKey(r => r.ReporterId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Inquiry>(entity =>
        {
            entity.Property(i => i.VisitorName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(i => i.VisitorEmail)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(i => i.Message)
                .IsRequired()
                .HasMaxLength(1500);

            entity.HasOne(i => i.Artwork)
                .WithMany(a => a.Inquiries)
                .HasForeignKey(i => i.ArtworkId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.SenderUser)
                .WithMany()
                .HasForeignKey(i => i.SenderUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
