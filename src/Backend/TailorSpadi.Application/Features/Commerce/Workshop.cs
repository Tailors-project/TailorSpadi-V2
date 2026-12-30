using System.Text.Json;
using Mediator;
using TailorSpadi.Application.Features.Subscriptions;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record StageTarget(int Index, string? Provider = null, bool Receive = false);
public sealed record StageInput(int Revision, StageTarget[] Targets, string Stage, string? Reason = null, bool Confirmed = false,
    decimal? AcknowledgedBalance = null);
public sealed record StageResult(int Index, bool Updated, string Message);
public sealed record UpdateStage(Guid Id, StageInput Input) : ICommand<List<StageResult>>;

public sealed class WorkshopHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock, WorkBoard board)
    : ICommandHandler<UpdateStage, List<StageResult>>
{
    public async ValueTask<List<StageResult>> Handle(UpdateStage request, CancellationToken ct)
    {
        Guid tenant = access.Require(request.Input.Stage switch
        {
            "Fitting" => ManageFittings,
            "Quality check" => QualityChecks,
            OrderChanges.Ready => MarkReady,
            OrderChanges.Delivered => ConfirmHandover,
            _ => ManageProduction
        });
        if (request.Input.Stage is "Cutting" or "Sewing" or "Finishing")
        {
            PlanUsage.Require(await PlanUsage.Current(db, tenant, clock.GetUtcNow().UtcDateTime, ct), "Production");
        }
        var order = await db.Orders.SingleOrDefaultAsync(row => row.Id == request.Id && row.TenantId == tenant, ct)
            ?? throw CommerceInput.NotFound();
        var input = request.Input;
        if (order.Status != OrderStatus.Accepted || input.Revision != order.Revision)
        {
            throw ChangeOrderHandler.Outdated();
        }

        if (!OrderChanges.Stages.Contains(input.Stage) || input.Targets is not { Length: > 0 }
            || input.Targets.Any(row => row is null || row.Index < 0 || row.Index >= order.Quantity)
            || input.Targets.DistinctBy(row => row.Index).Count() != input.Targets.Length)
        {
            throw ProblemException.BadRequest("invalid_stage", "Select a stage and each garment only once.");
        }

        var changes = OrderDocuments.Read(order);
        decimal? releaseBalance = null;
        if (input.Stage == OrderChanges.Delivered)
        {
            access.Require(ViewBalances);
            if (changes.Fulfillment.Method != "Pickup" || !changes.Fulfillment.Pickup)
            {
                throw ProblemException.Conflict("delivery_required", "Use the delivery section to dispatch these garments.");
            }

            var shop = await db.Tenants.SingleAsync(row => row.Id == tenant, ct);
            shop.Touch(clock.GetUtcNow().UtcDateTime);
            releaseBalance = shop.PaymentTrackingDisabled ? null : PaymentBook.Read(order).Balance(order.Total).Outstanding;
            if (releaseBalance > 0 && input.AcknowledgedBalance != releaseBalance)
            {
                throw ProblemException.Conflict("balance_confirmation", $"Confirm handover with ₦{releaseBalance:N2} still outstanding.");
            }
        }

        var records = JsonSerializer.Deserialize<Dictionary<int, Preparation>>(order.PreparationJson)!;
        var view = OrderRequestsHandler.View(order, true);
        var results = new List<StageResult>();
        var now = clock.GetUtcNow().UtcDateTime;
        string reason = CommerceInput.Text(input.Reason, 500, "stage correction reason", false);
        foreach (var target in input.Targets)
        {
            int index = target.Index;
            var garment = view.Garments[index];
            var remaining = OrderChanges.Stages.SkipWhile(stage => stage != garment.Stage).Skip(1).ToArray();
            int skipped = Array.IndexOf(remaining, input.Stage);
            if (skipped > 0)
            {
                access.Require(SkipStages);
            }
            var preparation = Current(view, garment);
            string? error = changes.Fulfillment.Away(index) ? "Awaiting delivery or return." : Check(garment, preparation, input, target, reason);
            error ??= await board.MoveAsync(order, index, garment.Stage, input.Stage, reason, ct);
            if (error != null)
            {
                results.Add(new(index, false, error));
                continue;
            }

            string provider = target.Provider ?? preparation.FabricProvider;
            bool receive = provider == "customer" && preparation.ReceivedAtUtc is null;
            records[index] = preparation with
            {
                FabricProvider = provider,
                ReceivedAtUtc = receive ? now : preparation.ReceivedAtUtc,
                ReceivedBy = receive ? access.UserId : preparation.ReceivedBy
            };
            if (receive)
            {
                changes.Events.Add(new(Guid.NewGuid(), access.UserId, true, now, "Fabric received", index, ""));
            }

            foreach (string stage in remaining.Take(skipped))
            {
                changes.Events.Add(new(Guid.NewGuid(), access.UserId, true, now, "Skipped " + stage, index, reason));
            }
            changes.Production[index] = input.Stage;
            db.Audit(clock, "production.stage", access.UserId, tenant, $"{order.Number} · {garment.Number}",
                order.Id, garment.Stage, input.Stage);
            changes.Events.Add(new(Guid.NewGuid(), access.UserId, true, now, $"{garment.Stage} → {input.Stage}", index, reason, ReleasedWithBalance: releaseBalance));
            results.Add(new(index, true, input.Stage));
        }

        if (results.Any(row => row.Updated))
        {
            if (input.Stage == OrderChanges.Delivered)
            {
                int[] indices = results.Where(row => row.Updated).Select(row => row.Index).ToArray();
                changes.Fulfillment.Release(order, changes, new(Guid.NewGuid(), indices, now, "Collected", 0));
                order.FulfillmentVersion++;
                order.FulfillmentEvent = $"Collected {indices.Length} garment(s).";
            }

            order.PreparationJson = JsonSerializer.Serialize(records);
            OrderDocuments.Record(order, changes);
            order.PreparationVersion++;
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw ChangeOrderHandler.Outdated();
            }
        }

        return results;
    }

    internal static Preparation Current(OrderView order, GarmentView garment)
    {
        var line = order.Items[garment.ItemIndex];
        return garment.Preparation ?? new(line.Wearer ?? order.Order.CustomerName, line.RequiredMeasurements,
            line.Measurements, line.Unit ?? "in", line.FabricProvider, null, null, null, line.MeasurementGuide ?? "");
    }

    internal static bool Missing(Preparation current) => MissingFields(current).Any();

    internal static IEnumerable<string> MissingFields(Preparation current) => current.RequiredMeasurements.Where(name =>
        !current.Measurements.Any(pair => pair.Value > 0 && name.Equals(pair.Key, StringComparison.OrdinalIgnoreCase)));

    private static string? Check(GarmentView garment, Preparation current, StageInput input, StageTarget target, string reason)
    {
        if (garment.Cancelled || garment.Fulfilled || garment.OnHold)
        {
            return "Cancelled, fulfilled or on hold.";
        }

        if (garment.Stage == input.Stage)
        {
            return "Already at this stage.";
        }

        if (input.Stage == OrderChanges.Delivered && (!input.Confirmed || garment.Stage != OrderChanges.Ready))
        {
            return "Mark ready first and confirm collection or delivery.";
        }

        if (reason.Length == 0 && OrderChanges.Stages.TakeWhile(stage => stage != garment.Stage).Contains(input.Stage))
        {
            return "Give a reason for moving back.";
        }

        if (Missing(current))
        {
            return "Complete the required measurements first.";
        }

        if (target.Provider != null && current.FabricProvider != "undecided" && current.FabricProvider != target.Provider)
        {
            return "Keep the agreed fabric provider.";
        }

        string provider = target.Provider ?? current.FabricProvider;
        if (provider is not ("customer" or "tailor"))
        {
            return "Confirm who supplies the fabric.";
        }

        if (target.Receive && provider != "customer")
        {
            return "Only customer fabric can be received.";
        }

        return provider == "customer" && current.ReceivedAtUtc is null && !target.Receive
            ? "Record receipt of customer fabric first." : null;
    }
}
