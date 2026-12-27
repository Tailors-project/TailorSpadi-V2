using System.Text.Json;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.Application.Features.Commerce;

// Only fixed descriptions and garment numbers can leave the order timeline.
public sealed record OrderAlert(string Key, string Message, bool Management = false);

public static class OrderAlerts
{
    public static OrderAlert Design(DesignRequest design, bool added)
    {
        string message = added ? "New custom design request"
            : design.OrderId.HasValue ? "Quotation accepted and order created"
            : design.RespondedAtUtc.HasValue ? "Quotation declined" : "New quotation to review";
        return new($"{design.Id}:design:{design.Revision}", message, added || design.RespondedAtUtc.HasValue);
    }

    public static IEnumerable<OrderAlert> ForOrder(ShopOrder order, bool added, bool reviewed, string previousChanges,
        bool fulfillmentChanged, string previousPreparation = "{}")
    {
        if (!order.UserId.HasValue)
        {
            yield break;
        }

        if (added && order.Status == OrderStatus.Pending)
        {
            yield return new($"{order.Id}:new", "New order", true);
            yield break;
        }

        if (reviewed || added && order.Status == OrderStatus.Accepted)
        {
            bool accepted = order.Status == OrderStatus.Accepted;
            yield return new($"{order.Id}:review", accepted ? "Order accepted" : "Order declined");
            if (accepted)
            {
                var view = OrderRequestsHandler.View(order, true);
                int[] missing = view.Garments.Select((item, index) => (item, index))
                    .Where(g => WorkshopHandler.Missing(WorkshopHandler.Current(view, g.item)))
                    .Select(g => g.index).ToArray();
                if (missing.Length > 0)
                {
                    yield return new($"{order.Id}:measurements", "Measurements needed for " + Garments(missing));
                }
            }

            yield break;
        }

        if (fulfillmentChanged && order.FulfillmentEvent is { } message)
        {
            var history = JsonSerializer.Deserialize<OrderChanges>(order.ChangesJson)!;
            bool customerAction = history.Events.LastOrDefault()?.Management == false;
            yield return new($"{order.Id}:fulfillment:{order.FulfillmentVersion}", message, customerAction);
            yield break;
        }

        if (order.ChangesJson == previousChanges)
        {
            yield break;
        }

        var before = JsonSerializer.Deserialize<OrderChanges>(previousChanges)!;
        var after = JsonSerializer.Deserialize<OrderChanges>(order.ChangesJson)!;
        var events = after.Events.Skip(before.Events.Count).ToArray();
        var edits = events.Where(e => e.Garment.HasValue && e.Action is "Garment updated" or "Fabric received")
            .DistinctBy(e => e.Garment).ToArray();
        if (edits.Length > 0 && order.Status == OrderStatus.Accepted)
        {
            var view = OrderRequestsHandler.View(order, true);
            var previous = JsonSerializer.Deserialize<Dictionary<int, Preparation>>(previousPreparation)!;
            foreach (var e in edits)
            {
                int index = e.Garment!.Value;
                var garment = view.Garments[index];
                var prior = WorkshopHandler.Current(view, garment with { Preparation = previous.GetValueOrDefault(index) });
                var missing = WorkshopHandler.MissingFields(WorkshopHandler.Current(view, garment));
                if (missing.Except(WorkshopHandler.MissingFields(prior), StringComparer.OrdinalIgnoreCase).Any())
                {
                    yield return new($"{order.Id}:{e.RequestId}", "Measurements needed for " + Garments([index]));
                }
            }
        }

        foreach (var group in events.GroupBy(e => (Label: Label(e, after), e.Management)))
        {
            if (group.Key.Label is not string label)
            {
                continue;
            }

            int[] indexes = group.Where(e => e.Garment.HasValue).Select(e => e.Garment!.Value).Distinct().ToArray();
            string suffix = indexes.Length > 0 ? " · " + Garments(indexes) : "";
            yield return new($"{order.Id}:{group.First().Actor}:{group.First().RequestId}", label + suffix, !group.Key.Management);
        }
    }

    private static string Garments(int[] indexes) =>
        (indexes.Length == 1 ? "garment " : "garments ") + string.Join(", ", indexes.Select(i => $"#{i + 1:D2}"));

    private static string? Label(OrderChange change, OrderChanges after) => change.Action switch
    {
        _ when change.Action.EndsWith("→ " + OrderChanges.Ready, StringComparison.Ordinal) => "Ready for pickup or delivery",
        _ when change.Action.EndsWith("→ Fitting", StringComparison.Ordinal) => "Ready for fitting",
        "Reschedule" => FormattableString.Invariant($"Completion date changed to {change.Date:dd MMM yyyy} · {change.Reason}"),
        "Cancel" => "Cancellation confirmed",
        "Request cancellation" => "Cancellation requested",
        "Withdraw" => "Cancellation request withdrawn",
        "Approve cancellation" => "Cancellation approved",
        "Decline cancellation" => "Cancellation declined",
        "Request alteration" => "Alteration requested",
        "Accept alteration" when after.Alterations.Any(a => a.Id == change.AlterationId && a.Status == "Awaiting approval")
            => "Alteration awaiting your approval",
        "Accept alteration" => "Alteration accepted",
        "Approve alteration" => "Alteration approved",
        "Decline alteration" => "Alteration declined",
        "Complete alteration" => "Alteration complete",
        "Propose instructions" or "Propose charge" => "Order change to review",
        "Approve instructions" or "Approve charge" => "Order change approved",
        "Decline instructions" or "Decline charge" => "Order change declined",
        _ => null
    };
}
