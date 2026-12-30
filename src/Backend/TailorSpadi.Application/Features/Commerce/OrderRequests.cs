using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record ListOrders(bool Management, int Page) : IQuery<List<OrderSummary>>;
public sealed record GetOrder(bool Management, Guid Id) : IQuery<OrderView>;
public sealed record SubmitOrder(CheckoutInput Input) : ICommand<OrderSummary>;
public sealed record CreateWalkInOrder(WalkInOrderInput Input) : ICommand<OrderSummary>;
public sealed record AcceptOrder(Guid Id, AcceptOrderInput Input) : ICommand<OrderView>;
public sealed record DeclineOrder(Guid Id, DeclineOrderInput Input) : ICommand<OrderView>;

public sealed class OrderRequestsHandler(IAppDbContext db, CommerceAccess access, CustomerDirectory directory,
    CustomerService customers, TimeProvider clock, BusinessTime time, IImageProcessor images, IFileStorage storage) :
    IQueryHandler<ListOrders, List<OrderSummary>>, IQueryHandler<GetOrder, OrderView>,
    ICommandHandler<SubmitOrder, OrderSummary>, ICommandHandler<CreateWalkInOrder, OrderSummary>,
    ICommandHandler<AcceptOrder, OrderView>, ICommandHandler<DeclineOrder, OrderView>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateOnly ShopDate(DateTime utc) => DateOnly.FromDateTime(time.ToLocalTime(utc).DateTime);

    private IQueryable<ShopOrder> Orders(bool management)
    {
        Guid tenant = management ? access.Require(ViewOrders) : access.TenantId;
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
                order.Quantity, order.Total, order.Currency, order.SubmittedAtUtc, order.DeliveryFee))
            .ToListAsync(ct);
    }

    public async ValueTask<OrderView> Handle(GetOrder request, CancellationToken ct)
    {
        var order = await Orders(request.Management).AsNoTracking().SingleOrDefaultAsync(row => row.Id == request.Id, ct);
        var view = access.Visible(View(order ?? throw CommerceInput.NotFound(), request.Management), request.Management);
        return (!request.Management || access.Can(ViewBalances)) && order.CompletionDates.Length > 0 && await PaymentSettings.EnabledAsync(db, order.TenantId, ct)
            ? view with { Payments = PaymentView.Read(order, request.Management && access.Can(CorrectPayments)) } : view;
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
            item.Wearer ?? $"{profile.FirstName} {profile.LastName}".Trim(), item.FabricProvider, item.FabricPrice, item.MeasurementGuide, CoverId: item.CoverId)).ToArray();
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

        var covers = items.Where(item => item.CoverId.HasValue).Select(item => item.CoverId!.Value).Distinct().ToArray();
        if (covers.Length > 0)
        {
            var changes = new OrderChanges();
            var keys = await db.CatalogImages.AsNoTracking().Where(image => image.TenantId == tenant && covers.Contains(image.Id))
                .Select(image => new { image.Id, image.StorageKey }).ToListAsync(ct);
            foreach (var image in keys)
            {
                var bytes = await storage.ReadAsync(image.StorageKey, ct);
                if (bytes != null)
                {
                    changes.Covers[image.Id] = "data:image/webp;base64," + Convert.ToBase64String(bytes);
                }
            }

            order.ChangesJson = JsonSerializer.Serialize(changes);
        }

        await FulfillmentHandler.InitializeAsync(db, order, input.Method, input.Address, ct);
        var contents = new CartContents(cart);
        var purchased = items.Select(item => item.Id).ToHashSet();
        contents.Lines.RemoveAll(line => purchased.Contains(line.Id));
        contents.Save();
        return await SaveAsync(order, ct);
    }

    public async ValueTask<OrderSummary> Handle(CreateWalkInOrder request, CancellationToken ct)
    {
        access.Require(CreateWalkIns);
        var input = request.Input;
        if (await PreviousAsync(input.RequestId, true, ct) is { } previous)
        {
            return Summary(previous);
        }

        var customer = await directory.GetAsync("walk-in", input.WalkInId, ct);
        if (input.Garments is not { Length: > 0 and <= 200 } || input.Garments.Any(item => item is null || item.Quantity is < 1 or > 200)
            || input.Garments.Sum(item => item.Quantity) > 200 || input.Garments.Sum(item => item.Photos?.Length ?? 0) > 3)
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
            var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var option in item.Options ?? [])
            {
                if (options.Count >= 64 || !options.TryAdd(CommerceInput.Text(option.Key, 80, "option name"),
                    CommerceInput.Text(option.Value, 160, "option value")))
                {
                    throw ProblemException.BadRequest("invalid_options", "Check the garment options.");
                }
            }

            return new OrderLine(null, CommerceInput.Text(item.Name, 160, "garment name"), item.Quantity, item.Price, null, options,
                CommerceInput.Text(item.Instructions, 1000, "instructions", false), required,
                item.Defer ? [] : wearer?.Values ?? customer.Measurements, item.Defer ? null : wearer?.Unit ?? customer.Unit,
                wearer?.Wearer ?? customer.Name, item.FabricProvider, item.FabricPrice,
                CommerceInput.Text(item.MeasurementGuide, 1000, "measurement instructions", false), OrderPhotos.Read(images, item.Photos));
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
            Total = lines.Sum(item => item.Price * item.Quantity),
            Quantity = lines.Sum(item => item.Quantity)
        };
        await FulfillmentHandler.InitializeAsync(db, order, input.Method, input.Address, ct);
        await MeasurementSettings.RememberAsync(db, order.TenantId, lines.SelectMany(line => line.RequiredMeasurements), Now, ct);
        await ReviewAsync(order, input.Garments.SelectMany(item => Enumerable.Repeat(item.CompletionDate, item.Quantity)).ToArray(), null, ct);
        return await SaveAsync(order, ct);
    }

    public ValueTask<OrderView> Handle(AcceptOrder request, CancellationToken ct) =>
        ReviewAsync(request.Id, request.Input.Revision, request.Input.CompletionDates ?? [], null, ct);

    public ValueTask<OrderView> Handle(DeclineOrder request, CancellationToken ct) =>
        ReviewAsync(request.Id, request.Input.Revision, [], CommerceInput.Text(request.Input.Reason, 500, "reason"), ct);

    private async ValueTask<OrderView> ReviewAsync(Guid id, int revision, DateOnly[] dates, string? reason, CancellationToken ct)
    {
        access.Require(ReviewRequests);
        var order = await Orders(true).SingleOrDefaultAsync(row => row.Id == id, ct) ?? throw CommerceInput.NotFound();
        if (revision != order.Revision)
        {
            throw AlreadyReviewed();
        }

        await ReviewAsync(order, dates, reason, ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw AlreadyReviewed();
        }

        return access.Visible(View(order, true), true);
    }

    private async Task ReviewAsync(ShopOrder order, DateOnly[] dates, string? reason, CancellationToken ct)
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

        await PaymentSettings.InitializeAsync(db, order, ct);
        OrderDocuments.Initialize(order);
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
            order.Currency, order.SubmittedAtUtc, order.DeliveryFee);

    internal static OrderView View(ShopOrder order, bool management)
    {
        var lines = JsonSerializer.Deserialize<OrderLine[]>(order.ItemsJson)!;
        var changes = JsonSerializer.Deserialize<OrderChanges>(order.ChangesJson)!;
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
                    order.CompletionDates.Length == 0 ? null : order.CompletionDates[index], preparation,
                    changes.Cancelled.Contains(index), changes.OnHold.Contains(index), changes.Instructions.GetValueOrDefault(index),
                    changes.Stage(index), changes.Production.ContainsKey(index), changes.Fulfilled(index)));
            }
        }

        var history = new List<OrderEvent> { new("Submitted", order.SubmittedAtUtc) };
        if (order.ReviewedAtUtc is { } reviewed)
        {
            history.Add(new(order.DeclineReason is null ? "Accepted" : "Declined", reviewed));
        }

        var pending = changes.PendingOffers().Select(row => row.RequestId).ToHashSet();
        history.AddRange(changes.Events.Where(row => management || row.Action is not ("Mark urgent" or "Clear urgency"))
            .Select(row => new OrderEvent(row.Action, row.AtUtc,
            row.Management ? "Tailor" : "Customer", row.Garment, row.Reason, row.Amount, row.Date, row.PreviousDate,
            pending.Contains(row.RequestId) ? row.RequestId : null, management ? row.Previous : null)));
        decimal subtotal = garments.Where(row => !row.Cancelled).Sum(row => lines[row.ItemIndex].Price);
        return new(Summary(order), order.Phone, order.Email, order.WalkInId.HasValue, order.PreferredDate,
            lines, garments, history, order.DeclineReason, order.Revision,
            subtotal, changes.DiscountFor(subtotal), order.Status == OrderStatus.Cancelled ? 0 : changes.Charges(),
            management ? order.WalkInId : null, order.Status == OrderStatus.Accepted ? changes.Progress(order.Quantity) : order.Status.ToString(),
            management && changes.Urgent, changes.Alterations, changes.Fulfillment);
    }

    private static ProblemException CartChanged() =>
        ProblemException.Conflict("cart_changed", "Your cart, pricing or measurements changed. Check the updated details before placing your order.");

    private static ProblemException AlreadyReviewed() =>
        ProblemException.Conflict("already_reviewed", "This order has already been reviewed.");
}
