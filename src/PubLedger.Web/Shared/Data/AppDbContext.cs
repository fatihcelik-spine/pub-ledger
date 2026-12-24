using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PubLedger.Web.Shared.Identity;
using AppRoles = PubLedger.Core.Shared.Roles;

namespace PubLedger.Web.Shared.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<long>, long>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Identity tablo adlarını açıkça verdiği için snake_case kuralı onlara uygulanmaz.
        builder.Entity<AppUser>(user =>
        {
            user.ToTable("users");
            user.Property(u => u.DisplayName).HasMaxLength(100);
            user.HasIndex(u => u.NormalizedUserName).HasDatabaseName("ix_users_normalized_user_name").IsUnique();
            user.HasIndex(u => u.NormalizedEmail).HasDatabaseName("ix_users_normalized_email");
        });
        builder.Entity<IdentityRole<long>>(role =>
        {
            role.ToTable("roles");
            role.HasIndex(r => r.NormalizedName).HasDatabaseName("ix_roles_normalized_name").IsUnique();
            role.HasData(AppRoles.All.Select((name, index) => new IdentityRole<long>
            {
                Id = index + 1,
                Name = name,
                NormalizedName = new UserNameNormalizer().NormalizeName(name),
                ConcurrencyStamp = $"role-{index + 1}",
            }));
        });
        builder.Entity<IdentityUserRole<long>>(userRole =>
        {
            userRole.ToTable("user_roles");
            // Her hesabın en çok bir rolü olur (spec 0001, R-1).
            userRole.HasIndex(ur => ur.UserId).IsUnique();
        });
        builder.Entity<IdentityUserClaim<long>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<long>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<long>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<long>>().ToTable("role_claims");
    }
}
