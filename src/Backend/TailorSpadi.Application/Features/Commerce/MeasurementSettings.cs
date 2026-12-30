using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record MeasurementTemplate(string Name, string[] Fields, string? Guide);
public sealed record MeasurementSettings(string Unit, MeasurementTemplate[] Templates, string[] Fields, bool ReviewNeeded, int Version)
{
    internal static MeasurementSettings Starter(bool reviewNeeded) =>
        new("in", [
            new("Shirt", ["Chest", "Shoulder width", "Sleeve length", "Top length"], "Keep the tape level around the fullest part of the chest."),
            new("Trousers", ["Waist", "Hips", "Inseam", "Trouser length"], null),
            new("Dress", ["Bust", "Waist", "Hips", "Dress length"], null)
        ], [], reviewNeeded, 0);

    internal static MeasurementSettings Read(string? json) => json is null
        ? Starter(reviewNeeded: true)
        : JsonSerializer.Deserialize<MeasurementSettings>(json)!;

    internal static string[] ValidateFields(string[]? input)
    {
        var fields = (input ?? []).Select(name => CommerceInput.Text(name, 80, "measurement name")).ToArray();
        if (fields.Length > 32 || fields.Distinct(StringComparer.OrdinalIgnoreCase).Count() != fields.Length)
        {
            throw ProblemException.BadRequest("invalid_fields", "Choose up to 32 distinct measurements.");
        }

        return fields;
    }

    internal static async Task RememberAsync(IAppDbContext db, Guid tenantId, IEnumerable<string> names, DateTime now, CancellationToken ct)
    {
        if (!names.Any())
        {
            return;
        }

        var tenant = await db.Tenants.SingleAsync(row => row.Id == tenantId, ct);
        var settings = Read(tenant.MeasurementSettingsJson);
        var fields = settings.Fields.Union(names, StringComparer.OrdinalIgnoreCase).ToArray();
        if (fields.Length != settings.Fields.Length)
        {
            tenant.MeasurementSettingsJson = JsonSerializer.Serialize(settings with { Fields = fields });
            tenant.Touch(now);
        }
    }
}

public sealed record GetMeasurementSettings : IQuery<MeasurementSettings>;
public sealed record SaveMeasurementSettings(MeasurementSettings Input) : ICommand<MeasurementSettings>;

public sealed class MeasurementSettingsHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock)
    : IQueryHandler<GetMeasurementSettings, MeasurementSettings>, ICommandHandler<SaveMeasurementSettings, MeasurementSettings>
{
    public async ValueTask<MeasurementSettings> Handle(GetMeasurementSettings request, CancellationToken ct)
    {
        Guid id = access.Require(EditBusinessSettings, ViewCustomers, ViewOrders, ManageCatalog, ViewWorkshop);
        return MeasurementSettings.Read(await db.Tenants.Where(row => row.Id == id)
            .Select(row => row.MeasurementSettingsJson).SingleAsync(ct));
    }

    public async ValueTask<MeasurementSettings> Handle(SaveMeasurementSettings request, CancellationToken ct)
    {
        Guid id = access.Require(EditBusinessSettings);
        var tenant = await db.Tenants.SingleAsync(row => row.Id == id, ct);
        var current = MeasurementSettings.Read(tenant.MeasurementSettingsJson);
        var input = request.Input;
        if (input.Version != current.Version)
        {
            throw ProblemException.Conflict("settings_changed", "Refresh to review updated shop settings.");
        }

        CommerceInput.CheckUnit(input.Unit);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (input.Templates is null || input.Templates.Length > 100 || input.Templates.Any(template => template is null
            || !names.Add(CommerceInput.Text(template.Name, 80, "template name")) || template.Fields is not { Length: > 0 }))
        {
            throw ProblemException.BadRequest("invalid_template", "Use distinct template names and at least one field per template. Save up to 100 templates.");
        }

        var templates = input.Templates.Select(template => new MeasurementTemplate(template.Name.Trim(),
            MeasurementSettings.ValidateFields(template.Fields), CommerceInput.Text(template.Guide, 1000, "instructions", false))).ToArray();
        var fields = current.Fields.Union(templates.SelectMany(template => template.Fields), StringComparer.OrdinalIgnoreCase).ToArray();
        var settings = new MeasurementSettings(input.Unit, templates, fields, false, current.Version + 1);
        tenant.MeasurementSettingsJson = JsonSerializer.Serialize(settings);
        tenant.Touch(clock.GetUtcNow().UtcDateTime);
        await MeasurementRecords.SaveAsync(db, ct);
        return settings;
    }
}
