using TailorSpadi.Application.Features.Subscriptions;
using TailorSpadi.Application.Features.Tenants;

namespace TailorSpadi.Api.Endpoints;

public sealed class SubscriptionWorker(IServiceScopeFactory scopes, ILogger<SubscriptionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<BusinessControls>().ReactivateDue(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<SubscriptionLifecycle>().ProcessDue(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Subscription processing unavailable ({ErrorType})", ex.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
