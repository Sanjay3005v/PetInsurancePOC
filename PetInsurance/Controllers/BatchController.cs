using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using PetInsurance.Exceptions;
using PetInsurance.Models;
using PetInsurance.Services;
using PetInsurance.Services.Interfaces;

namespace PetInsurance.Controllers;

[Authorize(Roles = $"{UserRoles.Admin},{UserRoles.Agent}")]
[EnableRateLimiting("batch")]
[Route("api/[controller]")]
[ApiController]
public class BatchController : ControllerBase
{
    private const long MaxUploadBytes = 10 * 1024 * 1024;
    private readonly BatchJobStore _jobStore;
    private readonly IQuoteService _quoteService;
    private readonly IConfiguration _configuration;

    public BatchController(
        BatchJobStore jobStore,
        IQuoteService quoteService,
        IConfiguration configuration)
    {
        _jobStore = jobStore;
        _quoteService = quoteService;
        _configuration = configuration;
    }

    [RequestSizeLimit(MaxUploadBytes)]
    [HttpPost("quotes/import")]
    public async Task<IActionResult> EnqueueQuotesImport(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new BusinessRuleException("Please provide a valid Excel file.");
        }

        if (file.Length > MaxUploadBytes)
        {
            throw new BusinessRuleException("Excel file size must not exceed 10 MB.");
        }

        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException("Only .xlsx Excel files are supported.");
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, cancellationToken);
        var jobId = await _jobStore.EnqueueExcelImportAsync(ms.ToArray(), cancellationToken);

        return AcceptedAtAction(
            nameof(GetJobStatus),
            new { jobId },
            new
            {
                JobId = jobId,
                Status = "Pending",
                Message = "Excel import job queued for background processing."
            });
    }

    /// <summary>
    /// Expires all active quotes whose ExpiryDate has passed.
    /// Accepts either a valid JWT or a matching X-Cron-Secret header for external schedulers.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("quotes/expire")]
    public async Task<IActionResult> ExpireOverdueQuotes()
    {
        if (!IsAuthorizedForCronOrUser())
        {
            return Unauthorized();
        }

        int expiredCount = await _quoteService.ExpireOverdueQuotesAsync();
        return Ok(new
        {
            ExpiredQuotes = expiredCount,
            ExecutedAtUtc = DateTime.UtcNow
        });
    }

    [HttpGet("jobs/{jobId:guid}")]
    public IActionResult GetJobStatus(Guid jobId)
    {
        var job = _jobStore.GetJob(jobId);
        if (job is null)
        {
            return NotFound();
        }

        return Ok(job);
    }

    [HttpGet("jobs")]
    public IActionResult GetRecentJobs([FromQuery] int limit = 20)
    {
        var boundedLimit = Math.Clamp(limit, 1, 100);
        return Ok(_jobStore.GetRecentJobs(boundedLimit));
    }

    private bool IsAuthorizedForCronOrUser()
    {
        if (User?.Identity?.IsAuthenticated == true && User.IsInRole(UserRoles.Admin))
        {
            return true;
        }

        var configuredSecret = _configuration["Cron:Secret"];
        if (string.IsNullOrWhiteSpace(configuredSecret))
        {
            return false;
        }

        if (!Request.Headers.TryGetValue("X-Cron-Secret", out var providedSecret))
        {
            return false;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(configuredSecret);
        var actualBytes = Encoding.UTF8.GetBytes(providedSecret.ToString());
        return expectedBytes.Length == actualBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }
}
