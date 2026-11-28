namespace Clinic_Management_System.Services
{
    public class ExpiredOtpCleanupService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ExpiredOtpCleanupService> _logger;
        private readonly IClock _clock;
        private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

        public ExpiredOtpCleanupService(
            IServiceScopeFactory scopeFactory,
            ILogger<ExpiredOtpCleanupService> logger,
            IClock clock)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _clock = clock;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(Interval);

            try
            {
                do
                {
                    await CleanupExpiredOtpsAsync(stoppingToken);
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task CleanupExpiredOtpsAsync(CancellationToken stoppingToken)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var now = _clock.UtcNow;

                var deletedCount = await dbContext.Set<ApplicationUserOTP>()
                    .Where(o => o.ValidTo < now)
                    .ExecuteDeleteAsync(stoppingToken);

                if (deletedCount > 0)
                {
                    _logger.LogInformation("Cleaned up {Count} expired OTP records.", deletedCount);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error occurred while cleaning up expired OTPs.");
            }
        }
    }
}
