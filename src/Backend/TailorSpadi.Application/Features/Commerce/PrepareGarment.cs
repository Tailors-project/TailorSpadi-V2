using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record FabricDetails(string? Type, string? Colour, decimal? Quantity, string? Unit, string? Notes,
    decimal? Remaining, string? Disposition, string[]? Photos);
public sealed record Preparation(string Wearer, string[] RequiredMeasurements, Dictionary<string, decimal> Measurements,
    string Unit, string FabricProvider, DateTime? ReceivedAtUtc, Guid? ReceivedBy, FabricDetails? Fabric, string? MeasurementGuide);
public sealed record PreparationInput(int Revision, string Wearer, string[] RequiredMeasurements,
    Dictionary<string, decimal> Measurements, string Unit, string FabricProvider, bool Receive, FabricDetails? Fabric, string? MeasurementGuide);
public sealed record PrepareGarment(Guid OrderId, int Index, PreparationInput Input) : ICommand<OrderView>;

public sealed class PrepareGarmentHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock, IImageProcessor images)
    : ICommandHandler<PrepareGarment, OrderView>
{
    public async ValueTask<OrderView> Handle(PrepareGarment request, CancellationToken ct)
    {
        Guid tenant = access.RequireManager();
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

        var view = OrderRequestsHandler.View(order, true);
        var garment = view.Garments[request.Index];
        var line = view.Items[garment.ItemIndex];
        var previous = garment.Preparation;
        string provider = input.FabricProvider;
        ValidatePrice(provider, line.Price, line.FabricPrice);
        if ((line.StyleId.HasValue && line.FabricProvider != "undecided" && line.FabricProvider != provider)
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
        order.PreparationJson = JsonSerializer.Serialize(records);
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

        return OrderRequestsHandler.View(order, true);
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
            Photos = fabric.Photos?.Select(photo => Photo(photo, previous)).ToArray()
        };
    }

    private string Photo(string? photo, FabricDetails? previous)
    {
        if (!string.IsNullOrEmpty(photo) && photo.Length <= 1_500_000)
        {
            if (previous?.Photos?.Contains(photo) == true)
            {
                return photo;
            }

            try
            {
                var bytes = Convert.FromBase64String(photo[(photo.IndexOf(',') + 1)..]);
                if (bytes.Length > 1_000_000)
                {
                    throw new InvalidImageException("Image is too large.");
                }

                var image = images.ProcessFabricPhoto(bytes);
                if (image.Content.Length <= 250_000)
                {
                    return $"data:{image.ContentType};base64,{Convert.ToBase64String(image.Content)}";
                }
            }
            catch (Exception ex) when (ex is FormatException or InvalidImageException)
            {
                // Return the same safe message for corrupt and unsupported uploads.
            }
        }

        throw ProblemException.BadRequest("invalid_photo", "Choose a smaller JPEG, PNG or WebP fabric photo (up to 1 MB).");
    }
}
