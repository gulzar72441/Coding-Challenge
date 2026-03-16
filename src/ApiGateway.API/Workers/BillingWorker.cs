using ApiGateway.Core.Interfaces;

namespace ApiGateway.API.Workers;

public class BillingWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<BillingWorker> _logger;

    public BillingWorker(IServiceProvider serviceProvider, ILogger<BillingWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("BillingWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.UtcNow;
            
            // Run on the 1st of every month at ~02:00.
            var nextRun = new DateTime(now.Year, now.Month, 1, 2, 0, 0, DateTimeKind.Utc);
            
            // If it's already past 02:00 on the 1st, or it's not the 1st, schedule for next month
            if (now >= nextRun)
            {
                nextRun = nextRun.AddMonths(1);
            }

            var delay = nextRun - now;
            _logger.LogInformation("BillingWorker will run next at {NextRun} (in {DelayHours} hours).", nextRun, delay.TotalHours);

            try
            {
                await Task.Delay(delay, stoppingToken);

                if (!stoppingToken.IsCancellationRequested)
                {
                    using var scope = _serviceProvider.CreateScope();
                    var billingJob = scope.ServiceProvider.GetRequiredService<IBillingJobService>();

                    var runFor = DateTime.UtcNow.AddMonths(-1);
                    await billingJob.RunAsync(runFor.Year, runFor.Month, stoppingToken);
                }
            }
            catch (TaskCanceledException)
            {
                _logger.LogInformation("BillingWorker cancelled.");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred executing billing job.");
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
        }
        
        _logger.LogInformation("BillingWorker stopping.");
    }
}
