using Mediator;
using Microsoft.AspNetCore.SignalR;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Api.Security;
using TailorSpadi.Application.Features.Commerce;

namespace TailorSpadi.Api.Endpoints;

public static class CommerceEndpoints
{
    public static IEndpointRouteBuilder MapCommerceEndpoints(this IEndpointRouteBuilder app)
    {
        var commerce = app.MapGroup("");
        commerce.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "private, no-store";
            var result = await next(context);
            var http = context.HttpContext;
            if (!HttpMethods.IsGet(http.Request.Method) && http.Request.Path.Value?.Contains("/orders", StringComparison.Ordinal) == true
                && http.RequestServices.GetRequiredService<ITenantContext>().TenantId is Guid tenant)
            {
                var hub = http.RequestServices.GetRequiredService<IHubContext<NotificationHub>>();
                try
                {
                    await hub.Clients.Group(NotificationHub.Dashboard(tenant)).SendAsync("DashboardChanged");
                }
                catch (Exception error)
                {
                    http.RequestServices.GetRequiredService<ILogger<NotificationHub>>()
                        .LogWarning(error, "Could not notify dashboard viewers for {Tenant}", tenant);
                }
            }
            return result;
        });
        MapCart(commerce);
        MapOrders(commerce);
        MapCustomer(commerce);
        MapDirectory(commerce);
        return app;
    }

    private static void MapCart(IEndpointRouteBuilder app)
    {
        var cart = app.MapGroup("/api/cart").WithTags("Cart");
        cart.MapGet("", async (HttpContext http, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetCart(GuestCartCookie.ReadHash(http, issue: true)), ct);
            if (result.RenewGuestCookie)
            {
                GuestCartCookie.Renew(http);
            }

            return Results.Ok(result.Cart);
        });

        var writes = cart.MapGroup("").AddEndpointFilter<CookieRequestGuard>();
        writes.MapPost("/merge", async (HttpContext http, IMediator mediator, CancellationToken ct) =>
        {
            var view = await mediator.Send(new MergeCart(GuestCartCookie.ReadHash(http)), ct);
            GuestCartCookie.Clear(http);
            return Results.Ok(view);
        }).RequireAuthorization(AuthPolicies.TenantUser);

        writes.MapPost("/items", async (AddCartItem input, HttpContext http, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new AddToCart(GuestCartCookie.ReadHash(http, issue: true), input), ct)));

        writes.MapPut("/items/{id:guid}", async (Guid id, UpdateCartItem input, HttpContext http, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new UpdateCartLine(GuestCartCookie.ReadHash(http), id, input), ct)));

        writes.MapDelete("/items/{id:guid}", (Guid id, HttpContext http, IMediator mediator, CancellationToken ct) =>
            ChangeLineAsync(id, CartAction.Remove, http, mediator, ct));

        foreach (CartAction action in new[] { CartAction.Duplicate, CartAction.Split, CartAction.Restore })
        {
            writes.MapPost("/items/{id:guid}/" + action.ToString().ToLowerInvariant(),
                (Guid id, HttpContext http, IMediator mediator, CancellationToken ct) => ChangeLineAsync(id, action, http, mediator, ct));
        }
    }

    private static async Task<IResult> ChangeLineAsync(Guid id, CartAction action, HttpContext http, IMediator mediator, CancellationToken ct) =>
        Results.Ok(await mediator.Send(new ChangeCartLine(GuestCartCookie.ReadHash(http), id, action), ct));

    private static void MapCustomer(IEndpointRouteBuilder app)
    {
        var customer = app.MapGroup("/api/customer").WithTags("Customer").RequireAuthorization(AuthPolicies.TenantUser);
        customer.MapGet("/profile", async (IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetCustomerProfile(), ct)));
        customer.MapPut("/profile", async (CustomerEdit input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new EditCustomerProfile(input), ct)));

        customer.MapGet("/addresses", async (IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetCustomerAddresses(), ct)));
        customer.MapPost("/addresses", async (AddressInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveCustomerAddress(null, input), ct)));
        customer.MapPut("/addresses/{id:guid}", async (Guid id, AddressInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveCustomerAddress(id, input), ct)));
        customer.MapDelete("/addresses/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DeleteCustomerAddress(id), ct);
            return Results.NoContent();
        });

        customer.MapGet("/measurements", async (IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetMeasurements(), ct)));
        customer.MapPost("/measurements", async (MeasurementInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveMeasurement(null, input), ct)));
        customer.MapPut("/measurements/{id:guid}", async (Guid id, MeasurementInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveMeasurement(id, input), ct)));
        customer.MapDelete("/measurements/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            await mediator.Send(new DeleteMeasurement(id), ct);
            return Results.NoContent();
        });
    }

    private static void MapOrders(IEndpointRouteBuilder app)
    {
        var shop = app.MapGroup("/api/customer/orders").WithTags("Orders").RequireAuthorization(AuthPolicies.TenantUser);
        var business = app.MapGroup("/api/backoffice/orders").WithTags("Orders").RequireAuthorization(AuthPolicies.TenantBackoffice);
        var settings = app.MapGroup("/api/backoffice/measurement-settings").RequireAuthorization(AuthPolicies.TenantBackoffice);
        settings.MapGet("", async (IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetMeasurementSettings(), ct)));
        settings.MapPut("", async (MeasurementSettings input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveMeasurementSettings(input), ct)));
        business.MapPut("/{id:guid}/garments/{index:int}", async (Guid id, int index, PreparationInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new PrepareGarment(id, index, input), ct)));
        shop.MapPost("/designs", async (DesignInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SubmitDesign(input), ct)));
        business.MapPost("/designs/{id:guid}/quotes", async (Guid id, QuoteInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SendQuote(id, input), ct)));
        shop.MapPost("/designs/{id:guid}/answer", async (Guid id, QuoteDecision input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new AnswerQuote(id, input), ct)));
        business.MapGet("/dashboard", async ([AsParameters] Dashboard query, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(query, ct)));
        business.MapGet("/reports", async ([AsParameters] ShopReport query, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(query, ct)));
        business.MapGet("/payments", async (int? page, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new PaymentOverview(page ?? 1), ct)));
        business.MapPut("/payments/settings", async (PaymentSettings input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new UpdatePaymentSettings(input), ct)));
        business.MapGet("/{id:guid}/payments/{entryId:guid}/receipt", async (Guid id, Guid entryId, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new PrintReceipt(id, entryId), ct)));
        business.MapPost("/{id:guid}/payments", async (Guid id, PaymentInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new RecordPayment(id, input, false), ct)));
        business.MapPost("/{id:guid}/deposit", async (Guid id, PaymentInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new RecordPayment(id, input, true), ct)));
        business.MapPut("/fulfillment", async (FulfillmentSettings input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveFulfillmentSettings(input), ct)));
        business.MapGet("/tasks", async (bool? all, WorkBoard board, CancellationToken ct) =>
            Results.Ok(await board.ReadAsync(all == true, ct)));
        business.MapPost("/{id:guid}/tasks", async (Guid id, WorkInput input, WorkBoard board, CancellationToken ct) =>
            Results.Ok(new { updated = await board.ChangeAsync(id, input, ct) }));
        business.MapGet("/{id:guid}/task-dates", async (Guid id, int garment, DateOnly date, WorkBoard board, CancellationToken ct) =>
            Results.Ok(await board.PreviewAsync(id, garment, date, ct)));
        business.MapPost("/{id:guid}/stages", async (Guid id, StageInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new UpdateStage(id, input), ct)));
        business.MapGet("/workshop", async ([AsParameters] WorkshopQuery query, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(query, ct)));
        MapOrderQueries(shop, false);
        MapOrderQueries(business, true);
        shop.MapPost("", async (CheckoutInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SubmitOrder(input), ct)));
        business.MapPost("", async (WalkInOrderInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new CreateWalkInOrder(input), ct)));
        business.MapPost("/{id:guid}/accept", async (Guid id, AcceptOrderInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new AcceptOrder(id, input), ct)));
        business.MapPost("/{id:guid}/decline", async (Guid id, DeclineOrderInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new DeclineOrder(id, input), ct)));
    }

    private static void MapOrderQueries(RouteGroupBuilder group, bool management)
    {
        group.MapGet("/fulfillment", async (IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetFulfillmentSettings(management), ct)));
        group.MapPost("/{id:guid}/fulfillment", async (Guid id, FulfillmentInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new UpdateFulfillment(management, id, input), ct)));
        group.MapGet("/designs", async (int? page, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListDesigns(management, page ?? 1), ct)));
        group.MapGet("/designs/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetDesign(management, id), ct)));
        group.MapPost("/{id:guid}/repeat", async (Guid id, long? cartRevision, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new RepeatOrder(id, management, cartRevision), ct)));
        group.MapPost("/{id:guid}/changes", async (Guid id, ChangeInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ChangeOrder(management, id, input), ct)));
        group.MapGet("", async (int? page, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new ListOrders(management, page ?? 1), ct)));
        group.MapGet("/{id:guid}/documents/{kind}", async (Guid id, string kind, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetDocuments(management, id, kind), ct)));
        group.MapGet("/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetOrder(management, id), ct)));
    }

    private static void MapDirectory(IEndpointRouteBuilder app)
    {
        var directory = app.MapGroup("/api/backoffice/customers").WithTags("Customers").RequireAuthorization(AuthPolicies.TenantBackoffice);
        directory.MapGet("", async (string? search, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new FindShopCustomers(search), ct)));
        directory.MapGet("/{kind}/{id:guid}", async (string kind, Guid id, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new GetShopCustomer(kind, id), ct)));
        directory.MapPost("/{id:guid}/wearers", async (Guid id, MeasurementInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveWalkInWearer(id, null, input), ct)));
        directory.MapPut("/{id:guid}/wearers/{wearer:guid}", async (Guid id, Guid wearer, MeasurementInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveWalkInWearer(id, wearer, input), ct)));
        directory.MapPost("", async (WalkInInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveWalkIn(null, input), ct)));
        directory.MapPut("/{id:guid}", async (Guid id, WalkInInput input, IMediator mediator, CancellationToken ct) =>
            Results.Ok(await mediator.Send(new SaveWalkIn(id, input), ct)));
    }
}
