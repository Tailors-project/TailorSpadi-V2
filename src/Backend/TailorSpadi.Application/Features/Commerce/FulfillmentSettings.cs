using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record FulfillmentSettings(bool Pickup, bool Delivery, int Version);
public sealed record GetFulfillmentSettings(bool Management) : IQuery<FulfillmentSettings>;
public sealed record SaveFulfillmentSettings(FulfillmentSettings Input) : ICommand<FulfillmentSettings>;

public sealed class FulfillmentSettingsHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock)
    : IQueryHandler<GetFulfillmentSettings, FulfillmentSettings>, ICommandHandler<SaveFulfillmentSettings, FulfillmentSettings>
{
    public async ValueTask<FulfillmentSettings> Handle(GetFulfillmentSettings request, CancellationToken ct)
    {
        Guid tenant = request.Management ? access.Require(ViewOrders, EditBusinessSettings) : access.TenantId;
        return await db.Tenants.Where(row => row.Id == tenant)
            .Select(row => new FulfillmentSettings(!row.PickupDisabled, row.OffersDelivery, row.FulfillmentSettingsVersion))
            .SingleAsync(ct);
    }

    public async ValueTask<FulfillmentSettings> Handle(SaveFulfillmentSettings request, CancellationToken ct)
    {
        Guid tenant = access.Require(EditBusinessSettings);
        var shop = await db.Tenants.SingleAsync(row => row.Id == tenant, ct);
        var input = request.Input;
        if (!input.Delivery && !input.Pickup)
        {
            throw ProblemException.BadRequest("missing_method", "Choose pickup, delivery or both.");
        }

        if (input.Version != shop.FulfillmentSettingsVersion)
        {
            throw Stale();
        }

        shop.OffersDelivery = input.Delivery;
        shop.PickupDisabled = !input.Pickup;
        shop.FulfillmentSettingsVersion++;
        shop.Touch(clock.GetUtcNow().UtcDateTime);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Stale();
        }

        return input with { Version = shop.FulfillmentSettingsVersion };
    }

    private static ProblemException Stale() =>
        ProblemException.Conflict("methods_changed", "Shop settings changed. Review the latest options and try again.");
}
