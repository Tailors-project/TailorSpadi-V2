namespace TailorSpadi.Domain.Identity;

/// <summary>Owner-only access and effective permissions for delegated business work.</summary>
public static class Permissions
{
    public const string ManageBusiness = "ManageBusiness";

    private static readonly Dictionary<TenantRole, string[]> ByRole = new()
    {
        [TenantRole.TenantOwner] = [ManageBusiness],
        [TenantRole.TenantManager] = [],
        [TenantRole.TenantStaff] = [],
        [TenantRole.Customer] = []
    };

    public static bool Has(TenantRole role, string permission) =>
        ByRole.TryGetValue(role, out string[]? permissions) && Array.IndexOf(permissions, permission) >= 0;

    // ManageBusiness is deliberately outside the delegable permission catalog.
    public static readonly IReadOnlyDictionary<StaffPermission, StaffPermission[]> Requires = new Dictionary<StaffPermission, StaffPermission[]>
    {
        [StaffPermission.ManageCatalog] = [StaffPermission.ViewStyles],
        [StaffPermission.RecordMeasurements] = [StaffPermission.ViewCustomers],
        [StaffPermission.CreateWalkIns] = [StaffPermission.ViewOrders, StaffPermission.ViewCustomers],
        [StaffPermission.ReviewRequests] = [StaffPermission.ViewOrders],
        [StaffPermission.ManageQuotes] = [StaffPermission.ViewOrders],
        [StaffPermission.ApplyDiscounts] = [StaffPermission.ManageQuotes],
        [StaffPermission.CancelOrders] = [StaffPermission.ViewOrders],
        [StaffPermission.PrintOrders] = [StaffPermission.ViewOrders, StaffPermission.ViewCustomers],
        [StaffPermission.UpdateCutting] = [StaffPermission.ViewAssignedWork],
        [StaffPermission.UpdateSewing] = [StaffPermission.ViewAssignedWork],
        [StaffPermission.UpdateFinishing] = [StaffPermission.ViewAssignedWork],
        [StaffPermission.ManageAssignedFittings] = [StaffPermission.ViewAssignedWork],
        [StaffPermission.ManageProduction] = [StaffPermission.ViewWorkshop, StaffPermission.ViewOrders],
        [StaffPermission.QualityChecks] = [StaffPermission.ViewWorkshop, StaffPermission.ViewOrders],
        [StaffPermission.MarkReady] = [StaffPermission.ViewWorkshop, StaffPermission.ViewOrders],
        [StaffPermission.SkipStages] = [StaffPermission.ViewWorkshop],
        [StaffPermission.AssignWork] = [StaffPermission.ViewWorkshop],
        [StaffPermission.ManageFittings] = [StaffPermission.ViewWorkshop, StaffPermission.ViewOrders],
        [StaffPermission.PrintReceipts] = [StaffPermission.ViewBalances, StaffPermission.ViewOrders],
        [StaffPermission.ConfirmHandover] = [StaffPermission.ViewOrders, StaffPermission.ViewBalances],
        [StaffPermission.ManageDelivery] = [StaffPermission.ConfirmHandover, StaffPermission.ViewCustomers],
        [StaffPermission.InviteStaff] = [StaffPermission.ViewStaff],
        [StaffPermission.ViewEmergencyContacts] = [StaffPermission.ViewStaff],
        [StaffPermission.ManageInternalNotes] = [StaffPermission.EditStaff],
        [StaffPermission.EditOrders] = [StaffPermission.ViewOrders],
        [StaffPermission.EditCustomers] = [StaffPermission.ViewCustomers],
        [StaffPermission.RecordPayments] = [StaffPermission.ViewBalances, StaffPermission.ViewOrders],
        [StaffPermission.CorrectPayments] = [StaffPermission.RecordPayments],
        [StaffPermission.AssignRoles] = [StaffPermission.ViewStaff],
        [StaffPermission.EditStaff] = [StaffPermission.ViewStaff],
        [StaffPermission.ChangeStaffStatus] = [StaffPermission.ViewStaff],
        [StaffPermission.RemoveStaff] = [StaffPermission.ViewStaff]
    };

    public static IReadOnlySet<StaffPermission> ResolveStaff(
        IEnumerable<IEnumerable<StaffPermission>> roles,
        IEnumerable<StaffPermission> grants,
        IEnumerable<StaffPermission> restrictions,
        IReadOnlySet<StaffPermission> planPermissions)
    {
        var effective = new HashSet<StaffPermission>();
        var denied = restrictions.ToHashSet();
        foreach (var permission in roles.SelectMany(role => role).Concat(grants))
        {
            Include(permission);
        }

        return effective;

        bool Allowed(StaffPermission action) =>
            Enum.IsDefined(action) && !denied.Contains(action) && planPermissions.Contains(action)
            && (!Requires.TryGetValue(action, out var required) || required.All(Allowed));

        void Include(StaffPermission action)
        {
            if (!Allowed(action) || !effective.Add(action))
            {
                return;
            }
            if (Requires.TryGetValue(action, out var required))
            {
                foreach (var dependency in required)
                {
                    Include(dependency);
                }
            }
        }
    }
}
