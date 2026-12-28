using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record FulfillmentInput(Guid RequestId, int Revision, string Action, int[]? Garments = null,
    Guid? AttemptId = null, decimal? Fee = null, bool External = false, bool Reviewed = false,
    string? Address = null, string? Courier = null, string? Phone = null, string? Tracking = null,
    DateOnly? Expected = null, string? Reason = null, bool ThirdParty = false, string? Collector = null,
    bool Confirmed = false, decimal? AcknowledgedBalance = null);

public sealed record UpdateFulfillment(bool Management, Guid Id, FulfillmentInput Input) : ICommand<OrderView>;

public sealed class FulfillmentHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock, BusinessTime time)
    : ICommandHandler<UpdateFulfillment, OrderView>
{
    internal static async Task InitializeAsync(IAppDbContext db, ShopOrder order, string method, string? address, CancellationToken ct)
    {
        var shop = await db.Tenants.SingleAsync(row => row.Id == order.TenantId, ct);
        if (!(method == "Pickup" && !shop.PickupDisabled || method == "Delivery" && shop.OffersDelivery))
        {
            throw Invalid("Choose an available pickup or delivery method.");
        }

        shop.Touch(order.SubmittedAtUtc);
        var changes = JsonSerializer.Deserialize<OrderChanges>(order.ChangesJson)!;
        changes.Fulfillment = new()
        {
            Method = method,
            Delivery = shop.OffersDelivery,
            Pickup = !shop.PickupDisabled,
            Address = method == "Delivery" ? CommerceInput.Text(address, 600, "delivery address") : null
        };
        order.ChangesJson = JsonSerializer.Serialize(changes);
    }

    public async ValueTask<OrderView> Handle(UpdateFulfillment request, CancellationToken ct)
    {
        bool manager = request.Management;
        Guid tenant = manager ? access.Require(request.Input.Action is "Collect" or "Deliver" ? ConfirmHandover : ManageDelivery) : access.TenantId;
        if (manager && request.Input.Action is "Collect" or "Dispatch")
        {
            access.Require(ViewBalances);
        }
        Guid actor = access.UserId;
        var order = await db.Orders.SingleOrDefaultAsync(row => row.Id == request.Id && row.TenantId == tenant
            && (manager || row.UserId == actor), ct) ?? throw CommerceInput.NotFound();
        var changes = OrderDocuments.Read(order);
        var input = request.Input;
        if (input.RequestId == Guid.Empty)
        {
            throw Invalid("Supply a request ID.");
        }

        if (changes.Events.Any(row => row.RequestId == input.RequestId && row.Actor == actor))
        {
            return access.Visible(OrderRequestsHandler.View(order, manager), manager);
        }

        if (order.Revision != input.Revision || order.Status != OrderStatus.Accepted || changes.Progress(order.Quantity) == "Fulfilled")
        {
            throw ChangeOrderHandler.Outdated();
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var state = changes.Fulfillment;
        var change = new OrderChange(input.RequestId, actor, manager, now, "", null, "");
        bool available = Enumerable.Range(0, order.Quantity).Any(i => !changes.Blocked(i));
        if (manager && input.Action is "Collect" or "Dispatch")
        {
            change = await ReleaseAsync(order, changes, input, change, ct);
        }
        else if (input.Action == "Deliver" || manager && input.Action is "Fail" or "Return")
        {
            change = Resolve(changes, input, change);
        }
        else if (available)
        {
            change = Arrange(order, state, input, change);
        }
        else
        {
            throw Invalid("Wait for the garments to return or resolve the cancellation request first.");
        }

        changes.Events.Add(change);
        order.FulfillmentEvent = change.Action;
        order.FulfillmentVersion++;
        order.PreparationVersion++;
        PaymentBook.Read(order).Save(order);
        OrderDocuments.Record(order, changes);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ChangeOrderHandler.Outdated();
        }

        return access.Visible(OrderRequestsHandler.View(order, manager), manager);
    }

    private static OrderChange Arrange(ShopOrder order, Fulfillment state, FulfillmentInput input, OrderChange change)
    {
        string action;
        switch (input.Action)
        {
            case "Address" when state.Delivery:
                string address = CommerceInput.Text(input.Address, 600, "delivery address");
                change = change with { Reason = state.Address == null ? address : $"From {state.Address} to {address}" };
                state.ClearOffer(order);
                state.Method = "Delivery";
                state.Address = address;
                action = "Address updated";
                break;
            case "Pickup" when state.Pickup && state.Method == "Delivery":
                change = change with { Reason = state.Address ?? "" };
                state.ClearOffer(order);
                state.Method = "Pickup";
                state.Address = null;
                action = "Pickup selected";
                break;
            case "Quote" when change.Management && state.Method == "Delivery" && state.Address != null:
                if (input.Fee is not decimal fee || fee is < 0 or >= 1_000_000_000_000m || decimal.Round(fee, 2) != fee)
                {
                    throw Invalid("Enter a delivery fee with up to two decimal places, or zero for free delivery.");
                }

                if (fee > 0 && state.Attempts.Any(row => row.Address != null) && !input.Reviewed)
                {
                    throw Invalid("Review the previous delivery fees before adding another charge.");
                }

                if (fee > 0 && order.WalkInId.HasValue && !input.External)
                {
                    throw Invalid("Confirm the walk-in customer's agreement to the fee.");
                }

                state.Fee = fee;
                state.Approval = fee == 0 ? "Free" : input.External ? "Agreed externally" : "Awaiting approval";
                action = "Delivery fee · " + state.Approval;
                break;
            case "Approve" or "Decline" when !change.Management && state.Approval == "Awaiting approval":
                state.Approval = input.Action == "Approve" ? "Approved" : "Declined";
                action = "Delivery fee · " + state.Approval;
                break;
            default:
                throw Invalid("Check the available pickup and delivery options for this order.");
        }

        state.UpdateTotal(order);
        return change with { Action = action, Amount = state.Fee ?? 0 };
    }

    private async Task<OrderChange> ReleaseAsync(ShopOrder order, OrderChanges changes, FulfillmentInput input,
        OrderChange change, CancellationToken ct)
    {
        var state = changes.Fulfillment;
        bool dispatch = input.Action == "Dispatch";
        if (dispatch ? !state.CanDispatch : !state.Pickup || state.Method != "Pickup")
        {
            throw Invalid("Resolve the delivery fee or switch to an available pickup option first.");
        }

        if (!input.Confirmed || input.Garments is not { Length: > 0 } targets || targets.Distinct().Count() != targets.Length
            || targets.Any(i => i < 0 || i >= order.Quantity || changes.Blocked(i) || changes.Stage(i) != OrderChanges.Ready))
        {
            throw Invalid("Select ready garments once and confirm handover.");
        }

        var shop = await db.Tenants.SingleAsync(row => row.Id == order.TenantId, ct);
        shop.Touch(change.AtUtc);
        decimal? balance = shop.PaymentTrackingDisabled ? null : PaymentBook.Read(order).Balance(order.Total).Outstanding;
        if (balance > 0 && input.AcknowledgedBalance != balance)
        {
            throw ProblemException.Conflict("balance_confirmation", $"Confirm handover with ₦{balance:N2} still outstanding.");
        }

        if (dispatch && input.Expected < DateOnly.FromDateTime(time.ToLocalTime(change.AtUtc).DateTime))
        {
            throw Invalid("Choose today or a future delivery date.");
        }

        string? phone = dispatch || input.ThirdParty ? CommerceInput.Text(input.Phone, 40, "phone", false) : null;
        var attempt = dispatch
            ? new Handover(input.RequestId, targets, change.AtUtc, "Dispatched", state.Fee!.Value, state.Address,
                CommerceInput.Text(input.Courier, 120, "courier", false), phone,
                CommerceInput.Text(input.Tracking, 500, "tracking details", false), input.Expected)
            : new Handover(input.RequestId, targets, change.AtUtc, "Collected", 0, Phone: phone,
                Collector: input.ThirdParty ? CommerceInput.Text(input.Collector, 160, "collector name") : null);
        state.Release(order, changes, attempt);
        return change with { Action = attempt.Status, Reason = Numbers(order, targets), ReleasedWithBalance = balance, Date = attempt.Expected };
    }

    private static OrderChange Resolve(OrderChanges changes, FulfillmentInput input, OrderChange change)
    {
        var attempts = changes.Fulfillment.Attempts;
        int index = attempts.FindIndex(row => row.Id == input.AttemptId && row.Away);
        if (index < 0 || !input.Confirmed)
        {
            throw Invalid("Choose an open delivery and confirm this update.");
        }

        var attempt = attempts[index];
        string reason = "Garments " + string.Join(", ", attempt.Garments.Select(i => i + 1));
        switch (input.Action)
        {
            case "Fail" when attempt.Status == "Dispatched":
                string failure = CommerceInput.Text(input.Reason, 500, "reason for failed delivery");
                attempts[index] = attempt with { Status = "Failed", Failure = failure };
                return change with { Action = "Delivery failed", Reason = $"{reason} · {failure}" };
            case "Return":
                attempts[index] = attempt with { Status = "Returned", ClosedAtUtc = change.AtUtc };
                return change with { Action = "Returned to tailor", Reason = reason };
            case "Deliver":
                foreach (int garment in attempt.Garments)
                {
                    changes.Production[garment] = OrderChanges.Delivered;
                    changes.OnHold.Remove(garment);
                }

                attempts[index] = attempt with { Status = "Delivered", ClosedAtUtc = change.AtUtc };
                return change with { Action = "Delivered", Reason = reason };
            default:
                throw Invalid("This delivery has already been updated.");
        }
    }

    private static string Numbers(ShopOrder order, int[] indices) =>
        string.Join(", ", indices.Select(i => $"{order.Number}-{i + 1:D2}"));

    private static ProblemException Invalid(string message) => ProblemException.BadRequest("invalid_fulfillment", message);
}
