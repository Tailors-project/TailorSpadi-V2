using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Security;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed class CustomerDirectory(IAppDbContext db, CommerceAccess access, TimeProvider clock)
{
    public async Task<List<CustomerEntry>> ListAsync(string? search, CancellationToken ct)
    {
        Guid tenant = access.Require(ViewCustomers);
        string term = CommerceInput.Text(search, 160, "search", required: false).ToLowerInvariant();
        var walkIns = db.WalkInCustomers.AsNoTracking().Where(w => w.TenantId == tenant);
        var members = Members(tenant);
        if (term.Length > 0)
        {
            walkIns = walkIns.Where(w => w.Name.ToLower().Contains(term) || w.Email.ToLower().Contains(term) || w.Phone.Contains(term));
            members = members.Where(u => (u.FirstName + " " + u.LastName).ToLower().Contains(term)
                || u.Email.ToLower().Contains(term) || u.Phone.Contains(term));
        }

        var rows = (await walkIns.OrderBy(w => w.Name).ThenBy(w => w.Id).Take(100).ToListAsync(ct)).Select(ToView).ToList();
        var accounts = await members.OrderBy(u => u.FirstName).ThenBy(u => u.LastName).ThenBy(u => u.Id).Take(100)
            .Select(u => new { u.Id, u.FirstName, u.LastName, u.Phone, u.Email }).ToListAsync(ct);
        rows.AddRange(accounts.Select(u => new CustomerEntry(u.Id, $"{u.FirstName} {u.LastName}", u.Phone, u.Email, "member", null, [])));
        return rows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id).ToList();
    }

    public async Task<CustomerEntry> GetAsync(string kind, Guid id, CancellationToken ct)
    {
        Guid tenant = access.Require(ViewCustomers);
        if (kind == "walk-in")
        {
            var customer = await db.WalkInCustomers.AsNoTracking()
                .SingleOrDefaultAsync(w => w.TenantId == tenant && w.Id == id, ct);
            return customer is null ? throw CommerceInput.NotFound() : ToView(customer);
        }

        if (kind == "member")
        {
            var member = await Members(tenant).Where(u => u.Id == id)
                .Select(u => new { u.Id, u.FirstName, u.LastName, u.Phone, u.Email }).SingleOrDefaultAsync(ct);
            if (member is not null)
            {
                return new(member.Id, $"{member.FirstName} {member.LastName}", member.Phone, member.Email, "member", null, []);
            }
        }

        throw CommerceInput.NotFound();
    }

    private IQueryable<User> Members(Guid tenant) =>
        from member in db.TenantMemberships.AsNoTracking()
        join user in db.Users.AsNoTracking() on member.UserId equals user.Id
        where member.TenantId == tenant && (member.Role == TenantRole.Customer || member.WasCustomer) && member.IsActive
        select user;

    public async Task<CustomerEntry> SaveAsync(Guid? id, WalkInInput input, CancellationToken ct)
    {
        Guid tenant = id.HasValue ? access.Require(EditCustomers, RecordMeasurements) : access.Require(EditCustomers);
        var customer = id.HasValue
            ? await db.WalkInCustomers.SingleOrDefaultAsync(row => row.TenantId == tenant && row.Id == id.Value, ct)
                ?? throw CommerceInput.NotFound()
            : new WalkInCustomer { TenantId = tenant };
        if (!access.Can(EditCustomers) && (customer.Name != input.Name?.Trim() ||
            customer.Phone != (input.Phone?.Trim() ?? "") || customer.Email != (input.Email?.Trim() ?? "")))
        {
            access.Require(EditCustomers);
        }
        customer.Name = CommerceInput.Text(input.Name, 160, "customer name");
        customer.Phone = CommerceInput.Text(input.Phone, 30, "phone number", required: false);
        customer.Email = CommerceInput.Text(input.Email, 254, "email address", required: false);
        if (customer.Phone.Length > 0 && !PhonePolicy.IsValid(customer.Phone))
        {
            throw ProblemException.BadRequest("invalid_phone", "Enter a valid phone number.");
        }

        if (customer.Email.Length > 0 && (!MailAddress.TryCreate(customer.Email, out var email) || email.Address != customer.Email))
        {
            throw ProblemException.BadRequest("invalid_email", "Enter a valid email address.");
        }

        var current = id.HasValue ? new MeasurementView(customer.Id, "", customer.Unit,
            CommerceInput.ReadMeasurements(customer.MeasurementsJson), customer.Name, customer.ConfirmedAtUtc,
            JsonSerializer.Deserialize<MeasurementVersion[]>(customer.HistoryJson)!) : null;
        if (!access.Can(RecordMeasurements))
        {
            if (input.Confirm || input.Measurements is { Count: > 0 })
            {
                access.Require(RecordMeasurements);
            }
            if (!id.HasValue)
            {
                db.WalkInCustomers.Add(customer);
            }
            await MeasurementRecords.SaveAsync(db, ct);
            return ToView(customer);
        }
        var updated = MeasurementRecords.Update(customer.Id, current,
            new("", input.Unit, input.Measurements ?? [], customer.Name, input.Confirm, input.ExpectedConfirmation, input.ExpectUndated),
            clock.GetUtcNow().UtcDateTime);
        customer.Unit = updated.Unit;
        customer.MeasurementsJson = JsonSerializer.Serialize(updated.Values);
        customer.ConfirmedAtUtc = updated.ConfirmedAtUtc;
        customer.HistoryJson = JsonSerializer.Serialize(updated.History);
        if (!id.HasValue)
        {
            db.WalkInCustomers.Add(customer);
        }

        await MeasurementRecords.SaveAsync(db, ct);
        return ToView(customer);
    }

    private static CustomerEntry ToView(WalkInCustomer customer) =>
        new(customer.Id, customer.Name, customer.Phone, customer.Email, "walk-in", customer.Unit,
            CommerceInput.ReadMeasurements(customer.MeasurementsJson),
            JsonSerializer.Deserialize<MeasurementView[]>(customer.WearersJson), customer.ConfirmedAtUtc,
            JsonSerializer.Deserialize<MeasurementVersion[]>(customer.HistoryJson));
}
