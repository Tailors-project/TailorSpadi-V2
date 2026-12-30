using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record PaymentSettings(bool Enabled, decimal? DefaultPercent, int Version)
{
    internal static Task<bool> EnabledAsync(IAppDbContext db, Guid tenant, CancellationToken ct) =>
        db.Tenants.AnyAsync(shop => shop.Id == tenant && !shop.PaymentTrackingDisabled, ct);

    internal static async Task InitializeAsync(IAppDbContext db, ShopOrder order, CancellationToken ct)
    {
        if (order.Status != OrderStatus.Accepted)
        {
            return;
        }

        var shop = await db.Tenants.SingleAsync(row => row.Id == order.TenantId, ct);
        // Include the settings read in the same optimistic transaction as acceptance.
        shop.Touch(order.ReviewedAtUtc!.Value);
        var percent = shop.PaymentTrackingDisabled ? null : shop.DefaultDepositPercent;
        var book = new PaymentBook
        {
            Deposit = decimal.Round(order.Total * (percent ?? 0) / 100, 2, MidpointRounding.AwayFromZero)
        };
        book.Save(order);
    }
}

public sealed record UpdatePaymentSettings(PaymentSettings Input) : ICommand<PaymentSettings>;
public sealed record PaymentOverview(int Page) : IQuery<PaymentDashboard>;
public sealed record PaymentRow(Guid Id, string Number, string Customer, Guid CustomerId, bool WalkIn,
    decimal PaidToday, decimal PaidMonth, decimal Outstanding, decimal Excess);
public sealed record PaymentSummary(decimal Today, decimal Month, decimal Outstanding, int CustomersOwing, List<PaymentRow> Rows);
public sealed record PaymentDashboard(PaymentSettings Settings, PaymentSummary? Summary);

public sealed class PaymentSettingsHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock, BusinessTime time)
    : ICommandHandler<UpdatePaymentSettings, PaymentSettings>, IQueryHandler<PaymentOverview, PaymentDashboard>
{
    public async ValueTask<PaymentSettings> Handle(UpdatePaymentSettings request, CancellationToken ct)
    {
        Guid tenant = access.Require(EditBusinessSettings);
        var shop = await db.Tenants.SingleAsync(row => row.Id == tenant, ct);
        var input = request.Input;
        if (input.Version != shop.PaymentSettingsVersion)
        {
            throw ProblemException.Conflict("settings_changed", "Refresh the payment settings before saving.");
        }

        if (input.DefaultPercent is decimal percent && (percent <= 0 || percent > 100 || decimal.Round(percent, 2) != percent))
        {
            throw ProblemException.BadRequest("invalid_deposit", "Choose a deposit above zero and up to 100%.");
        }

        if (shop.PaymentTrackingDisabled == input.Enabled)
        {
            db.Audit(clock, "settings.tracking", access.UserId, tenant, recordId: tenant,
                previousValue: input.Enabled ? "Off" : "On", newValue: input.Enabled ? "On" : "Off");
        }

        shop.PaymentTrackingDisabled = !input.Enabled;
        if (input.Enabled)
        {
            shop.DefaultDepositPercent = input.DefaultPercent;
        }

        shop.PaymentSettingsVersion++;
        shop.Touch(clock.GetUtcNow().UtcDateTime);
        await MeasurementRecords.SaveAsync(db, ct);
        return new(input.Enabled, shop.DefaultDepositPercent, shop.PaymentSettingsVersion);
    }

    public async ValueTask<PaymentDashboard> Handle(PaymentOverview request, CancellationToken ct)
    {
        Guid tenant = access.Require(ViewFinancialReports, EditBusinessSettings);
        var settings = await db.Tenants.Where(row => row.Id == tenant)
            .Select(row => new PaymentSettings(!row.PaymentTrackingDisabled, row.DefaultDepositPercent, row.PaymentSettingsVersion))
            .SingleAsync(ct);
        if (!settings.Enabled || !access.Can(ViewFinancialReports))
        {
            return new(settings, null);
        }

        if (request.Page is < 1 or > 1_000_000)
        {
            throw ProblemException.BadRequest("invalid_page", "Choose a valid page.");
        }

        var today = time.ToLocalTime(clock.GetUtcNow().UtcDateTime).Date;
        var customers = new HashSet<Guid>();
        var rows = new List<PaymentRow>();
        int skip = (request.Page - 1) * 20;
        decimal daily = 0, monthly = 0, outstanding = 0;
        var orders = db.Orders.AsNoTracking().Where(row => row.TenantId == tenant && row.ReviewedAtUtc.HasValue && row.DeclineReason == null)
            .OrderByDescending(row => row.SubmittedAtUtc).ThenBy(row => row.Id)
            .Select(row => new
            {
                row.Id,
                row.Number,
                row.CustomerName,
                row.WalkInId,
                row.UserId,
                row.Total,
                row.PaymentsJson,
                Legacy = row.PaymentsJson == null && row.ChangesJson.Contains("\"Charge\"") ? row.ChangesJson : null
            });
        await foreach (var order in orders.AsAsyncEnumerable().WithCancellation(ct))
        {
            var book = PaymentBook.Read(order.PaymentsJson, order.Legacy);
            var balance = book.Balance(order.Total);
            decimal due = balance.Outstanding + book.Alterations.Keys.Sum(id => book.Balance(order.Total, id).Outstanding);
            Guid customer = order.WalkInId ?? order.UserId!.Value;
            if (due > 0)
            {
                customers.Add(customer);
                outstanding += due;
            }

            decimal day = 0, month = 0;
            foreach (var entry in book.Entries)
            {
                var date = time.ToLocalTime(entry.ReceivedAtUtc).Date;
                if (date == today)
                {
                    day += entry.Amount;
                }

                if (date.Year == today.Year && date.Month == today.Month)
                {
                    month += entry.Amount;
                }
            }

            daily += day;
            monthly += month;
            if ((due > 0 || month > 0 || balance.Excess > 0) && rows.Count < 21 && skip-- <= 0)
            {
                rows.Add(new(order.Id, order.Number, order.CustomerName, customer, order.WalkInId.HasValue,
                    day, month, due, balance.Excess));
            }
        }

        return new(settings, new(daily, monthly, outstanding, customers.Count, rows));
    }
}
