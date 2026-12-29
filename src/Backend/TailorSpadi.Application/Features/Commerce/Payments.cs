using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record PaymentInput(Guid RequestId, int Revision, decimal Amount, Guid? AlterationId = null,
    Guid? Corrects = null, string? Reason = null, string? Method = null, string? Note = null);
public sealed record PrintReceipt(Guid OrderId, Guid EntryId) : IQuery<PaymentReceipt>;
public sealed record PaymentReceipt(string Business, string Number, string Customer, Guid Id, decimal Amount,
    DateTime ReceivedAtUtc, string Method, Guid? AlterationId);
public sealed record RecordPayment(Guid OrderId, PaymentInput Input, bool Deposit) : ICommand<PaymentView>;
public sealed record Receipt(Guid Id, decimal Amount, DateTime ReceivedAtUtc, DateTime RecordedAtUtc, string Method,
    Guid? Corrects, bool CanCorrect, string? Note, string? Reason, Guid? Actor);
public sealed record AccountBalance(Guid? AlterationId, PaymentBalance Balance, List<Receipt> History);
public sealed record PaymentView(int Revision, AccountBalance Order, List<AccountBalance> Alterations)
{
    internal static PaymentView Read(ShopOrder order, bool manager)
    {
        var book = PaymentBook.Read(order);
        var replaced = book.Entries.Where(row => row.Corrects.HasValue).Select(row => row.Corrects).ToHashSet();
        AccountBalance Account(Guid? id) => new(id, book.Balance(order.Total, id),
            book.Entries.Where(row => row.AlterationId == id).Select(row => new Receipt(
                row.Id, row.Amount, row.ReceivedAtUtc, row.RecordedAtUtc, row.Method, row.Corrects,
                manager && row.Amount > 0 && !replaced.Contains(row.Id), manager ? row.Note : null,
                manager ? row.Reason : null, manager ? row.Actor : null)).ToList());

        return new(order.Revision, Account(null), book.Alterations.Keys.Select(id => Account(id)).ToList());
    }
}

public sealed class RecordPaymentHandler(IAppDbContext db, CommerceAccess access, TimeProvider clock)
    : ICommandHandler<RecordPayment, PaymentView>, IQueryHandler<PrintReceipt, PaymentReceipt>
{
    public async ValueTask<PaymentReceipt> Handle(PrintReceipt request, CancellationToken ct)
    {
        Guid tenant = access.Require(PrintReceipts);
        access.Require(ViewOrders);
        var shop = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == tenant, ct);
        if (shop.PaymentTrackingDisabled)
        {
            throw CommerceInput.NotFound();
        }

        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(row =>
            row.Id == request.OrderId && row.TenantId == tenant, ct) ?? throw CommerceInput.NotFound();
        var entries = PaymentBook.Read(order).Entries;
        var entry = entries.SingleOrDefault(row => row.Id == request.EntryId);
        if (entry == null || entry.Amount <= 0 || entries.Any(row => row.Corrects == entry.Id))
        {
            throw CommerceInput.NotFound();
        }

        return new(shop.BusinessName, order.Number, order.CustomerName, entry.Id, entry.Amount,
            entry.ReceivedAtUtc, entry.Method, entry.AlterationId);
    }

    public async ValueTask<PaymentView> Handle(RecordPayment request, CancellationToken ct)
    {
        Subscriptions.PlanUsage.Require(access.Plan, "ManualPayments");
        Guid tenant = access.Require(request.Input.Corrects.HasValue ? CorrectPayments : RecordPayments);
        if (request.Deposit)
        {
            access.Require(EditOrders);
        }
        var shop = await db.Tenants.SingleAsync(row => row.Id == tenant, ct);
        if (shop.PaymentTrackingDisabled)
        {
            throw ProblemException.Conflict("tracking_disabled", "Payment tracking is off for this shop.");
        }

        var order = await db.Orders.SingleOrDefaultAsync(row => row.TenantId == tenant && row.Id == request.OrderId, ct)
            ?? throw CommerceInput.NotFound();
        var input = request.Input;
        var book = PaymentBook.Read(order);
        if (input.RequestId == Guid.Empty)
        {
            throw Invalid("Supply a payment request ID.");
        }

        var saved = book.Entries.LastOrDefault(row => row.RequestId == input.RequestId);
        bool savedDeposit = book.DepositRequests.TryGetValue(input.RequestId, out decimal deposit);
        if (saved != null || savedDeposit)
        {
            bool matches = request.Deposit
                ? savedDeposit && deposit == input.Amount && input.AlterationId == null && input.Corrects == null
                : saved != null && saved.Actor == access.UserId && saved.Amount == input.Amount
                    && saved.AlterationId == input.AlterationId && saved.Corrects == input.Corrects
                    && saved.Method == (input.Method?.Trim() ?? "") && saved.Note == (input.Note?.Trim() ?? "")
                    && saved.Reason == (input.Reason?.Trim() ?? "");
            if (!matches)
            {
                throw ProblemException.Conflict("payment_retry", "This request was already saved with different details. Check the payment history.");
            }

            return PaymentView.Read(order, access.Can(CorrectPayments));
        }

        if (input.Revision != order.Revision)
        {
            throw ChangeOrderHandler.Outdated();
        }

        if (order.CompletionDates.Length == 0 || order.Status == OrderStatus.Cancelled && !input.Corrects.HasValue
            || input.AlterationId.HasValue && !book.Alterations.ContainsKey(input.AlterationId.Value))
        {
            throw Invalid("Choose an accepted order or an agreed paid alteration.");
        }

        if (input.Amount < 0 || decimal.Round(input.Amount, 2) != input.Amount)
        {
            throw Invalid("Enter a valid amount with up to two decimal places.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var changes = OrderDocuments.Read(order);
        if (request.Deposit)
        {
            if (input.AlterationId.HasValue || input.Corrects.HasValue || input.Amount > order.Total
                || changes.Progress(order.Quantity) == "Fulfilled")
            {
                throw Invalid("Choose a deposit up to the active order total.");
            }

            db.Audit(clock, "payment.deposit", access.UserId, tenant, order.Number, order.Id,
                FormattableString.Invariant($"₦{book.Deposit:N2}"), FormattableString.Invariant($"₦{input.Amount:N2}"));
            book.Deposit = input.Amount;
            book.DepositRequests.Add(input.RequestId, input.Amount);
        }
        else
        {
            var original = input.Corrects.HasValue
                ? book.Correctable(input.Corrects.Value, input.AlterationId) ?? throw Invalid("Choose a current payment to correct.")
                : null;
            var balance = book.Balance(order.Total, input.AlterationId);
            decimal maximum = Math.Max(balance.Total, balance.Paid) - balance.Paid + (original?.Amount ?? 0);
            if (input.Amount > maximum || original == null && input.Amount == 0)
            {
                throw Invalid($"Enter an amount up to ₦{maximum:N2}.");
            }

            var entry = new PaymentEntry(Guid.NewGuid(), input.RequestId, access.UserId, input.AlterationId, input.Amount,
                original?.ReceivedAtUtc ?? now, now, CommerceInput.Text(input.Method, 60, "payment method", false),
                CommerceInput.Text(input.Note, 500, "private note", false),
                CommerceInput.Text(input.Reason, 500, "correction reason", original != null), input.Corrects);
            book.Record(entry, original);
            db.Audit(clock, original == null ? "payment.recorded" : "payment.corrected", access.UserId,
                tenant, order.Number, entry.Id, original == null ? null : FormattableString.Invariant($"₦{original.Amount:N2}"),
                FormattableString.Invariant($"₦{entry.Amount:N2}"));
        }

        book.Save(order);
        if (!request.Deposit && input.AlterationId == null)
        {
            OrderDocuments.RecordPayment(order, changes, now, access.UserId, input.Corrects.HasValue);
        }

        order.PreparationVersion++;
        // Share the tenant concurrency check with settings changes so a disabled ledger cannot receive a late write.
        shop.Touch(now);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ChangeOrderHandler.Outdated();
        }

        return PaymentView.Read(order, access.Can(CorrectPayments));
    }

    private static ProblemException Invalid(string message) => ProblemException.BadRequest("invalid_payment", message);
}
