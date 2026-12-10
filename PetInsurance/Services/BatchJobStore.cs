using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using PetInsurance.DTOs;

namespace PetInsurance.Services;

public record ExcelImportJob(Guid JobId, byte[] FileBytes);

public class BatchJobStore
{
    private readonly Channel<ExcelImportJob> _channel = Channel.CreateUnbounded<ExcelImportJob>();
    private readonly ConcurrentDictionary<Guid, BatchJobStatusDto> _jobs = new();

    public async ValueTask<Guid> EnqueueExcelImportAsync(byte[] fileBytes, CancellationToken cancellationToken = default)
    {
        var jobId = Guid.NewGuid();
        var status = new BatchJobStatusDto
        {
            JobId = jobId,
            JobType = "ExcelQuoteImport",
            Status = "Pending",
            CreatedAt = DateTime.UtcNow
        };

        _jobs[jobId] = status;
        await _channel.Writer.WriteAsync(new ExcelImportJob(jobId, fileBytes), cancellationToken);
        return jobId;
    }

    public ChannelReader<ExcelImportJob> Reader => _channel.Reader;

    public BatchJobStatusDto? GetJob(Guid jobId)
    {
        return _jobs.TryGetValue(jobId, out var job) ? job : null;
    }

    public IReadOnlyList<BatchJobStatusDto> GetRecentJobs(int limit = 20)
    {
        return _jobs.Values
            .OrderByDescending(j => j.CreatedAt)
            .Take(limit)
            .ToList();
    }

    public void MarkProcessing(Guid jobId)
    {
        if (_jobs.TryGetValue(jobId, out var job))
        {
            job.Status = "Processing";
        }
    }

    public void MarkCompleted(Guid jobId, int importedQuotes, int importedCustomers, int importedPets)
    {
        if (_jobs.TryGetValue(jobId, out var job))
        {
            job.Status = "Completed";
            job.CompletedAt = DateTime.UtcNow;
            job.ImportedQuotes = importedQuotes;
            job.ImportedCustomers = importedCustomers;
            job.ImportedPets = importedPets;
        }
    }

    public void MarkFailed(Guid jobId, string errorMessage)
    {
        if (_jobs.TryGetValue(jobId, out var job))
        {
            job.Status = "Failed";
            job.CompletedAt = DateTime.UtcNow;
            job.ErrorMessage = errorMessage;
        }
    }
}
