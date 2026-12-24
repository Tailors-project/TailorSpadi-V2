using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record ListOrders(bool Management, int Page) : IQuery<List<OrderSummary>>;
public sealed record GetOrder(bool Management, Guid Id) : IQuery<OrderView>;
public sealed record SubmitOrder(CheckoutInput Input) : ICommand<OrderSummary>;
public sealed record CreateWalkInOrder(WalkInOrderInput Input) : ICommand<OrderSummary>;
public sealed record AcceptOrder(Guid Id, AcceptOrderInput Input) : ICommand<OrderView>;
public sealed record DeclineOrder(Guid Id, DeclineOrderInput Input) : ICommand<OrderView>;

public sealed class OrderRequestsHandler(IAppDbContext db, CommerceAccess access, CustomerDirectory directory,
    CustomerService customers, TimeProvider clock, BusinessTime time) :
    IQueryHandler<ListOrders, List<OrderSummary>>, IQueryHandler<GetOrder, OrderView>,
    ICommandHandler<SubmitOrder, OrderSummary>, ICommandHandler<CreateWalkInOrder, OrderSummary>,
    ICommandHandler<AcceptOrder, OrderView>, ICommandHandler<DeclineOrder, OrderView>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateOnly ShopDate(DateTime utc) => DateOnly.FromDateTime(time.ToLocalTime(utc).DateTime);

    private IQueryable<ShopOrder> Orders(bool management)
    {
        Guid tenant = management ? access.RequireManager() : access.TenantId;
        var query = db.Orders.Where(order => order.TenantId == tenant);
        Guid user = access.UserId;
        return management ? query : query.Where(order => order.UserId == user);
    }

    public async ValueTask<List<OrderSummary>> Handle(ListOrders request, CancellationToken ct)
    {
        if (request.Page is < 1 or > 1_000_000)
        {
            throw ProblemException.BadRequest("invalid_page", "Choose a valid order page.");
        }

        return await Orders(request.Management).AsNoTracking()
            .OrderByDescending(order => order.SubmittedAtUtc).ThenBy(order => order.Id)
            .Skip((request.Page - 1) * 20).Take(21)
            .Select(order => new OrderSummary(order.Id, order.Number, order.CustomerName, order.Status.ToString(),
                order.Quantity, order.Total, order.Currency, order.SubmittedAtUtc))
            .ToListAsync(ct);
    }

    public async ValueTask<OrderView> Handle(GetOrder request, CancellationToken ct)
    {
        var order = await Orders(request.Management).AsNoTracking().SingleOrDefaultAsync(row => row.Id == request.Id, ct);
        return View(order ?? throw CommerceInput.NotFound(), request.Management);
    }

    public async ValueTask<OrderSummary> Handle(SubmitOrder request, CancellationToken ct)
    {
        var input = request.Input;
        if (await PreviousAsync(input.RequestId, false, ct) is { } previous)
        {
            return Summary(previous);
        }

        Guid user = access.UserId;
        Guid tenant = access.TenantId;
        var cart = await db.Carts.SingleOrDefaultAsync(row => row.TenantId == tenant && row.UserId == user, ct);
        if (cart is null || cart.Revision != input.Revision)
        {
            // Another tab may have committed this request after the first lookup.
            return Summary(await PreviousAsync(input.RequestId, false, ct) ?? throw CartChanged());
        }

        var now = Now;
        if (input.PreferredDate < ShopDate(now))
        {
            throw ProblemException.BadRequest("invalid_date", "Choose today or a future preferred date.");
        }

        var view = await CartPricing.ViewAsync(db, cart, tenant, user, ct);
        var items = view.Items.Where(item => item.IsAvailable && !item.PriceChanged).ToArray();
        if (items.Length == 0 || input.ReviewToken != view.ReviewToken)
        {
            throw CartChanged();
        }

        var profile = await customers.ProfileAsync(null, ct);
        var lines = items.Select(item => new OrderLine(item.StyleId, item.StyleName, item.Quantity, item.AcceptedPrice,
            item.ProductionDays, item.Options, item.Instructions, item.RequiredMeasurements, item.Measurements, item.Unit,
            item.Wearer ?? $"{profile.FirstName} {profile.LastName}".Trim(), item.FabricProvider, item.FabricPrice, item.MeasurementGuide)).ToArray();
        var order = new ShopOrder
        {
            TenantId = tenant,
            CreatedBy = user,
            UserId = user,
            CustomerName = $"{profile.FirstName} {profile.LastName}".Trim(),
            Phone = profile.Phone,
            Email = profile.Email,
            RequestId = input.RequestId,
            PreferredDate = input.PreferredDate,
            SubmittedAtUtc = now,
            ItemsJson = JsonSerializer.Serialize(lines),
            Total = view.Total,
            Quantity = items.Sum(item => item.Quantity)
        };

        var contents = new CartContents(cart);
        var purchased = items.Select(item => item.Id).ToHashSet();
        contents.Lines.RemoveAll(line => purchased.Contains(line.Id));
        contents.Save();
        return await SaveAsync(order, ct);
    }

    public async ValueTask<OrderSummary> Handle(CreateWalkInOrder request, CancellationToken ct)
    {
        var input = request.Input;
        if (await PreviousAsync(input.RequestId, true, ct) is { } previous)
        {
            return Summary(previous);
        }

        var customer = await directory.GetAsync("walk-in", input.WalkInId, ct);
        if (input.Garments is not { Length: > 0 and <= 200 } || input.Garments.Any(item => item is null))
        {
            throw ProblemException.BadRequest("invalid_items", "Add between 1 and 200 garments.");
        }

        var lines = input.Garments.Select(item =>
        {
            if (item.Price is <= 0 or >= 1_000_000_000_000m || decimal.Round(item.Price, 2) != item.Price)
            {
                throw ProblemException.BadRequest("invalid_price", "Enter a positive price with up to two decimal places.");
            }

            var wearer = item.WearerId.HasValue
                ? customer.Wearers?.SingleOrDefault(row => row.Id == item.WearerId) ?? throw CommerceInput.NotFound()
                : null;
            PrepareGarmentHandler.ValidatePrice(item.FabricProvider, item.Price, item.FabricPrice);
            var required = MeasurementSettings.ValidateFields(item.RequiredMeasurements);
            return new OrderLine(null, CommerceInput.Text(item.Name, 160, "garment name"), 1, item.Price, null, [],
                CommerceInput.Text(item.Instructions, 1000, "instructions", false), required,
                item.Defer ? [] : wearer?.Values ?? customer.Measurements, item.Defer ? null : wearer?.Unit ?? customer.Unit,
                wearer?.Wearer ?? customer.Name, item.FabricProvider, item.FabricPrice,
                CommerceInput.Text(item.MeasurementGuide, 1000, "measurement instructions", false));
        }).ToArray();

        var order = new ShopOrder
        {
            TenantId = access.TenantId,
            CreatedBy = access.UserId,
            WalkInId = customer.Id,
            CustomerName = customer.Name,
            Phone = customer.Phone,
            Email = customer.Email,
            RequestId = input.RequestId,
            SubmittedAtUtc = Now,
            ItemsJson = JsonSerializer.Serialize(lines),
            Total = lines.Sum(item => item.Price),
            Quantity = lines.Length
        };
        await MeasurementSettings.RememberAsync(db, order.TenantId, lines.SelectMany(line => line.RequiredMeasurements), Now, ct);
        Review(order, input.Garments.Select(item => item.CompletionDate).ToArray(), null);
        return await SaveAsync(order, ct);
    }

    public ValueTask<OrderView> Handle(AcceptOrder request, CancellationToken ct) =>
        ReviewAsync(request.Id, request.Input.Revision, request.Input.CompletionDates ?? [], null, ct);

    public ValueTask<OrderView> Handle(DeclineOrder request, CancellationToken ct) =>
        ReviewAsync(request.Id, request.Input.Revision, [], CommerceInput.Text(request.Input.Reason, 500, "reason"), ct);

    private async ValueTask<OrderView> ReviewAsync(Guid id, int revision, DateOnly[] dates, string? reason, CancellationToken ct)
    {
        var order = await Orders(true).SingleOrDefaultAsync(row => row.Id == id, ct) ?? throw CommerceInput.NotFound();
        if (revision != order.Revision)
        {
            throw AlreadyReviewed();
        }

        Review(order, dates, reason);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw AlreadyReviewed();
        }

        return View(order, true);
    }

    private void Review(ShopOrder order, DateOnly[] dates, string? reason)
    {
        if (order.Status != OrderStatus.Pending)
        {
            throw AlreadyReviewed();
        }

        var now = Now;
        if (!order.TryReview(access.UserId, now, ShopDate(now), dates, reason))
        {
            throw ProblemException.BadRequest("invalid_dates", "Choose today or a future completion date for every garment.");
        }
    }

    private async Task<ShopOrder?> PreviousAsync(Guid requestId, bool management, CancellationToken ct)
    {
        if (requestId == Guid.Empty)
        {
            throw ProblemException.BadRequest("missing_request", "Supply an order request ID.");
        }

        Guid actor = access.UserId;
        return await Orders(management).AsNoTracking().SingleOrDefaultAsync(order =>
            order.CreatedBy == actor && order.RequestId == requestId && order.WalkInId.HasValue == management, ct);
    }

    private async Task<OrderSummary> SaveAsync(ShopOrder order, CancellationToken ct)
    {
        db.Orders.Add(order);
        try
        {
            // One EF transaction commits the order and cart revision together.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || db.IsUniqueViolation(ex))
        {
            db.DiscardChanges();
            var previous = await PreviousAsync(order.RequestId, order.WalkInId.HasValue, ct);
            return Summary(previous ?? throw CartChanged());
        }

        return Summary(order);
    }

    private static OrderSummary Summary(ShopOrder order) =>
        new(order.Id, order.Number, order.CustomerName, order.Status.ToString(), order.Quantity, order.Total,
            order.Currency, order.SubmittedAtUtc);

    internal static OrderView View(ShopOrder order, bool management)
    {
        var lines = JsonSerializer.Deserialize<OrderLine[]>(order.ItemsJson)!;
        var records = JsonSerializer.Deserialize<Dictionary<int, Preparation>>(order.PreparationJson)!;
        var garments = new List<GarmentView>(order.Quantity);
        for (int line = 0; line < lines.Length; line++)
        {
            for (int unit = 0; unit < lines[line].Quantity; unit++)
            {
                int index = garments.Count;
                records.TryGetValue(index, out var preparation);
                if (!management && preparation is not null)
                {
                    preparation = preparation with { ReceivedBy = null, Fabric = null };
                }

                garments.Add(new($"{order.Number}-{index + 1:D2}", line,
                    order.CompletionDates.Length == 0 ? null : order.CompletionDates[index], preparation));
            }
        }

        var history = new List<OrderEvent> { new("Submitted", order.SubmittedAtUtc) };
        if (order.ReviewedAtUtc is { } reviewed)
        {
            history.Add(new(order.Status.ToString(), reviewed));
        }

        return new(Summary(order), order.Phone, order.Email, order.WalkInId.HasValue, order.PreferredDate,
            lines, garments, history, order.DeclineReason, order.Revision);
    }

    private static ProblemException CartChanged() =>
        ProblemException.Conflict("cart_changed", "Your cart, pricing or measurements changed. Check the updated details before placing your order.");

    private static ProblemException AlreadyReviewed() =>
        ProblemException.Conflict("already_reviewed", "This order has already been reviewed.");
}
