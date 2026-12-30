using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record RepeatOrder(Guid Id, bool Management, long? CartRevision) : ICommand<OrderLine[]>;

public sealed class RepeatOrderHandler(IAppDbContext db, CommerceAccess access) : ICommandHandler<RepeatOrder, OrderLine[]>
{
    public async ValueTask<OrderLine[]> Handle(RepeatOrder request, CancellationToken ct)
    {
        Guid tenant = request.Management ? access.Require(CreateWalkIns) : access.TenantId;
        Guid user = access.UserId;
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(row => row.Id == request.Id
            && row.TenantId == tenant && (request.Management || row.UserId == user), ct) ?? throw CommerceInput.NotFound();
        var lines = JsonSerializer.Deserialize<OrderLine[]>(order.ItemsJson)!;
        var styles = await CartPricing.StylesAsync(db, tenant, lines.Where(row => row.StyleId.HasValue)
            .Select(row => row.StyleId!.Value).Distinct().ToArray(), ct);

        // Require fresh wearer selection. Custom work needs a new price and fabric agreement.
        var draft = new List<OrderLine>();
        var changes = JsonSerializer.Deserialize<OrderChanges>(order.ChangesJson)!;
        int offset = 0;
        foreach (var original in lines)
        {
            var groups = Enumerable.Range(offset, original.Quantity)
                .GroupBy(index => changes.Instructions.GetValueOrDefault(index, original.Instructions));
            offset += original.Quantity;
            foreach (var group in groups)
            {
                var line = original with { Quantity = group.Count(), Instructions = group.Key };
                if (line.StyleId is not Guid id)
                {
                    draft.Add(new(null, line.Name, line.Quantity, 0, null, line.Options, line.Instructions, line.RequiredMeasurements, [], null));
                    continue;
                }

                styles.TryGetValue(id, out var style);
                var options = CartPricing.ValidateOptions(line.Options, style);
                var details = style!.Details;
                draft.Add(new(id, details.Name, line.Quantity, details.Price!.Value, details.ProductionDays, options,
                    line.Instructions, details.RequiredMeasurements, [], null, FabricProvider: details.FabricProvider,
                    FabricPrice: details.FabricPrice, MeasurementGuide: details.MeasurementGuide));
            }
        }

        if (request.Management || draft.Any(row => !row.StyleId.HasValue))
        {
            return draft.ToArray();
        }

        var cart = await db.Carts.SingleOrDefaultAsync(row => row.TenantId == tenant && row.UserId == user, ct);
        if ((cart?.Revision ?? 0) != request.CartRevision)
        {
            throw ProblemException.Conflict("cart_changed", "Your cart changed. Review the cart before adding another copy.");
        }

        if (cart is null)
        {
            cart = new ShoppingCart { TenantId = tenant, UserId = user };
            db.Carts.Add(cart);
        }

        var content = new CartContents(cart);
        foreach (var line in draft)
        {
            var style = styles[line.StyleId!.Value];
            content.Add(new CartLine(Guid.NewGuid(), style.Id, line.Name, style.Slug, line.Price, line.Quantity,
                line.Options, line.Instructions, null));
        }

        content.Save();
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || db.IsUniqueViolation(ex))
        {
            throw ProblemException.Conflict("cart_changed", "Review your cart before adding another copy.");
        }

        return draft.ToArray();
    }
}
