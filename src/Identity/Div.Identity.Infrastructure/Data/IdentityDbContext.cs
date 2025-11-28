using Div.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Div.Identity.Infrastructure.Data;

public partial class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public virtual DbSet<UserEntity> UserEntities { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserEntity>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("constraint_fb");

            entity.ToTable("user_entity");

            entity.HasIndex(e => e.Email, "idx_user_email");

            entity.HasIndex(e => new { e.RealmId, e.ServiceAccountClientLink }, "idx_user_service_account");

            entity.HasIndex(e => new { e.RealmId, e.EmailConstraint }, "uk_dykn684sl8up1crfei6eckhd7").IsUnique();

            entity.HasIndex(e => new { e.RealmId, e.Username }, "uk_ru8tt6t700s9v50bu18ws5ha6").IsUnique();

            entity.Property(e => e.Id)
                .HasMaxLength(36)
                .HasColumnName("id");
            entity.Property(e => e.CreatedTimestamp).HasColumnName("created_timestamp");
            entity.Property(e => e.Email)
                .HasMaxLength(255)
                .HasColumnName("email");
            entity.Property(e => e.EmailConstraint)
                .HasMaxLength(255)
                .HasColumnName("email_constraint");
            entity.Property(e => e.EmailVerified)
                .HasDefaultValue(false)
                .HasColumnName("email_verified");
            entity.Property(e => e.Enabled)
                .HasDefaultValue(false)
                .HasColumnName("enabled");
            entity.Property(e => e.FederationLink)
                .HasMaxLength(255)
                .HasColumnName("federation_link");
            entity.Property(e => e.FirstName)
                .HasMaxLength(255)
                .HasColumnName("first_name");
            entity.Property(e => e.LastName)
                .HasMaxLength(255)
                .HasColumnName("last_name");
            entity.Property(e => e.NotBefore)
                .HasDefaultValue(0)
                .HasColumnName("not_before");
            entity.Property(e => e.RealmId)
                .HasMaxLength(255)
                .HasColumnName("realm_id");
            entity.Property(e => e.ServiceAccountClientLink)
                .HasMaxLength(255)
                .HasColumnName("service_account_client_link");
            entity.Property(e => e.Username)
                .HasMaxLength(255)
                .HasColumnName("username");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
