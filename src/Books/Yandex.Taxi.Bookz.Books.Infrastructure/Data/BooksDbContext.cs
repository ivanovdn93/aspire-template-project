using Microsoft.EntityFrameworkCore;
using Yandex.Taxi.Bookz.Books.Domain.Entities;

namespace Yandex.Taxi.Bookz.Books.Infrastructure.Data;

public sealed class BooksDbContext(DbContextOptions<BooksDbContext> options) : DbContext(options)
{
    public DbSet<BookEntity> Books => Set<BookEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookEntity>(entity =>
        {
            entity.ToTable("Books");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(500);
            entity.Property(e => e.Author).IsRequired().HasMaxLength(300);
            entity.Property(e => e.FileName).IsRequired().HasMaxLength(255);
            entity.Property(e => e.StoredName).IsRequired().HasMaxLength(512);
            entity.Property(e => e.ContentType).IsRequired().HasMaxLength(150);

            // Books are always queried per owner, newest first.
            entity.HasIndex(e => new { e.OwnerId, e.CreatedAt });
        });

        base.OnModelCreating(modelBuilder);
    }
}
