using System.Text.Json;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.Application.Features.Commerce;

// Keep a document's history in the same optimistic write as its source order.
// Only the fields printed on that document participate in its version.
internal static class OrderDocuments
{
    internal static void Initialize(ShopOrder order)
    {
        if (order.Status == OrderStatus.Accepted)
        {
            order.ChangesJson = JsonSerializer.Serialize(Read(order));
        }
    }

    internal static OrderChanges Read(ShopOrder order)
    {
        var changes = JsonSerializer.Deserialize<OrderChanges>(order.ChangesJson)!;
        if (changes.Documents.Count == 0 && order.CompletionDates.Length > 0)
        {
            // Orders accepted before documents were introduced start at their current details.
            Capture(order, changes, true);
        }

        return changes;
    }

    internal static void RecordPayment(ShopOrder order, OrderChanges changes, DateTime now, Guid actor, bool correction)
    {
        var previous = changes.Documents.Last(row => row.Kind == "confirmation");
        decimal paid = PaymentBook.Read(order).Balance(order.Total).Paid;
        if (paid != previous.Paid)
        {
            changes.Documents.Add(previous with
            {
                AtUtc = now,
                Actor = actor,
                Management = true,
                Paid = paid,
                PaymentOnly = true,
                Action = correction ? "Payment corrected" : "Payment recorded"
            });
        }

        order.ChangesJson = JsonSerializer.Serialize(changes);
    }

    internal static void Record(ShopOrder order, OrderChanges changes)
    {
        if (order.CompletionDates.Length > 0)
        {
            Capture(order, changes, false);
        }

        order.ChangesJson = JsonSerializer.Serialize(changes);
    }

    private static void Capture(ShopOrder order, OrderChanges changes, bool initial)
    {
        var lines = JsonSerializer.Deserialize<OrderLine[]>(order.ItemsJson)!;
        var records = JsonSerializer.Deserialize<Dictionary<int, Preparation>>(order.PreparationJson)!;
        var garments = lines.SelectMany(line => Enumerable.Repeat(line, line.Quantity)).ToArray();
        var previous = changes.Documents.GroupBy(row => (row.Kind, row.Garment)).ToDictionary(group => group.Key, group => group.Last());
        var costs = garments.Select(line => line.Price).ToArray();
        decimal subtotal = changes.Subtotal(costs);
        Save("confirmation", null, new
        {
            WalkIn = order.WalkInId.HasValue,
            order.Number,
            order.CustomerName,
            order.Phone,
            order.SubmittedAtUtc,
            order.ReviewedAtUtc,
            Items = garments.Select((line, index) => new
            {
                Number = $"{order.Number}-{index + 1:D2}",
                line.Name,
                line.Price,
                Wearer = records.GetValueOrDefault(index)?.Wearer ?? line.Wearer ?? order.CustomerName,
                Due = order.CompletionDates[index],
                Cancelled = changes.Cancelled.Contains(index)
            }),
            Subtotal = subtotal,
            Discount = changes.DiscountFor(subtotal),
            Charges = order.Status == OrderStatus.Cancelled ? 0 : changes.Charges(),
            order.DeliveryFee,
            order.Total,
            Cancelled = order.Status == OrderStatus.Cancelled
        });

        for (int index = 0; index < garments.Length; index++)
        {
            var line = garments[index];
            var current = records.GetValueOrDefault(index);
            var fabric = current?.Fabric;
            string number = $"{order.Number}-{index + 1:D2}";
            string wearer = current?.Wearer ?? line.Wearer ?? order.CustomerName;
            var due = order.CompletionDates[index];
            bool cancelled = changes.Cancelled.Contains(index);
            Save("label", index, new { Number = number, line.Name, Wearer = wearer, Due = due, Cancelled = cancelled });
            Save("sheet", index, new
            {
                Number = number,
                line.Name,
                Wearer = wearer,
                Due = due,
                Cancelled = cancelled,
                OnHold = changes.OnHold.Contains(index),
                line.Options,
                Instructions = changes.Instructions.GetValueOrDefault(index) ?? line.Instructions,
                Provider = current?.FabricProvider ?? line.FabricProvider,
                current?.ReceivedAtUtc,
                Fabric = fabric is null ? null : new { fabric.Type, fabric.Colour, fabric.Quantity, fabric.Unit },
                PhotoIds = (fabric?.Photos ?? []).Select(PhotoIndex).ToArray(),
                Measurements = current?.Measurements ?? line.Measurements,
                Required = current?.RequiredMeasurements ?? line.RequiredMeasurements,
                Unit = current?.Unit ?? line.Unit ?? "in",
                Guide = current?.MeasurementGuide ?? line.MeasurementGuide
            });
        }

        int PhotoIndex(string photo)
        {
            int id = changes.DocumentPhotos.IndexOf(photo);
            if (id >= 0)
            {
                return id;
            }

            changes.DocumentPhotos.Add(photo);
            return changes.DocumentPhotos.Count - 1;
        }

        void Save(string kind, int? index, object content)
        {
            var data = JsonSerializer.SerializeToElement(content, JsonSerializerOptions.Web);
            if (previous.TryGetValue((kind, index), out var last) && JsonElement.DeepEquals(last.Content, data))
            {
                return;
            }

            var change = changes.Events.LastOrDefault(row => index == null || row.Garment == index || row.Garment == null);
            if (!initial && index != null && change?.Action == "Garment updated")
            {
                change = changes.Events.LastOrDefault(row => row.Garment == index && row.AtUtc == change.AtUtc
                    && row.Action == "Measurements corrected") ?? change;
            }

            changes.Documents.Add(new(kind, index, change?.AtUtc ?? order.ReviewedAtUtc!.Value,
                change?.Actor ?? order.ReviewedBy!.Value, change?.Management ?? (order.ReviewedBy != order.UserId),
                initial ? change is null ? "Accepted" : "Existing order" : change!.Action, data,
                kind == "confirmation" ? PaymentBook.Read(order).Balance(order.Total).Paid : 0));
        }
    }
}
