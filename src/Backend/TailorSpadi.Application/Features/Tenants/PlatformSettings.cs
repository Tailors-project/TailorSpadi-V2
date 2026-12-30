using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Subscriptions;
using TailorSpadi.Application.Features.Staff;
using TailorSpadi.Domain.Identity;
using TailorSpadi.Domain.Tenancy;

namespace TailorSpadi.Application.Features.Tenants;

public sealed record PlatformSettings
{
    public string Name { get; init; } = "TailorSpadi";
    public string Contact { get; init; } = "";
    public string Logo { get; init; } = "";
    public string Favicon { get; init; } = "";
    public string Country { get; init; } = "Nigeria";
    public string Currency { get; init; } = "NGN";
    public string TimeZone { get; init; } = "Africa/Lagos";
    public bool Registration { get; init; } = true;
    public string PaymentInstructions { get; init; } = "";
    public bool EmailReminders { get; init; } = true;
    public string SupportEmail { get; init; } = "";
    public string SupportPhone { get; init; } = "";
    public string[] Categories { get; init; } = ["Account and login", "Orders and production", "Subscription and billing",
        "Technical issues", "Feature suggestions", "Other"];
    public int UploadKb { get; init; } = 2048;
    public int Quality { get; init; } = 86;
    public string[] Formats { get; init; } = ["Png", "Jpeg", "Webp"];
    public bool Maintenance { get; init; }
    public string Announcement { get; init; } = "";
    public string Terms { get; init; } = "";
    public string Privacy { get; init; } = "";
}

public sealed class PlatformPolicy
{
    public PlatformSettings Settings { get; private set; } = new();

    public string? LogoUrl => Settings.Logo.Length == 0 ? null : "data:image/png;base64," + Settings.Logo;
    public string Contact => string.Join(" · ", new[] { Settings.Contact, Settings.SupportEmail, Settings.SupportPhone }
        .Where(value => !string.IsNullOrWhiteSpace(value)));

    public async Task Load(IAppDbContext db, CancellationToken ct)
    {
        var json = await db.PlanCatalogs.AsNoTracking().Select(p => p.SettingsJson).SingleOrDefaultAsync(ct);
        Settings = json == null ? new() : JsonSerializer.Deserialize<PlatformSettings>(json)!;
    }
}

public sealed record SettingsChange(int Revision, bool Confirm, PlatformSettings? Settings = null);

public sealed class PlatformManagement(IAppDbContext db, ICurrentUser user, PlanManagement plans, TimeProvider clock,
    SubscriptionLifecycle lifecycle, IImageProcessor images)
{
    private static ProblemException Invalid(string message) => ProblemException.BadRequest("platform_input", message);

    public async Task<object> Read(CancellationToken ct)
    {
        await plans.RequireAdministrator(ct, true);
        var catalog = await db.PlanCatalogs.AsNoTracking().SingleOrDefaultAsync(ct) ?? new PlanCatalog();
        return new
        {
            catalog.Revision, catalog.ActivatedAtUtc, Settings = JsonSerializer.Deserialize<PlatformSettings>(catalog.SettingsJson),
            Priced = catalog.Plans().Where(p => p.Prices.Any(price => price.Enabled)).Select(p => p.Name),
            Bank = catalog.Accounts().SingleOrDefault(a => a.Active && a.Primary),
            Eligible = await db.Tenants.CountAsync(t => t.LaunchEligible && t.Status != TenantStatus.Deactivated, ct)
        };
    }

    public async Task Change(SettingsChange input, bool launch, CancellationToken ct)
    {
        await using var tx = await db.LockAdministratorsAsync(ct);
        await plans.RequireAdministrator(ct, true);
        var catalog = await db.PlanCatalogs.SingleOrDefaultAsync(ct);
        if (catalog == null)
        {
            catalog = new PlanCatalog();
            db.PlanCatalogs.Add(catalog);
        }
        if (launch && catalog.ActivatedAtUtc != null)
        {
            return;
        }
        if (catalog.Revision != input.Revision)
        {
            throw ProblemException.Conflict("settings_changed", "Settings changed. Refresh to review the latest values.");
        }
        if (!input.Confirm)
        {
            throw Invalid("Review and confirm the change.");
        }
        if (launch)
        {
            await Launch(catalog, ct);
        }
        else
        {
            var before = JsonSerializer.Deserialize<PlatformSettings>(catalog.SettingsJson)!;
            var settings = Validate(input.Settings ?? throw Invalid("Provide the settings."), before);
            catalog.SettingsJson = JsonSerializer.Serialize(settings);
            foreach (var property in typeof(PlatformSettings).GetProperties())
            {
                var oldValue = JsonSerializer.Serialize(property.GetValue(before));
                var newValue = JsonSerializer.Serialize(property.GetValue(settings));
                if (oldValue != newValue)
                {
                    bool text = property.Name is not ("Logo" or "Favicon");
                    db.Audit(clock, "admin.settings", user.Id, null, property.Name,
                        previousValue: text && oldValue.Length <= 200 ? oldValue : null,
                        newValue: text && newValue.Length <= 200 ? newValue : null);
                }
            }
        }
        catalog.Revision++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private PlatformSettings Validate(PlatformSettings input, PlatformSettings before)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Any(char.IsControl) || input.Name.Length > 80 || input.Country is not "Nigeria" ||
            input.Currency is not "NGN" || string.IsNullOrEmpty(input.TimeZone) || (input.TimeZone != "UTC" && !input.TimeZone.Contains('/')) || !TimeZoneInfo.TryFindSystemTimeZoneById(input.TimeZone, out _) ||
            input.SupportEmail == null || input.SupportEmail.Length > 0 && !MailAddress.TryCreate(input.SupportEmail, out _) ||
            input.Categories is not { Length: > 0 and <= 30 } || input.Categories.Any(c => string.IsNullOrWhiteSpace(c) || c.Length > 60) ||
            input.Formats is not { Length: > 0 and <= 3 } || input.Formats.Any(f => f is not ("Png" or "Jpeg" or "Webp")) ||
            input.UploadKb is < 1 or > 2048 || input.Quality is < 40 or > 100 ||
            new[] { input.Contact, input.PaymentInstructions, input.SupportPhone, input.Announcement }.Any(s => s == null || s.Length > 2000) ||
            input.Terms == null || input.Privacy == null || input.Terms.Length > 50000 || input.Privacy.Length > 50000)
        {
            throw Invalid("Check the platform details, support categories, time zone and upload settings.");
        }
        string Icon(string value, string previous)
        {
            if (value == "" || value == previous)
            {
                return value;
            }
            try
            {
                var bytes = Convert.FromBase64String(value ?? "");
                return Convert.ToBase64String(images.ProcessLogo(bytes).Content);
            }
            catch (Exception ex) when (ex is InvalidImageException or FormatException)
            {
                throw Invalid("Choose a supported logo or favicon within the upload limit.");
            }
        }
        return input with { Name = input.Name.Trim(), Categories = input.Categories.Select(c => c.Trim()).Distinct().ToArray(),
            Logo = Icon(input.Logo, before.Logo), Favicon = Icon(input.Favicon, before.Favicon) };
    }

    private async Task Launch(PlanCatalog catalog, CancellationToken ct)
    {
        var terms = catalog.Plans();
        if (!terms.Any(p => p.Prices.Any(price => price.Enabled && price.Amount > 0)) ||
            !catalog.Accounts().Any(a => a.Active && a.Primary))
        {
            throw Invalid("Enable a paid price and verify an active primary bank account before launch.");
        }
        var now = clock.GetUtcNow().UtcDateTime;
        catalog.ActivatedAtUtc = now;
        var professional = terms.Single(p => p.Id == "professional");
        var freeShops = await db.Tenants.Where(t => !t.LaunchEligible &&
            (t.Status == TenantStatus.Active || t.Status == TenantStatus.Suspended)).Select(t => t.Id).ToListAsync(ct);
        foreach (var id in freeShops)
        {
            await StaffMemberships.SuspendForFreePlanAsync(db, id, now, ct);
        }
        var shops = await db.Tenants.Where(t => t.LaunchEligible && t.Status != TenantStatus.Deactivated).ToListAsync(ct);
        foreach (var shop in shops)
        {
            var state = Subscription.Read(shop.SubscriptionJson);
            if (state.Periods.Count != 0)
            {
                continue;
            }
            state.Periods.Add(new(Guid.NewGuid(), "Complimentary", professional, now, now.AddDays(30)));
            lifecycle.Store(shop, state, now);
            lifecycle.Notify(shop, $"Your complimentary 30 days of {professional.Name} access have started. Your free trial is still available afterward.", now);
            db.Audit(clock, "subscription.complimentary", user.Id, shop.Id, professional.Name);
        }
        db.Audit(clock, "admin.commercial-launch", user.Id, null, $"Eligible businesses: {shops.Count}");
    }
}
