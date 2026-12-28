using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record FabricDetails(string? Type, string? Colour, decimal? Quantity, string? Unit, string? Notes,
    decimal? Remaining, string? Disposition, string[]? Photos);
public sealed record Preparation(string Wearer, string[] RequiredMeasurements, Dictionary<string, decimal> Measurements,
    string Unit, string FabricProvider, DateTime? ReceivedAtUtc, Guid? ReceivedBy, FabricDetails? Fabric, string? MeasurementGuide);
public sealed record PreparationInput(int Revision, string Wearer, string[] RequiredMeasurements,
    Dictionary<string, decimal> Measurements, string Unit, string FabricProvider, bool Receive, FabricDetails? Fabric, string? MeasurementGuide,
    string? CorrectionReason = null);
public sealed record PrepareGarment(Guid OrderId, int Index, PreparationInput Input) : ICommand<OrderView>;

public sealed class PrepareGarmentHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock, IImageProcessor images)
    : ICommandHandler<PrepareGarment, OrderView>
{
    public async ValueTask<OrderView> Handle(PrepareGarment request, CancellationToken ct)
    {
        Guid tenant = access.Require(EditOrders);
        var order = await db.Orders.SingleOrDefaultAsync(row => row.Id == request.OrderId && row.TenantId == tenant, ct)
            ?? throw CommerceInput.NotFound();
        var input = request.Input;
        if (order.Status != OrderStatus.Accepted || input.Revision != order.Revision)
        {
            throw ProblemException.Conflict("order_changed", "Refresh and choose an accepted order.");
        }

        if (request.Index < 0 || request.Index >= order.Quantity)
        {
            throw CommerceInput.NotFound();
        }

        var changes = OrderDocuments.Read(order);
        if (changes.Blocked(request.Index))
        {
            throw ChangeOrderHandler.Outdated();
        }

        var view = OrderRequestsHandler.View(order, true);
        var garment = view.Garments[request.Index];
        var line = view.Items[garment.ItemIndex];
        var previous = garment.Preparation;
        string provider = input.FabricProvider;
        ValidatePrice(provider, line.Price, line.FabricPrice);
        if ((order.UserId.HasValue && line.FabricProvider != "undecided" && line.FabricProvider != provider)
            || (provider != "customer" && (input.Receive || previous?.ReceivedAtUtc != null)))
        {
            throw ProblemException.BadRequest("invalid_provider", "Keep the advertised fabric arrangement. Only customer fabric can be received.");
        }

        CommerceInput.CheckUnit(input.Unit);
        var fields = MeasurementSettings.ValidateFields(input.RequiredMeasurements);
        var values = CommerceInput.ReadMeasurements(CommerceInput.Measurements(input.Measurements));
        var now = clock.GetUtcNow().UtcDateTime;
        var records = JsonSerializer.Deserialize<Dictionary<int, Preparation>>(order.PreparationJson)!;
        records[request.Index] = new(CommerceInput.Text(input.Wearer, 160, "wearer name"), fields, values,
            input.Unit, provider, previous?.ReceivedAtUtc ?? (input.Receive ? now : null),
            previous?.ReceivedBy ?? (input.Receive ? access.UserId : null), Fabric(input.Fabric, previous?.Fabric),
            CommerceInput.Text(input.MeasurementGuide, 1000, "measurement instructions", false));
        if (garment.Started)
        {
            var current = records[request.Index];
            if (previous is null || current.FabricProvider != previous.FabricProvider || WorkshopHandler.Missing(current))
            {
                throw ProblemException.BadRequest("locked_garment", "Keep the fabric provider and complete all required measurements.");
            }

            if (previous.Wearer != current.Wearer || previous.Unit != current.Unit || previous.MeasurementGuide != current.MeasurementGuide
                || !previous.RequiredMeasurements.SequenceEqual(fields) || !previous.Measurements.OrderBy(pair => pair.Key).SequenceEqual(values.OrderBy(pair => pair.Key)))
            {
                var snapshot = new MeasurementSnapshot(previous.Wearer, previous.Unit, previous.RequiredMeasurements,
                    previous.Measurements, previous.MeasurementGuide);
                changes.Events.Add(new(Guid.NewGuid(), access.UserId, true, now, "Measurements corrected", request.Index,
                    CommerceInput.Text(input.CorrectionReason, 500, "correction reason"), Previous: snapshot));
            }
        }

        order.PreparationJson = JsonSerializer.Serialize(records);
        changes.Events.Add(new(Guid.NewGuid(), access.UserId, true, now,
            input.Receive && previous?.ReceivedAtUtc is null ? "Fabric received" : "Garment updated", request.Index, ""));
        OrderDocuments.Record(order, changes);
        order.PreparationVersion++;
        await MeasurementSettings.RememberAsync(db, tenant, fields, now, ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ProblemException.Conflict("order_changed", "Refresh before saving the garment again.");
        }

        return access.Visible(OrderRequestsHandler.View(order, true), true);
    }

    internal static void ValidatePrice(string provider, decimal price, decimal? fabric)
    {
        if (provider is not ("tailor" or "customer" or "undecided")
            || fabric is { } cost && (provider != "tailor" || cost < 0 || cost > price || decimal.Round(cost, 2) != cost))
        {
            throw ProblemException.BadRequest("invalid_fabric", "Choose a fabric provider and keep fabric cost within the agreed price.");
        }
    }

    private FabricDetails? Fabric(FabricDetails? fabric, FabricDetails? previous)
    {
        if (fabric is null)
        {
            return null;
        }

        if (fabric.Quantity is <= 0 || fabric.Remaining is < 0 || fabric.Remaining > fabric.Quantity
            || fabric.Disposition is not (null or "none" or "returned" or "stored" or "awaiting collection")
            || fabric.Photos is { Length: > 3 })
        {
            throw ProblemException.BadRequest("invalid_fabric", "Check the quantities, leftover details and limit photos to three.");
        }

        return fabric with
        {
            Type = CommerceInput.Text(fabric.Type, 100, "fabric type", false),
            Colour = CommerceInput.Text(fabric.Colour, 80, "colour", false),
            Unit = CommerceInput.Text(fabric.Unit, 40, "fabric unit", false),
            Notes = CommerceInput.Text(fabric.Notes, 1000, "fabric notes", false),
            Photos = OrderPhotos.Read(images, fabric.Photos, previous?.Photos)
        };
    }
}
