using System.Text.Json;
using Mediator;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Time;
using TailorSpadi.Domain.Commerce;

using static TailorSpadi.Domain.Identity.StaffPermission;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record DesignInput(Guid RequestId, string Name, string Description, int Quantity, DateOnly? PreferredDate,
    string? Wearer, string? Unit, Dictionary<string, decimal>? Measurements, string[]? Photos, string FabricProvider = "undecided");
public sealed record QuoteInput(int Revision, decimal Price, DateOnly CompletionDate, string FabricProvider,
    string? Notes = null, int ValidDays = 7, string[]? RequiredMeasurements = null, decimal? FabricPrice = null);
public sealed record QuoteDecision(int Revision, bool Accept, string Method = "Pickup", string? Address = null);
public sealed record Quote(int Version, Guid Author, DateTime SentAtUtc, DateTime ExpiresAtUtc, QuoteInput Terms,
    DateTime? RespondedAtUtc = null, bool? Accepted = null);
public sealed record DesignSummary(Guid Id, string Name, string CustomerName, int Revision, string Status, Guid? OrderId,
    DateOnly? PreferredDate, DateTime CreatedAtUtc);
public sealed record DesignView(DesignSummary Request, OrderLine Design, Quote[] Quotes);

public sealed record ListDesigns(bool Management, int Page) : IQuery<List<DesignSummary>>;
public sealed record GetDesign(bool Management, Guid Id) : IQuery<DesignView>;
public sealed record SubmitDesign(DesignInput Input) : ICommand<DesignView>;
public sealed record SendQuote(Guid Id, QuoteInput Input) : ICommand<DesignView>;
public sealed record AnswerQuote(Guid Id, QuoteDecision Input) : ICommand<DesignView>;

public sealed class DesignRequestsHandler(IAppDbContext db, CommerceAccess access, CustomerService customers,
    TimeProvider clock, BusinessTime time, IImageProcessor images) :
    IQueryHandler<ListDesigns, List<DesignSummary>>, IQueryHandler<GetDesign, DesignView>,
    ICommandHandler<SubmitDesign, DesignView>, ICommandHandler<SendQuote, DesignView>, ICommandHandler<AnswerQuote, DesignView>
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateOnly Today(DateTime now) => DateOnly.FromDateTime(time.ToLocalTime(now).DateTime);

    private IQueryable<DesignRequest> Designs(bool management)
    {
        Guid tenant = management ? access.Require(ViewOrders) : access.TenantId;
        Guid user = access.UserId;
        return db.DesignRequests.Where(row => row.TenantId == tenant && (management || row.UserId == user));
    }

    private async Task<DesignRequest> FindAsync(Guid id, bool management, CancellationToken ct) =>
        await Designs(management).SingleOrDefaultAsync(row => row.Id == id, ct) ?? throw CommerceInput.NotFound();

    public async ValueTask<List<DesignSummary>> Handle(ListDesigns request, CancellationToken ct)
    {
        if (request.Page is < 1 or > 1_000_000)
        {
            throw ProblemException.BadRequest("invalid_page", "Choose a valid page.");
        }

        var now = Now;
        return await Designs(request.Management).OrderByDescending(row => row.CreatedAtUtc).ThenBy(row => row.Id)
            .Skip((request.Page - 1) * 20).Take(21).Select(row => new DesignSummary(row.Id, row.Name, row.CustomerName,
                row.Revision, row.OrderId != null ? "Accepted" : row.RespondedAtUtc != null ? "Declined"
                    : row.ExpiresAtUtc == null ? "Requested" : row.ExpiresAtUtc <= now ? "Expired" : "Quoted",
                row.OrderId, row.PreferredDate, row.CreatedAtUtc)).ToListAsync(ct);
    }

    public async ValueTask<DesignView> Handle(GetDesign request, CancellationToken ct) =>
        View(await FindAsync(request.Id, request.Management, ct));

    public async ValueTask<DesignView> Handle(SubmitDesign request, CancellationToken ct)
    {
        var input = request.Input;
        var previous = Designs(false).Where(row => row.RequestId == input.RequestId);
        if (await previous.SingleOrDefaultAsync(ct) is { } existing)
        {
            return View(existing);
        }

        var now = Now;
        if (input.RequestId == Guid.Empty || input.Quantity is < 1 or > 200 || input.PreferredDate < Today(now))
        {
            throw ProblemException.BadRequest("invalid_design", "Choose 1 to 200 garments and a preferred date from today onwards.");
        }

        var customer = await customers.ProfileAsync(null, ct);
        string name = CommerceInput.Text(input.Name, 160, "garment name");
        string wearer = CommerceInput.Text(input.Wearer, 160, "wearer", false);
        string customerName = $"{customer.FirstName} {customer.LastName}".Trim();
        var values = CommerceInput.ReadMeasurements(CommerceInput.Measurements(input.Measurements ?? []));
        if (values.Count > 0)
        {
            CommerceInput.CheckUnit(input.Unit);
        }

        PrepareGarmentHandler.ValidatePrice(input.FabricProvider, 0, null);
        var line = new OrderLine(null, name, input.Quantity, 0, null, [],
            CommerceInput.Text(input.Description, 1000, "design description"), [], values,
            values.Count > 0 ? input.Unit : null, wearer.Length > 0 ? wearer : customerName, input.FabricProvider,
            Photos: OrderPhotos.Read(images, input.Photos));
        var design = new DesignRequest
        {
            TenantId = access.TenantId,
            UserId = access.UserId,
            CustomerName = customerName,
            Name = name,
            RequestId = input.RequestId,
            PreferredDate = input.PreferredDate,
            CreatedAtUtc = now,
            DesignJson = JsonSerializer.Serialize(line)
        };
        db.DesignRequests.Add(design);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (db.IsUniqueViolation(ex))
        {
            db.DiscardChanges();
            return View(await previous.SingleAsync(ct));
        }

        return View(design);
    }

    public async ValueTask<DesignView> Handle(SendQuote request, CancellationToken ct)
    {
        access.Require(ManageQuotes);
        var design = await FindAsync(request.Id, true, ct);
        var input = request.Input;
        if (design.Revision != input.Revision || design.OrderId.HasValue)
        {
            throw Unavailable();
        }

        var now = Now;
        if (input.Price is <= 0 or >= 1_000_000_000_000m || decimal.Round(input.Price, 2) != input.Price
            || input.CompletionDate < Today(now) || input.ValidDays is < 1 or > 365)
        {
            throw ProblemException.BadRequest("invalid_quote", "Enter a positive unit price, a current or future date and 1 to 365 days of validity.");
        }

        PrepareGarmentHandler.ValidatePrice(input.FabricProvider, input.Price, input.FabricPrice);
        var terms = input with
        {
            RequiredMeasurements = MeasurementSettings.ValidateFields(input.RequiredMeasurements),
            Notes = CommerceInput.Text(input.Notes, 1000, "quote notes", false)
        };
        await MeasurementSettings.RememberAsync(db, design.TenantId, terms.RequiredMeasurements, now, ct);
        var quotes = JsonSerializer.Deserialize<List<Quote>>(design.QuotesJson)!;
        var expiry = now.AddDays(input.ValidDays);
        design.FirstQuotedAtUtc ??= now;
        quotes.Add(new(quotes.Count + 1, access.UserId, now, expiry, terms));
        design.ExpiresAtUtc = expiry;
        design.RespondedAtUtc = null;
        design.QuotesJson = JsonSerializer.Serialize(quotes);
        design.Revision++;
        return await SaveAsync(design, ct);
    }

    public async ValueTask<DesignView> Handle(AnswerQuote request, CancellationToken ct)
    {
        var design = await FindAsync(request.Id, false, ct);
        var input = request.Input;
        if (design.Revision == input.Revision + 1 && design.RespondedAtUtc.HasValue && input.Accept == design.OrderId.HasValue)
        {
            return View(design);
        }

        var quotes = JsonSerializer.Deserialize<Quote[]>(design.QuotesJson)!;
        var now = Now;
        if (design.Revision != input.Revision || design.RespondedAtUtc.HasValue || quotes.Length == 0 || design.ExpiresAtUtc <= now)
        {
            throw Unavailable();
        }

        var quote = quotes[^1];
        var terms = quote.Terms;
        if (input.Accept)
        {
            var customer = await customers.ProfileAsync(null, ct);
            var original = JsonSerializer.Deserialize<OrderLine>(design.DesignJson)!;
            var line = original with
            {
                Price = terms.Price,
                FabricProvider = terms.FabricProvider,
                FabricPrice = terms.FabricPrice,
                RequiredMeasurements = terms.RequiredMeasurements!,
                QuoteNotes = terms.Notes
            };
            var order = new ShopOrder
            {
                TenantId = design.TenantId,
                UserId = design.UserId,
                CreatedBy = design.UserId,
                RequestId = design.Id,
                CustomerName = design.CustomerName,
                Phone = customer.Phone,
                Email = customer.Email,
                PreferredDate = design.PreferredDate,
                SubmittedAtUtc = now,
                Quantity = line.Quantity,
                Total = line.Price * line.Quantity,
                ItemsJson = JsonSerializer.Serialize(new[] { line })
            };
            if (!order.TryReview(design.UserId, now, Today(now), Enumerable.Repeat(terms.CompletionDate, line.Quantity).ToArray(), null))
            {
                throw ProblemException.Conflict("past_date", "Ask the tailor for a new completion date.");
            }

            await FulfillmentHandler.InitializeAsync(db, order, input.Method, input.Address, ct);
            await PaymentSettings.InitializeAsync(db, order, ct);
            OrderDocuments.Initialize(order);
            db.Orders.Add(order);
            design.OrderId = order.Id;
        }

        quotes[^1] = quote with { Accepted = input.Accept, RespondedAtUtc = now };
        design.QuotesJson = JsonSerializer.Serialize(quotes);
        design.RespondedAtUtc = now;
        design.Revision++;
        return await SaveAsync(design, ct);
    }

    private async Task<DesignView> SaveAsync(DesignRequest design, CancellationToken ct)
    {
        try
        {
            // The quote version and any new order commit in the same EF transaction.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || db.IsUniqueViolation(ex))
        {
            db.DiscardChanges();
            var current = await FindAsync(design.Id, design.UserId != access.UserId, ct);
            if (design.OrderId.HasValue && current.OrderId.HasValue)
            {
                return View(current);
            }

            throw Unavailable();
        }

        return View(design);
    }

    private DesignView View(DesignRequest row)
    {
        string status = row.OrderId.HasValue ? "Accepted" : row.RespondedAtUtc.HasValue ? "Declined"
            : !row.ExpiresAtUtc.HasValue ? "Requested" : row.ExpiresAtUtc <= Now ? "Expired" : "Quoted";
        return new(new(row.Id, row.Name, row.CustomerName, row.Revision, status, row.OrderId, row.PreferredDate, row.CreatedAtUtc),
            JsonSerializer.Deserialize<OrderLine>(row.DesignJson)!, JsonSerializer.Deserialize<Quote[]>(row.QuotesJson)!);
    }

    private static ProblemException Unavailable() =>
        ProblemException.Conflict("quote_changed", "This quote expired, changed or was answered. Review the latest version.");
}
