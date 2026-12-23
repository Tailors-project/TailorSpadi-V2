using Mediator;

namespace TailorSpadi.Application.Features.Commerce;

public sealed record GetCustomerProfile() : IQuery<CustomerDetails>;
public sealed record EditCustomerProfile(CustomerEdit Input) : ICommand<CustomerDetails>;
public sealed record GetCustomerAddresses() : IQuery<List<AddressView>>;
public sealed record SaveCustomerAddress(Guid? Id, AddressInput Input) : ICommand<AddressView>;
public sealed record DeleteCustomerAddress(Guid Id) : ICommand<Unit>;
public sealed record GetMeasurements() : IQuery<List<MeasurementView>>;
public sealed record SaveMeasurement(Guid? Id, MeasurementInput Input) : ICommand<MeasurementView>;
public sealed record DeleteMeasurement(Guid Id) : ICommand<Unit>;

public sealed class CustomerRequestsHandler(CustomerService service) :
    IQueryHandler<GetCustomerProfile, CustomerDetails>,
    ICommandHandler<EditCustomerProfile, CustomerDetails>,
    IQueryHandler<GetCustomerAddresses, List<AddressView>>,
    ICommandHandler<SaveCustomerAddress, AddressView>,
    ICommandHandler<DeleteCustomerAddress, Unit>,
    IQueryHandler<GetMeasurements, List<MeasurementView>>,
    ICommandHandler<SaveMeasurement, MeasurementView>,
    ICommandHandler<DeleteMeasurement, Unit>
{
    public async ValueTask<CustomerDetails> Handle(GetCustomerProfile request, CancellationToken ct) =>
        await service.ProfileAsync(null, ct);

    public async ValueTask<CustomerDetails> Handle(EditCustomerProfile request, CancellationToken ct) =>
        await service.ProfileAsync(request.Input, ct);

    public async ValueTask<List<AddressView>> Handle(GetCustomerAddresses request, CancellationToken ct) =>
        await service.AddressesAsync(ct);

    public async ValueTask<AddressView> Handle(SaveCustomerAddress request, CancellationToken ct) =>
        await service.SaveAddressAsync(request.Id, request.Input, ct);

    public async ValueTask<Unit> Handle(DeleteCustomerAddress request, CancellationToken ct)
    {
        await service.DeleteAddressAsync(request.Id, ct);
        return Unit.Value;
    }

    public async ValueTask<List<MeasurementView>> Handle(GetMeasurements request, CancellationToken ct) =>
        await service.MeasurementsAsync(ct);

    public async ValueTask<MeasurementView> Handle(SaveMeasurement request, CancellationToken ct) =>
        await service.SaveMeasurementAsync(request.Id, request.Input, ct);

    public async ValueTask<Unit> Handle(DeleteMeasurement request, CancellationToken ct)
    {
        await service.DeleteMeasurementAsync(request.Id, ct);
        return Unit.Value;
    }
}
