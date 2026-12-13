using Mediator;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record FindShopCustomers(string? Search) : IQuery<List<CustomerEntry>>;
public sealed record GetShopCustomer(string Kind, Guid Id) : IQuery<CustomerEntry>;
public sealed record SaveWalkIn(Guid? Id, WalkInInput Input) : ICommand<CustomerEntry>;

public sealed class DirectoryRequestsHandler(CustomerDirectory service) :
    IQueryHandler<FindShopCustomers, List<CustomerEntry>>,
    IQueryHandler<GetShopCustomer, CustomerEntry>,
    ICommandHandler<SaveWalkIn, CustomerEntry>
{
    public async ValueTask<List<CustomerEntry>> Handle(FindShopCustomers request, CancellationToken ct) =>
        await service.ListAsync(request.Search, ct);

    public async ValueTask<CustomerEntry> Handle(GetShopCustomer request, CancellationToken ct) =>
        await service.GetAsync(request.Kind, request.Id, ct);

    public async ValueTask<CustomerEntry> Handle(SaveWalkIn request, CancellationToken ct) =>
        await service.SaveAsync(request.Id, request.Input, ct);
}
