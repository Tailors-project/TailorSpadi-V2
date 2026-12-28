using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

internal static class MeasurementRecords
{
    public static MeasurementView Update(Guid id, MeasurementView? current, MeasurementInput input, DateTime now)
    {
        CommerceInput.CheckUnit(input.Unit);
        var values = CommerceInput.ReadMeasurements(CommerceInput.Measurements(input.Values));
        string wearer = CommerceInput.Text(input.Wearer, 160, "wearer name", false);
        string name = CommerceInput.Text(input.Name, 80, "profile name", wearer.Length == 0);
        // PostgreSQL timestamp precision is one microsecond.
        now = now.AddTicks(-(now.Ticks % 10));
        if ((input.Confirm || input.ExpectUndated || input.ExpectedConfirmation.HasValue) && current?.ConfirmedAtUtc != input.ExpectedConfirmation)
        {
            throw Conflict();
        }

        var history = current?.History ?? [];
        bool changed = current is null || current.Unit != input.Unit || current.Values.Count != values.Count
            || current.Values.Any(pair => !values.TryGetValue(pair.Key, out decimal value) || value != pair.Value);
        if (changed && current is not null && current.Values.Count > 0)
        {
            history = [new(current.Unit, current.Values, current.ConfirmedAtUtc), .. history];
        }

        return new(id, name, input.Unit, values, wearer.Length > 0 ? wearer : null,
            changed || input.Confirm ? now : current?.ConfirmedAtUtc, history);
    }

    public static ProblemException Conflict() =>
        ProblemException.Conflict("measurements_changed", "Measurements have changed. Refresh and review the latest values.");

    public static async Task SaveAsync(IAppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Conflict();
        }
    }
}

public sealed record SaveWalkInWearer(Guid CustomerId, Guid? Id, MeasurementInput Input) : ICommand<MeasurementView>;

public sealed class SaveWalkInWearerHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock)
    : ICommandHandler<SaveWalkInWearer, MeasurementView>
{
    public async ValueTask<MeasurementView> Handle(SaveWalkInWearer request, CancellationToken ct)
    {
        Guid tenant = access.Require(RecordMeasurements);
        var customer = await db.WalkInCustomers.SingleOrDefaultAsync(row =>
            row.Id == request.CustomerId && row.TenantId == tenant, ct) ?? throw CommerceInput.NotFound();
        var profiles = JsonSerializer.Deserialize<List<MeasurementView>>(customer.WearersJson)!;
        var current = request.Id.HasValue
            ? profiles.SingleOrDefault(row => row.Id == request.Id) ?? throw CommerceInput.NotFound() : null;
        var updated = MeasurementRecords.Update(request.Id ?? Guid.NewGuid(), current, request.Input, clock.GetUtcNow().UtcDateTime);
        if (updated.Wearer is null)
        {
            throw ProblemException.BadRequest("missing_wearer", "Enter the wearer's full name.");
        }

        profiles.RemoveAll(row => row.Id == updated.Id);
        profiles.Add(updated);
        customer.WearersJson = JsonSerializer.Serialize(profiles);
        await MeasurementRecords.SaveAsync(db, ct);
        return updated;
    }
}
