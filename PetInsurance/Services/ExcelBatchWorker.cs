using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PetInsurance.Services.Interfaces;

namespace PetInsurance.Services;

public class ExcelBatchWorker : BackgroundService
{
    private readonly BatchJobStore _jobStore;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExcelBatchWorker> _logger;

    public ExcelBatchWorker(
        BatchJobStore jobStore,
        IServiceScopeFactory scopeFactory,
        ILogger<ExcelBatchWorker> logger)
    {
        _jobStore = jobStore;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _jobStore.Reader.ReadAllAsync(stoppingToken))
        {
            _jobStore.MarkProcessing(job.JobId);

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var excelService = scope.ServiceProvider.GetRequiredService<IExcelService>();
                using var stream = new MemoryStream(job.FileBytes);

                var (quotes, customers, pets) = await excelService.ImportQuotesFromExcelAsync(stream);
                _jobStore.MarkCompleted(job.JobId, quotes, customers, pets);
                _logger.LogInformation("Batch Excel import job {JobId} completed: {Quotes} quotes, {Customers} customers, {Pets} pets",
                    job.JobId, quotes, customers, pets);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Batch Excel import job {JobId} failed", job.JobId);
                _jobStore.MarkFailed(job.JobId, ex.Message);
            }
        }
    }
}
