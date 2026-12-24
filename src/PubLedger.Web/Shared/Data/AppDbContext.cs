using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PubLedger.Web.Shared.Identity;
using AppRoles = PubLedger.Core.Shared.Roles;

namespace PubLedger.Web.Shared.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<long>, long>(options)
{
    /// <summary>
    /// Hesap satırını açık transaction boyunca kilitler ve taze okur. İzlenen varlıklar önce bırakılır:
    /// yoksa EF, oturum doğrulamasının yüklediği eski değerleri döndürür.
    /// </summary>
    public Task<AppUser?> LockUserAsync(long id)
    {
        ChangeTracker.Clear();
        return Users.FromSql($"SELECT * FROM users WHERE id = {id} FOR UPDATE").SingleOrDefaultAsync();
    }

    /// <inheritdoc cref="LockUserAsync(long)"/>
    public Task<AppUser?> LockUserAsync(string normalizedName)
    {
        ChangeTracker.Clear();
        return Users.FromSql($"SELECT * FROM users WHERE normalized_user_name = {normalizedName} FOR UPDATE")
            .SingleOrDefaultAsync();
    }

    /// <summary>İkinci adım yalnız Sahip hesabında vardır ve orada zorunludur (spec 0002, R-1).</summary>
    public Task<bool> IsOwnerAsync(long userId) =>
        UserRoles.AnyAsync(userRole => userRole.UserId == userId
            && Roles.Any(role => role.Id == userRole.RoleId && role.Name == AppRoles.Owner));

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Her modül varlıklarının eşlemesini kendi klasöründe tutar (docs/architecture.md).
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Identity tablo adlarını açıkça verdiği için snake_case kuralı onlara uygulanmaz.
        builder.Entity<AppUser>(user =>
        {
            user.ToTable("users");
            user.Property(u => u.DisplayName).HasMaxLength(100);
            user.Property(u => u.RecoveryCodeHashes).HasDefaultValueSql("'{}'");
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
