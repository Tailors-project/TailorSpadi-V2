using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Security;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.Domain.Identity;

namespace TailorSpadi.Application.Features.Commerce;

public sealed class CustomerService(IAppDbContext db, CommerceAccess access, ILocationDirectory locations, TimeProvider clock)
{
    public async Task<CustomerDetails> ProfileAsync(CustomerEdit? edit, CancellationToken ct)
    {
        Guid owner = access.UserId;
        User user = await db.Users.SingleAsync(row => row.Id == owner, ct);
        if (edit is not null)
        {
            user.FirstName = CommerceInput.Text(edit.FirstName, 80, "first name");
            user.LastName = CommerceInput.Text(edit.LastName, 80, "last name");
            user.Phone = CommerceInput.Text(edit.Phone, 30, "phone number", required: false);
            if (user.Phone.Length > 0 && !PhonePolicy.IsValid(user.Phone))
            {
                throw ProblemException.BadRequest("invalid_phone", "Enter a valid phone number.");
            }

            await db.SaveChangesAsync(ct);
        }

        return new(user.FirstName, user.LastName, user.Phone, user.Email);
    }

    public async Task<List<MeasurementView>> MeasurementsAsync(CancellationToken ct)
    {
        Guid owner = access.UserId;
        var profiles = await db.MeasurementProfiles.AsNoTracking().Where(profile => profile.UserId == owner)
            .OrderBy(profile => profile.Name).ThenBy(profile => profile.Id).ToListAsync(ct);
        return profiles.Select(ToView).ToList();
    }

    public async Task<MeasurementView> SaveMeasurementAsync(Guid? id, MeasurementInput input, CancellationToken ct)
    {
        Subscriptions.PlanUsage.Require(access.Plan, "Measurements");
        Guid owner = access.UserId;
        var profile = id.HasValue ? await FindMeasurementAsync(id.Value, owner, ct) : new MeasurementProfile { UserId = owner };
        var updated = MeasurementRecords.Update(profile.Id, id.HasValue ? ToView(profile) : null, input, clock.GetUtcNow().UtcDateTime);
        profile.Name = updated.Name;
        profile.Wearer = updated.Wearer;
        profile.Unit = updated.Unit;
        profile.ValuesJson = JsonSerializer.Serialize(updated.Values);
        profile.ConfirmedAtUtc = updated.ConfirmedAtUtc;
        profile.HistoryJson = JsonSerializer.Serialize(updated.History);
        if (!id.HasValue)
        {
            db.MeasurementProfiles.Add(profile);
        }

        await MeasurementRecords.SaveAsync(db, ct);
        return ToView(profile);
    }

    public async Task DeleteMeasurementAsync(Guid id, CancellationToken ct)
    {
        db.MeasurementProfiles.Remove(await FindMeasurementAsync(id, access.UserId, ct));
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<AddressView>> AddressesAsync(CancellationToken ct)
    {
        Guid owner = access.UserId;
        return await db.CustomerAddresses.AsNoTracking().Where(address => address.UserId == owner)
            .OrderBy(address => address.Label).ThenBy(address => address.Id)
            .Select(address => new AddressView(address.Id, address.Label, address.Line1, address.City, address.State, address.Country)).ToListAsync(ct);
    }

    public async Task<AddressView> SaveAddressAsync(Guid? id, AddressInput input, CancellationToken ct)
    {
        Guid owner = access.UserId;
        var address = id.HasValue ? await FindAddressAsync(id.Value, owner, ct) : new CustomerAddress { UserId = owner };
        await locations.ValidateChangeAsync(input.Country, input.State, input.City, address.Country, address.State, address.City, ct);
        address.Label = CommerceInput.Text(input.Label, 80, "address label");
        address.Line1 = CommerceInput.Text(input.Line1, 240, "street address");
        address.City = CommerceInput.Text(input.City, 100, "city");
        address.State = CommerceInput.Text(input.State, 100, "state", required: false);
        address.Country = CommerceInput.Text(input.Country, 100, "country");
        if (!id.HasValue)
        {
            db.CustomerAddresses.Add(address);
        }

        await db.SaveChangesAsync(ct);
        return new(address.Id, address.Label, address.Line1, address.City, address.State, address.Country);
    }

    public async Task DeleteAddressAsync(Guid id, CancellationToken ct)
    {
        db.CustomerAddresses.Remove(await FindAddressAsync(id, access.UserId, ct));
        await db.SaveChangesAsync(ct);
    }

    private async Task<MeasurementProfile> FindMeasurementAsync(Guid id, Guid owner, CancellationToken ct) =>
        await db.MeasurementProfiles.SingleOrDefaultAsync(profile => profile.UserId == owner && profile.Id == id, ct)
        ?? throw CommerceInput.NotFound();

    private async Task<CustomerAddress> FindAddressAsync(Guid id, Guid owner, CancellationToken ct) =>
        await db.CustomerAddresses.SingleOrDefaultAsync(address => address.UserId == owner && address.Id == id, ct)
        ?? throw CommerceInput.NotFound();

    private static MeasurementView ToView(MeasurementProfile profile) =>
        new(profile.Id, profile.Name, profile.Unit, CommerceInput.ReadMeasurements(profile.ValuesJson),
            profile.Wearer, profile.ConfirmedAtUtc, JsonSerializer.Deserialize<MeasurementVersion[]>(profile.HistoryJson)!);
}
