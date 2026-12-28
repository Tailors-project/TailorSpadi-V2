using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record GetDocuments(bool Management, Guid OrderId, string Kind) : IQuery<DocumentBatch>;
public sealed record PrintedVersion(int Version, DateTime AtUtc, string By, Guid? Actor, string Action,
    JsonElement Content, bool Superseded, int[] FabricPhotos,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    decimal? Paid);
public sealed record PrintableDocument(string Kind, int[] Photos, PrintedVersion[] Versions);
public sealed record DocumentBatch(List<PrintableDocument> Records, List<string> Images);

public sealed class DocumentQueries(IAppDbContext db, CommerceAccess access)
    : IQueryHandler<GetDocuments, DocumentBatch>
{
    public async ValueTask<DocumentBatch> Handle(GetDocuments request, CancellationToken ct)
    {
        if (request.Kind != "confirmation" && (!request.Management || request.Kind is not ("sheet" or "label")))
        {
            throw CommerceInput.NotFound();
        }

        Guid tenant = request.Management ? access.Require(PrintOrders) : access.TenantId;
        Guid user = access.UserId;
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(row => row.Id == request.OrderId
            && row.TenantId == tenant && (request.Management || row.UserId == user), ct);
        if (order == null || order.CompletionDates.Length == 0)
        {
            throw CommerceInput.NotFound();
        }

        if (request.Management && request.Kind == "confirmation")
        {
            access.Require(ViewCustomers);
        }
        bool showPaid = request.Kind == "confirmation" && (!request.Management || access.Can(ViewBalances)) && await PaymentSettings.EnabledAsync(db, tenant, ct);
        var changes = OrderDocuments.Read(order);
        var lines = JsonSerializer.Deserialize<OrderLine[]>(order.ItemsJson)!
            .SelectMany(line => Enumerable.Repeat(line, line.Quantity)).ToArray();
        var documents = new List<PrintableDocument>();
        var images = new List<string>();
        foreach (var group in changes.Documents.Where(row => row.Kind == request.Kind)
            .GroupBy(row => row.Garment))
        {
            int? index = group.Key;
            // A number on a printed copy must survive changes to payment visibility.
            var visible = group.Select((row, i) => (Row: row, Version: i + 1))
                .Where(entry => showPaid || !entry.Row.PaymentOnly).ToArray();
            var versions = visible.Select(entry =>
            {
                var row = entry.Row;
                return new PrintedVersion(entry.Version, row.AtUtc, row.Management ? "Tailor" : "Customer",
                    request.Management ? row.Actor : null, row.Action, row.Content, entry.Version != visible[^1].Version,
                    row.Content.TryGetProperty("photoIds", out var ids)
                        ? ids.EnumerateArray().Select(id => Image(changes.DocumentPhotos[id.GetInt32()])).ToArray() : [], showPaid ? row.Paid : null);
            });
            int[] photos = [];
            if (index.HasValue && request.Kind == "sheet")
            {
                var line = lines[index.Value];
                photos = line.CoverId is Guid cover && changes.Covers.TryGetValue(cover, out var image)
                    ? [Image(image)] : (line.Photos ?? []).Select(Image).ToArray();
            }

            documents.Add(new(request.Kind, photos, versions.ToArray()));
        }

        return new(documents, images);

        int Image(string value)
        {
            int index = images.IndexOf(value);
            if (index >= 0)
            {
                return index;
            }

            images.Add(value);
            return images.Count - 1;
        }
    }
}
