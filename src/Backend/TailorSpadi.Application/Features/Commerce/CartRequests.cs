using Mediator;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record GetCart(string? GuestHash) : IQuery<CartRead>;
public sealed record MergeCart(string? GuestHash) : ICommand<CartView>;
public sealed record AddToCart(string? GuestHash, AddCartItem Input) : ICommand<CartView>;
public sealed record UpdateCartLine(string? GuestHash, Guid Id, UpdateCartItem Input) : ICommand<CartView>;
public sealed record ChangeCartLine(string? GuestHash, Guid Id, CartAction Action) : ICommand<CartView>;

public sealed class CartRequestsHandler(CartService service) :
    IQueryHandler<GetCart, CartRead>,
    ICommandHandler<MergeCart, CartView>,
    ICommandHandler<AddToCart, CartView>,
    ICommandHandler<UpdateCartLine, CartView>,
    ICommandHandler<ChangeCartLine, CartView>
{
    public async ValueTask<CartRead> Handle(GetCart request, CancellationToken ct) =>
        await service.ReadAsync(request.GuestHash, ct);

    public async ValueTask<CartView> Handle(MergeCart request, CancellationToken ct) =>
        await service.MergeAsync(request.GuestHash, ct);

    public async ValueTask<CartView> Handle(AddToCart request, CancellationToken ct) =>
        await service.AddAsync(request.GuestHash, request.Input, ct);

    public async ValueTask<CartView> Handle(UpdateCartLine request, CancellationToken ct) =>
        await service.UpdateAsync(request.GuestHash, request.Id, request.Input, ct);

    public async ValueTask<CartView> Handle(ChangeCartLine request, CancellationToken ct) =>
        await service.ChangeLineAsync(request.GuestHash, request.Id, request.Action, ct);
}
