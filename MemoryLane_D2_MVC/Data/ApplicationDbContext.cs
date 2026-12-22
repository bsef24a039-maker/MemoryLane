using MemoryLane_D2_MVC.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MemoryLane_D2_MVC.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Memory> Memories => Set<Memory>();

    public DbSet<Album> Albums => Set<Album>();

    public DbSet<MemoryPhoto> MemoryPhotos => Set<MemoryPhoto>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Album>()
            .ToTable("Albums");

        // MemoryCount is calculated by AlbumRepository using Dapper.
        builder.Entity<Album>()
            .Ignore(a => a.MemoryCount);

        builder.Entity<Memory>()
            .HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<MemoryPhoto>()
            .HasOne(p => p.Memory)
            .WithMany(m => m.Photos)
            .HasForeignKey(p => p.MemoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}