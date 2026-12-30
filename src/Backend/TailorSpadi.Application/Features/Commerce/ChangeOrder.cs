using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record ChangeInput(Guid RequestId, int Revision, string Action, int? Garment = null,
    string? Reason = null, decimal Amount = 0, DateOnly? Date = null, Guid? Proposal = null, bool Confirmed = false,
    Guid? AlterationId = null, string[]? Photos = null);
public sealed record ChangeOrder(bool Management, Guid Id, ChangeInput Input) : ICommand<OrderView>;

public sealed class ChangeOrderHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock, BusinessTime time, IImageProcessor images, WorkBoard board)
    : ICommandHandler<ChangeOrder, OrderView>
{
    public async ValueTask<OrderView> Handle(ChangeOrder request, CancellationToken ct)
    {
        bool manager = request.Management;
        Guid tenant = manager ? access.Require(request.Input.Action switch
        {
            "Discount" or "Percentage discount" => ApplyDiscounts,
            "Cancel" or "Approve cancellation" or "Decline cancellation" => CancelOrders,
            "Propose charge" or "Add charge" => ManageQuotes,
            _ => EditOrders
        }) : access.TenantId;
        if (manager && request.Input.Action == "Accept alteration" && request.Input.Amount > 0)
        {
            access.Require(ManageQuotes);
        }
        Guid actor = access.UserId;
        var order = await db.Orders.SingleOrDefaultAsync(row => row.Id == request.Id && row.TenantId == tenant
            && (manager || row.UserId == actor), ct) ?? throw CommerceInput.NotFound();
        var input = request.Input;
        var changes = OrderDocuments.Read(order);
        if (input.RequestId == Guid.Empty)
        {
            throw Invalid();
        }

        if (changes.Events.Any(row => row.RequestId == input.RequestId && row.Actor == actor))
        {
            return access.Visible(OrderRequestsHandler.View(order, manager), manager);
        }

        if (order.Revision != input.Revision || order.Status is OrderStatus.Declined or OrderStatus.Cancelled)
        {
            throw Outdated();
        }

        var prices = JsonSerializer.Deserialize<OrderLine[]>(order.ItemsJson)!
            .SelectMany(line => Enumerable.Repeat(line.Price, line.Quantity)).ToArray();
        DateTime now = clock.GetUtcNow().UtcDateTime;
        string reason = CommerceInput.Text(input.Reason, 1000, "description or reason", false);
        var change = new OrderChange(input.RequestId, actor, manager, now, input.Action, input.Garment, reason);
        if (input.Garment is int index && (index < 0 || index >= prices.Length || changes.Cancelled.Contains(index)))
        {
            throw Invalid();
        }

        if (input.Action is "Cancel" or "Request cancellation" or "Withdraw" or "Approve cancellation" or "Decline cancellation")
        {
            Cancel(order, changes, change, input.Confirmed);
        }
        else
        {
            if (order.Status != OrderStatus.Accepted)
            {
                throw Invalid();
            }

            var today = DateOnly.FromDateTime(time.ToLocalTime(now).DateTime);
            if (input.Action is "Request alteration" or "Accept alteration" or "Approve alteration" or "Decline alteration" or "Complete alteration")
            {
                Alter(order, changes, change, input, today);
            }
            else if (changes.Progress(order.Quantity) == "Fulfilled"
                && !(manager && input.Action is ("Mark urgent" or "Clear urgency") && changes.Alterations.Any(row => row.Active)))
            {
                throw Invalid();
            }
            else if (manager && input.Action is ("Mark urgent" or "Clear urgency"))
            {
                changes.Urgent = input.Action == "Mark urgent";
                if (order.WorkJson != null)
                {
                    var plan = WorkPlan.Read(order);
                    plan.Priority = changes.Urgent ? "Urgent" : null;
                    plan.Store(order);
                }
                changes.Events.Add(change);
            }
            else
            {
                if (manager && input.Action == "Reschedule" && input.Garment is int target && input.Date is DateOnly date)
                {
                    await board.RescheduleAsync(order, target, date, input.Confirmed, ct);
                }
                Amend(order, changes, change, input, prices, today);
            }
        }

        decimal subtotal = changes.Subtotal(prices);
        // A hold is reversible. Keep its fee until cancellation is actually approved.
        if (!Enumerable.Range(0, order.Quantity).Any(i =>
            !changes.Cancelled.Contains(i) && !changes.Fulfilled(i) && !changes.Fulfillment.Away(i)))
        {
            changes.Fulfillment.ClearOffer(order);
        }

        order.Total = order.Status == OrderStatus.Cancelled ? 0 : subtotal - changes.DiscountFor(subtotal) + changes.Charges() + order.DeliveryFee;
        var payments = PaymentBook.Read(order);
        payments.UpdateCharges(changes);
        payments.Save(order);
        OrderDocuments.Record(order, changes);
        order.PreparationVersion++;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Outdated();
        }

        return access.Visible(OrderRequestsHandler.View(order, manager), manager);
    }

    private void Alter(ShopOrder order, OrderChanges changes, OrderChange change, ChangeInput input, DateOnly today)
    {
        if (input.Garment is not int index || !changes.Fulfilled(index))
        {
            throw Invalid();
        }

        bool manager = change.Management;
        var existing = changes.Alterations.SingleOrDefault(row => row.Garment == index && row.Id == input.AlterationId);
        if (input.AlterationId.HasValue && existing is null)
        {
            throw Invalid();
        }

        Alteration result;
        switch (input.Action)
        {
            case "Request alteration" when !manager && existing is null && change.Reason.Length > 0:
                result = new(Guid.NewGuid(), index, change.Reason, OrderPhotos.Read(images, input.Photos), "Requested");
                break;
            case "Accept alteration" when manager && (existing is null || existing.Status == "Requested"):
                if (input.Date is null || input.Date < today || input.Amount is < 0 or >= 1_000_000_000_000m
                    || decimal.Round(input.Amount, 2) != input.Amount || existing is null && change.Reason.Length == 0
                    || input.Amount > 0 && order.WalkInId.HasValue && !input.Confirmed)
                {
                    throw Invalid();
                }

                bool external = input.Amount > 0 && input.Confirmed;
                result = new(existing?.Id ?? Guid.NewGuid(), index, existing?.Work ?? change.Reason, existing?.Photos ?? [],
                    input.Amount == 0 || external ? "In progress" : "Awaiting approval", input.Date, input.Amount, external);
                change = change with { Amount = input.Amount, Date = input.Date };
                break;
            case "Approve alteration" when !manager && existing?.Status == "Awaiting approval":
                result = existing with { Status = "In progress" };
                break;
            case "Decline alteration" when existing != null && (manager && existing.Status == "Requested" && change.Reason.Length > 0
                || !manager && existing.Status == "Awaiting approval"):
                result = existing with { Status = "Declined" };
                break;
            case "Complete alteration" when manager && existing?.Status == "In progress":
                result = existing with { Status = "Completed" };
                break;
            default:
                throw Invalid();
        }

        if (existing != null)
        {
            changes.Alterations.Remove(existing);
        }

        changes.Alterations.Add(result);
        changes.Events.Add(change with { AlterationId = result.Id });
    }

    private static void Cancel(ShopOrder order, OrderChanges changes, OrderChange change, bool confirmed)
    {
        int[] targets = change.Garment is int index ? [index] : Enumerable.Range(0, order.Quantity)
            .Where(i => !changes.Cancelled.Contains(i)).ToArray();
        bool manager = change.Management;
        if (targets.Any(changes.Fulfilled))
        {
            throw Invalid();
        }

        bool pending = order.Status == OrderStatus.Pending;
        bool held = targets.All(changes.OnHold.Contains);
        switch (change.Action)
        {
            case "Cancel" when confirmed && (manager && change.Reason.Length > 0 && (!pending || change.Garment is null) || !manager && pending && change.Garment is null):
            case "Approve cancellation" when manager && confirmed && held:
                if (targets.Any(changes.Fulfillment.Away))
                {
                    throw ProblemException.Conflict("awaiting_return", "Confirm return to the tailor before cancelling these garments.");
                }

                changes.OnHold.ExceptWith(targets);
                changes.Cancelled.UnionWith(targets);
                if (changes.Cancelled.Count == order.Quantity)
                {
                    order.Cancel();
                }

                break;
            case "Request cancellation" when !manager && !pending && change.Reason.Length > 0
                && !targets.Any(changes.OnHold.Contains):
                changes.OnHold.UnionWith(targets);
                break;
            case "Withdraw" when !manager && held:
            case "Decline cancellation" when manager && held && change.Reason.Length > 0:
                changes.OnHold.ExceptWith(targets);
                break;
            default:
                throw Invalid();
        }

        changes.Events.Add(change);
    }

    private static void Amend(ShopOrder order, OrderChanges changes, OrderChange change, ChangeInput input,
        decimal[] prices, DateOnly today)
    {
        bool manager = change.Management;
        bool agreed = order.WalkInId.HasValue && input.Confirmed;
        bool online = order.UserId.HasValue;
        int? index = change.Garment;
        if (index.HasValue && changes.Blocked(index.Value))
        {
            throw Invalid();
        }

        decimal amount = input.Amount;
        decimal subtotal = changes.Subtotal(prices);
        bool positive = amount is > 0 and < 1_000_000_000_000m && decimal.Round(amount, 2) == amount;
        switch (input.Action)
        {
            case "Reschedule" when manager && index.HasValue && input.Date >= today && change.Reason.Length > 0:
                change = change with { PreviousDate = order.CompletionDates[index.Value], Date = input.Date };
                order.CompletionDates[index.Value] = input.Date.Value;
                break;
            case "Discount" or "Percentage discount" when manager && index is null && positive:
                decimal basis = input.Action == "Discount" ? subtotal : 100;
                if (amount > basis || changes.DiscountFor(subtotal) > 0)
                {
                    throw ProblemException.BadRequest("invalid_discount", "Apply one discount up to the garment subtotal or 100%.");
                }

                change = change with { Amount = amount, DiscountBasis = basis };
                break;
            case "Propose charge" when manager && online && index is null && positive && change.Reason.Length > 0:
            case "Add charge" when manager && agreed && index is null && positive && change.Reason.Length > 0:
                change = change with { Amount = amount };
                break;
            case "Propose instructions" when manager && online && index.HasValue && change.Reason.Length > 0:
                if (changes.PendingOffers().Any(row => row.Garment == index))
                {
                    throw Invalid();
                }

                break;
            case "Set instructions" when manager && agreed && index.HasValue && change.Reason.Length > 0:
                changes.Instructions[index.Value] = change.Reason;
                break;
            case "Approve" or "Decline" when !manager && index is null:
                var offer = changes.PendingOffers().SingleOrDefault(row => row.RequestId == input.Proposal) ?? throw Outdated();
                if (offer.Garment is int garment && changes.Blocked(garment))
                {
                    throw Invalid();
                }

                bool charge = offer.Action == "Propose charge";
                if (!charge && input.Action == "Approve")
                {
                    changes.Instructions[offer.Garment!.Value] = offer.Reason;
                }

                change = change with
                {
                    Action = input.Action + (charge ? " charge" : " instructions"),
                    Amount = offer.Amount,
                    Reason = offer.Reason,
                    Proposal = offer.RequestId,
                    Garment = offer.Garment
                };
                break;
            default:
                throw Invalid();
        }

        changes.Events.Add(change);
    }

    private static ProblemException Invalid() =>
        ProblemException.BadRequest("invalid_change", "Check the selected garments, amount, date, reason and required confirmation.");

    internal static ProblemException Outdated() =>
        ProblemException.Conflict("order_changed", "This order changed. Review the latest details and try again.");
}
