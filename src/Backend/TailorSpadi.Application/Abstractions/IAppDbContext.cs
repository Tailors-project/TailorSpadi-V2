using Microsoft.EntityFrameworkCore;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Abstractions;

/// <summary>
/// The persistence surface handlers use. Infrastructure implements it with EF Core. Tenant-owned sets
/// are filtered by the resolved tenant; code that must read across tenants says so explicitly with
/// IgnoreQueryFilters and an explicit predicate.
/// </summary>
public interface IAppDbContext
{
    DbSet<SupportTicket> SupportTickets { get; }
    DbSet<SupportGrant> SupportGrants { get; }
    DbSet<AdminInvitation> AdminInvitations { get; }
    Task RefreshUsageAsync(Guid shop, CancellationToken ct);
    Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> LockStorageAsync(Guid shop, CancellationToken ct);
    Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> LockAdministratorsAsync(CancellationToken ct);
    DbSet<SubscriptionPayment> SubscriptionPayments { get; }
    DbSet<PlanCatalog> PlanCatalogs { get; }
    DbSet<PersonalProfile> PersonalProfiles { get; }
    DbSet<User> Users { get; }
    DbSet<CatalogStyle> CatalogStyles { get; }
    DbSet<CatalogImage> CatalogImages { get; }
    DbSet<GalleryStyle> GalleryStyles { get; }
    DbSet<CatalogCategory> CatalogCategories { get; }
    DbSet<PlatformCategory> PlatformCategories { get; }
    DbSet<DesignRequest> DesignRequests { get; }
    DbSet<ShopOrder> Orders { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<ShoppingCart> Carts { get; }
    DbSet<WalkInCustomer> WalkInCustomers { get; }
    DbSet<CustomerAddress> CustomerAddresses { get; }
    DbSet<MeasurementProfile> MeasurementProfiles { get; }
    DbSet<Tenant> Tenants { get; }
    DbSet<TenantMembership> TenantMemberships { get; }
    DbSet<StaffInvitation> StaffInvitations { get; }
    DbSet<StaffEmployment> StaffEmployments { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<PasswordResetToken> PasswordResetTokens { get; }
    DbSet<AuditLogEntry> AuditLog { get; }

    Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> LockOnboardingAsync(Guid userId, CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>True when the exception was caused by a unique-constraint violation.</summary>
    bool IsUniqueViolation(Exception exception);

    bool IsForeignKeyViolation(Exception exception);

    /// <summary>Forgets all tracked changes so a failed unit of work can be retried from a clean state.</summary>
    void DiscardChanges();

    /// <summary>Immediately revokes a family with one atomic update, safe for concurrent replay detection.</summary>
    Task RevokeRefreshFamilyAsync(Guid familyId, DateTime revokedAtUtc, CancellationToken cancellationToken);
}

public static class BusinessOwnershipQueries
{
    public static Task<bool> HasBusinessAffiliationAsync(this IAppDbContext db, Guid userId, CancellationToken cancellationToken) =>
        db.TenantMemberships.IgnoreQueryFilters().AnyAsync(
            member => member.UserId == userId && member.Role != TenantRole.Customer && member.Role != TenantRole.FormerStaff,
            cancellationToken);
}
