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
    public static readonly IReadOnlyDictionary<StaffPermission, StaffPermission> Requires = new Dictionary<StaffPermission, StaffPermission>
    {
        [StaffPermission.ManageCatalog] = StaffPermission.ViewStyles,
        [StaffPermission.RecordMeasurements] = StaffPermission.ViewCustomers,
        [StaffPermission.CreateWalkIns] = StaffPermission.ViewOrders,
        [StaffPermission.ReviewRequests] = StaffPermission.ViewOrders,
        [StaffPermission.ManageQuotes] = StaffPermission.ViewOrders,
        [StaffPermission.ApplyDiscounts] = StaffPermission.ManageQuotes,
        [StaffPermission.CancelOrders] = StaffPermission.ViewOrders,
        [StaffPermission.PrintOrders] = StaffPermission.ViewOrders,
        [StaffPermission.UpdateCutting] = StaffPermission.ViewAssignedWork,
        [StaffPermission.UpdateSewing] = StaffPermission.ViewAssignedWork,
        [StaffPermission.UpdateFinishing] = StaffPermission.ViewAssignedWork,
        [StaffPermission.ManageAssignedFittings] = StaffPermission.ViewAssignedWork,
        [StaffPermission.AssignWork] = StaffPermission.ViewWorkshop,
        [StaffPermission.ManageFittings] = StaffPermission.ViewWorkshop,
        [StaffPermission.PrintReceipts] = StaffPermission.ViewBalances,
        [StaffPermission.ConfirmHandover] = StaffPermission.ViewOrders,
        [StaffPermission.ManageDelivery] = StaffPermission.ConfirmHandover,
        [StaffPermission.InviteStaff] = StaffPermission.ViewStaff,
        [StaffPermission.ViewEmergencyContacts] = StaffPermission.ViewStaff,
        [StaffPermission.ManageInternalNotes] = StaffPermission.EditStaff,
        [StaffPermission.EditOrders] = StaffPermission.ViewOrders,
        [StaffPermission.EditCustomers] = StaffPermission.ViewCustomers,
        [StaffPermission.RecordPayments] = StaffPermission.ViewBalances,
        [StaffPermission.CorrectPayments] = StaffPermission.RecordPayments,
        [StaffPermission.AssignRoles] = StaffPermission.ViewStaff,
        [StaffPermission.EditStaff] = StaffPermission.ViewStaff,
        [StaffPermission.ChangeStaffStatus] = StaffPermission.ViewStaff,
        [StaffPermission.RemoveStaff] = StaffPermission.ViewStaff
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

        bool Include(StaffPermission permission)
        {
            if (!Enum.IsDefined(permission) || denied.Contains(permission) || !planPermissions.Contains(permission))
            {
                return false;
            }

            if (Requires.TryGetValue(permission, out var prerequisite) && !Include(prerequisite))
            {
                return false;
            }

            effective.Add(permission);
            return true;
        }
    }
}
