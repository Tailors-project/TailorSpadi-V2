using Microsoft.EntityFrameworkCore;
using Npgsql;
using TailorSpadi.Application.Time;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Infrastructure.Persistence;

/// <summary>
/// The single database context. Tenant-owned sets are filtered by the resolved tenant (and return nothing
/// when no tenant is resolved), and writes to another tenant's records are rejected before they reach the database.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenantContext, TimeProvider clock, BusinessTime time)
    : DbContext(options), IAppDbContext
{
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<SupportGrant> SupportGrants => Set<SupportGrant>();
    public DbSet<AdminInvitation> AdminInvitations => Set<AdminInvitation>();
    public DbSet<SubscriptionPayment> SubscriptionPayments => Set<SubscriptionPayment>();
    public DbSet<PlanCatalog> PlanCatalogs => Set<PlanCatalog>();
    public DbSet<PersonalProfile> PersonalProfiles => Set<PersonalProfile>();
    public DbSet<User> Users => Set<User>();
    public DbSet<CatalogStyle> CatalogStyles => Set<CatalogStyle>();
    public DbSet<CatalogImage> CatalogImages => Set<CatalogImage>();
    public DbSet<GalleryStyle> GalleryStyles => Set<GalleryStyle>();
    public DbSet<CatalogCategory> CatalogCategories => Set<CatalogCategory>();
    public DbSet<PlatformCategory> PlatformCategories => Set<PlatformCategory>();
    public DbSet<DesignRequest> DesignRequests => Set<DesignRequest>();
    public DbSet<ShopOrder> Orders => Set<ShopOrder>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ShoppingCart> Carts => Set<ShoppingCart>();
    public DbSet<WalkInCustomer> WalkInCustomers => Set<WalkInCustomer>();
    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();
    public DbSet<MeasurementProfile> MeasurementProfiles => Set<MeasurementProfile>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantMembership> TenantMemberships => Set<TenantMembership>();
    public DbSet<StaffInvitation> StaffInvitations => Set<StaffInvitation>();
    public DbSet<StaffEmployment> StaffEmployments => Set<StaffEmployment>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    // Read by the query filter for each context instance, so every request filters by its own tenant.
    private Guid? CurrentTenantId => tenantContext.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<PersonalProfile>().HasOne<User>().WithOne().HasForeignKey<PersonalProfile>(p => p.Id);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Fails closed: without a resolved tenant the comparison with NULL matches nothing.
        modelBuilder.Entity<TenantMembership>().HasQueryFilter(m => m.TenantId == CurrentTenantId);
        modelBuilder.Entity<PlanCatalog>().Property(row => row.Id).ValueGeneratedNever();
        modelBuilder.Entity<PlanCatalog>().Property(row => row.Revision).IsConcurrencyToken();
        modelBuilder.Entity<Tenant>().HasIndex(t => t.SuspensionEndsUtc);
        modelBuilder.Entity<Tenant>().HasIndex(t => t.SubscriptionDueUtc);
        var payments = modelBuilder.Entity<SubscriptionPayment>();
        payments.HasQueryFilter(p => p.TenantId == CurrentTenantId);
        payments.HasIndex(p => p.Reference).IsUnique().HasFilter("\"Rejection\" IS NULL");
        payments.HasIndex(p => new { p.TenantId, p.SubmittedAtUtc });
        payments.HasOne<Tenant>().WithMany().HasForeignKey(p => p.TenantId).OnDelete(DeleteBehavior.Restrict);
        var tickets = modelBuilder.Entity<SupportTicket>();
        tickets.HasIndex(row => row.Reference).IsUnique();
        tickets.HasIndex(row => new { row.TenantId, row.UpdatedAtUtc });
        tickets.HasIndex(row => row.TokenHash);
        tickets.Property(row => row.Screenshots).HasColumnType("bytea[]");
        tickets.Property(row => row.Revision).IsConcurrencyToken();
        var grants = modelBuilder.Entity<SupportGrant>();
        grants.HasIndex(row => new { row.AdministratorId, row.TenantId });
        grants.Property(row => row.Revision).IsConcurrencyToken();
        modelBuilder.Entity<AdminInvitation>().HasIndex(row => row.NormalizedEmail)
            .IsUnique().HasFilter("\"ClosedAtUtc\" IS NULL");
        modelBuilder.Entity<StaffInvitation>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<StaffEmployment>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<CatalogStyle>().HasQueryFilter(entity => entity.TenantId == CurrentTenantId);
        modelBuilder.Entity<CatalogImage>().HasQueryFilter(entity => entity.TenantId == CurrentTenantId);
        modelBuilder.Entity<CatalogCategory>().HasQueryFilter(entity => entity.TenantId == CurrentTenantId);
        modelBuilder.Entity<DesignRequest>().HasQueryFilter(entity => entity.TenantId == CurrentTenantId);
        modelBuilder.Entity<ShopOrder>().HasQueryFilter(entity => entity.TenantId == CurrentTenantId);
        modelBuilder.Entity<Notification>().HasQueryFilter(entity => entity.TenantId == CurrentTenantId);
        modelBuilder.Entity<ShoppingCart>().HasQueryFilter(entity => entity.TenantId == CurrentTenantId);
        modelBuilder.Entity<WalkInCustomer>().HasQueryFilter(entity => entity.TenantId == CurrentTenantId);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceTenantWrites();
        var now = clock.GetUtcNow().UtcDateTime;
        var shops = PlanEnforcement.Prepare(this);
        bool enforce = shops.Length > 0 && await PlanCatalogs.AnyAsync(p => p.ActivatedAtUtc <= now, cancellationToken);
        await using var transaction = enforce && Database.CurrentTransaction == null
            ? await Database.BeginTransactionAsync(cancellationToken) : null;
        if (enforce)
        {
            foreach (var shop in shops)
            {
                await PlanEnforcement.Check(this, shop, time, now, cancellationToken);
            }
        }
        await QueueNotifications.CaptureAsync(this, now, cancellationToken);
        int saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (enforce && acceptAllChangesOnSuccess)
        {
            foreach (var shop in shops)
            {
                await PlanEnforcement.NotifyAsync(this, shop, time, now, cancellationToken);
            }
            if (ChangeTracker.HasChanges())
            {
                saved += await base.SaveChangesAsync(true, cancellationToken);
            }
        }
        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return saved;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new InvalidOperationException("Use SaveChangesAsync to apply tenant, plan and notification checks.");

    // Serialize admin changes so concurrent demotions cannot remove the last Super Admin.
    public Task RefreshUsageAsync(Guid shop, CancellationToken ct) =>
        PlanEnforcement.NotifyAsync(this, shop, time, clock.GetUtcNow().UtcDateTime, ct);

    public async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> LockStorageAsync(Guid shop, CancellationToken ct)
    {
        var tx = await Database.BeginTransactionAsync(ct);
        try
        {
            await Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({shop.ToString()}, 9))", ct);
            return tx;
        }
        catch
        {
            await tx.DisposeAsync();
            throw;
        }
    }

    public async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> LockAdministratorsAsync(CancellationToken ct)
    {
        var transaction = await Database.BeginTransactionAsync(ct);
        try
        {
            await Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(472907)", ct);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> LockOnboardingAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var transaction = await Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"Users\" WHERE \"Id\" = {userId} FOR UPDATE", cancellationToken);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public bool IsUniqueViolation(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return true;
            }
        }

        return false;
    }

    public void DiscardChanges() => ChangeTracker.Clear();

    public bool IsForeignKeyViolation(Exception exception) =>
        exception.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation };

    public async Task RevokeRefreshFamilyAsync(Guid familyId, DateTime revokedAtUtc, CancellationToken cancellationToken)
    {
        await RefreshTokens.Where(token => token.FamilyId == familyId && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(token => token.RevokedAtUtc, revokedAtUtc), cancellationToken);
    }

    /// <summary>
    /// Inside a tenant request every written tenant-owned record must belong to that tenant. Platform requests
    /// (no tenant) cannot be checked here and instead rely on explicit handler-level predicates.
    /// </summary>
    private void EnforceTenantWrites()
    {
        foreach (var entry in ChangeTracker.Entries<AuditLogEntry>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException("Audit records cannot be changed or removed.");
            }

            if (entry.State == EntityState.Added && tenantContext.TenantId is { } shop
                && entry.Entity.TenantId is { } target && target != shop)
            {
                throw new InvalidOperationException("An audit entry targeting another tenant was blocked.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<Tenant>().Where(entry => entry.State == EntityState.Modified))
        {
            var subdomain = entry.Property(tenant => tenant.Subdomain);
            if (subdomain.OriginalValue is not null && subdomain.IsModified)
            {
                throw new InvalidOperationException("An assigned business subdomain cannot be changed.");
            }

            if (tenantContext.TenantId is { } currentTenant && entry.Entity.Id != currentTenant)
            {
                throw new InvalidOperationException("A write targeting another tenant was blocked.");
            }
        }

        if (tenantContext.TenantId is not { } tenantId)
        {
            return;
        }

        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            bool written = entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted;
            if (!written)
            {
                continue;
            }

            bool movedTenant = entry.State == EntityState.Modified && entry.Property(nameof(ITenantOwned.TenantId)).IsModified;
            if (entry.Entity.TenantId != tenantId || movedTenant)
            {
                throw new InvalidOperationException("A write targeting another tenant was blocked.");
            }
        }
    }
}
