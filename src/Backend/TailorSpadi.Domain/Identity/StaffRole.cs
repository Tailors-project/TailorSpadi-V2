using System.Text.Json;
using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Domain.Identity;

public sealed record StaffRole(string Name, string[] Permissions, bool Disabled = false, bool Custom = false)
{
    private static readonly HashSet<StaffPermission> Available = Enum.GetValues<StaffPermission>().ToHashSet();

    private static StaffRole Default(string name, params StaffPermission[] actions) =>
        new(name, Expand(actions));

    private static readonly StaffRole[] Defaults =
    [
        Default("Manager", ViewDashboard, ManageCatalog, EditCustomers, RecordMeasurements, EditOrders,
            CreateWalkIns, ReviewRequests, ApplyDiscounts, CancelOrders, PrintOrders, ManageProduction, AssignWork, ManageFittings,
            QualityChecks, MarkReady, SkipStages, RecordPayments, PrintReceipts, ManageDelivery, ViewOperations),
        Default("Receptionist", ViewStyles, EditCustomers, RecordMeasurements, CreateWalkIns, RecordPayments,
            PrintReceipts, PrintOrders, ConfirmHandover),
        Default("Cutter", UpdateCutting),
        Default("Tailor/Sewer", UpdateSewing, ManageAssignedFittings),
        Default("Finishing Staff", UpdateFinishing),
        Default("Learner", ViewAssignedWork)
    ];

    public static StaffRole[] Read(string json)
    {
        var saved = JsonSerializer.Deserialize<StaffRole[]>(json) ?? [];
        return saved.Concat(Defaults.Where(role => !saved.Any(row => row.Name == role.Name))).ToArray();
    }

    public static bool Valid(string[]? names, string employmentType, StaffRole[] roles) =>
        names is { Length: > 0 and <= 64 } && names.All(name => roles.Any(r => r.Name == name && !r.Disabled))
        && (employmentType == "Apprentice" ? names is ["Learner"] : !names.Contains("Learner"));

    public static string[] Expand(IEnumerable<StaffPermission> actions) =>
        Resolve([actions], [], []);

    public static string[] Effective(StaffRole[] roles, StaffEmployment job) =>
        Resolve(roles.Where(role => !role.Disabled && job.Roles.Contains(role.Name))
            .Select(role => role.Permissions.Select(Enum.Parse<StaffPermission>)),
            job.Grants.Select(Enum.Parse<StaffPermission>), job.Restrictions.Select(Enum.Parse<StaffPermission>));

    private static string[] Resolve(IEnumerable<IEnumerable<StaffPermission>> roles, IEnumerable<StaffPermission> grants,
        IEnumerable<StaffPermission> restrictions) =>
        Identity.Permissions.ResolveStaff(roles, grants, restrictions, Available)
            .Select(action => action.ToString()).Order(StringComparer.Ordinal).ToArray();
}
