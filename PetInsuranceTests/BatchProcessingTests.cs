using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using PetInsurance.Controllers;
using PetInsurance.Data;
using PetInsurance.DTOs;
using PetInsurance.Exceptions;
using PetInsurance.Models;
using PetInsurance.Repositories.Interfaces;
using PetInsurance.Services;
using PetInsurance.Services.Interfaces;
using PetInsurance.Settings;

namespace PetInsuranceTests;

[TestFixture]
public class BatchProcessingTests
{
    [Test]
    public async Task BatchJobStore_EnqueueAndComplete_TracksStatusAndCounts()
    {
        var store = new BatchJobStore();
        var jobId = await store.EnqueueExcelImportAsync([1, 2, 3]);

        var pending = store.GetJob(jobId);
        pending.Should().NotBeNull();
        pending!.Status.Should().Be("Pending");

        store.MarkProcessing(jobId);
        store.GetJob(jobId)!.Status.Should().Be("Processing");

        store.MarkCompleted(jobId, importedQuotes: 5, importedCustomers: 2, importedPets: 3);
        var completed = store.GetJob(jobId)!;
        completed.Status.Should().Be("Completed");
        completed.ImportedQuotes.Should().Be(5);
        completed.ImportedCustomers.Should().Be(2);
        completed.ImportedPets.Should().Be(3);
        completed.CompletedAt.Should().NotBeNull();
    }

    [Test]
    public async Task BatchController_EnqueueQuotesImport_ValidXlsx_ReturnsAcceptedWithJobId()
    {
        var store = new BatchJobStore();
        var controller = CreateBatchController(store);

        using var ms = new MemoryStream([1, 2, 3, 4]);
        IFormFile file = new FormFile(ms, 0, ms.Length, "file", "quotes.xlsx");

        var result = await controller.EnqueueQuotesImport(file, CancellationToken.None);

        result.Should().BeOfType<AcceptedAtActionResult>();
        var accepted = result as AcceptedAtActionResult;
        accepted!.ActionName.Should().Be(nameof(BatchController.GetJobStatus));
        store.GetRecentJobs().Should().HaveCount(1);
    }

    [Test]
    public void BatchController_GetJobStatus_UnknownId_ReturnsNotFound()
    {
        var store = new BatchJobStore();
        var controller = CreateBatchController(store);

        var result = controller.GetJobStatus(Guid.NewGuid());

        result.Should().BeOfType<NotFoundResult>();
    }

    [Test]
    public async Task BatchController_ExpireOverdueQuotes_ValidCronSecret_ReturnsOk()
    {
        var store = new BatchJobStore();
        var quoteService = new Mock<IQuoteService>();
        quoteService.Setup(s => s.ExpireOverdueQuotesAsync()).ReturnsAsync(3);

        var controller = CreateBatchController(store, quoteService.Object, cronSecret: "super-secret");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        controller.HttpContext.Request.Headers["X-Cron-Secret"] = "super-secret";

        var result = await controller.ExpireOverdueQuotes();

        result.Should().BeOfType<OkObjectResult>();
        quoteService.Verify(s => s.ExpireOverdueQuotesAsync(), Times.Once);
    }

    [Test]
    public async Task BatchController_ExpireOverdueQuotes_InvalidCronSecret_ReturnsUnauthorized()
    {
        var store = new BatchJobStore();
        var quoteService = new Mock<IQuoteService>();
        var controller = CreateBatchController(store, quoteService.Object, cronSecret: "super-secret");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        controller.HttpContext.Request.Headers["X-Cron-Secret"] = "wrong-secret";

        var result = await controller.ExpireOverdueQuotes();

        result.Should().BeOfType<UnauthorizedResult>();
        quoteService.Verify(s => s.ExpireOverdueQuotesAsync(), Times.Never);
    }

    [Test]
    public async Task QuoteService_ExpireOverdueQuotesAsync_ReturnsRepositoryCount()
    {
        var quoteRepo = new Mock<IQuoteRepository>();
        quoteRepo.Setup(r => r.ExpireOverdueQuotesAsync(It.IsAny<DateTime>())).ReturnsAsync(4);

        var service = new QuoteService(
            Mock.Of<ICustomerRepository>(),
            Mock.Of<IPetRepository>(),
            quoteRepo.Object,
            Mock.Of<IQuoteCoverageRepository>(),
            Mock.Of<IPremiumCalculatorService>(),
            Options.Create(new PremiumSettings()),
            Mock.Of<ILogger<QuoteService>>());

        int count = await service.ExpireOverdueQuotesAsync();

        count.Should().Be(4);
    }

    [Test]
    public async Task BatchController_EnqueueQuotesImport_OversizedFile_ThrowsBusinessRuleException()
    {
        var store = new BatchJobStore();
        var controller = CreateBatchController(store);

        using var ms = new MemoryStream(new byte[1]);
        IFormFile file = new FormFile(ms, 0, (10 * 1024 * 1024) + 1, "file", "huge.xlsx");

        Func<Task> act = () => controller.EnqueueQuotesImport(file, CancellationToken.None);

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Test]
    public async Task DatabaseHealthCheck_ConnectedDb_ReturnsHealthy()
    {
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        var check = new DatabaseHealthCheck(dbContext);
        var result = await check.CheckHealthAsync(new HealthCheckContext());

        result.Status.Should().Be(HealthStatus.Healthy);
    }

    private static BatchController CreateBatchController(
        BatchJobStore store,
        IQuoteService? quoteService = null,
        string? cronSecret = null)
    {
        var configValues = new Dictionary<string, string?>();
        if (cronSecret is not null)
        {
            configValues["Cron:Secret"] = cronSecret;
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();

        return new BatchController(store, quoteService ?? Mock.Of<IQuoteService>(), config);
    }

    [Test]
    public async Task QuoteService_CreateQuotesBatchAsync_PartialSuccess_ReturnsCreatedAndErrors()
    {
        var customerRepo = new Mock<ICustomerRepository>();
        var petRepo = new Mock<IPetRepository>();
        var quoteRepo = new Mock<IQuoteRepository>();
        var coverageRepo = new Mock<IQuoteCoverageRepository>();
        var calculator = new Mock<IPremiumCalculatorService>();
        var logger = new Mock<ILogger<QuoteService>>();
        var settings = Options.Create(new PremiumSettings
        {
            BasePremium = 50m,
            MaxEligibleAge = 15,
            QuoteExpiryDays = 5
        });

        var customer = new Customer { CustomerId = 1, Email = "a@example.com", IsActive = true };
        var pet = new Pet
        {
            PetId = 10,
            CustomerId = 1,
            PetName = "Buddy",
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-3),
            IsActive = true
        };

        customerRepo.Setup(r => r.GetCustomerByIdAsync(1)).ReturnsAsync(customer);
        customerRepo.Setup(r => r.GetCustomerByIdAsync(999)).ReturnsAsync((Customer?)null);
        petRepo.Setup(r => r.GetPetByIdAsync(10)).ReturnsAsync(pet);
        quoteRepo.Setup(r => r.HasDuplicateActiveQuoteAsync(1, 10, It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<bool>()))
            .ReturnsAsync(false);
        calculator.Setup(c => c.CalculatePremium(3, pet, 5000m, 250m, 80m, false, false))
            .Returns((50m, 0m, 0m, 0m, 50m));
        quoteRepo.Setup(r => r.AddQuoteAsync(It.IsAny<Quote>()))
            .Callback<Quote>(q => q.QuoteId = 42)
            .Returns(Task.CompletedTask);
        quoteRepo.Setup(r => r.SaveQuoteChangesAsync()).Returns(Task.CompletedTask);

        var service = new QuoteService(
            customerRepo.Object,
            petRepo.Object,
            quoteRepo.Object,
            coverageRepo.Object,
            calculator.Object,
            settings,
            logger.Object);

        var batch = new List<CreateQuoteDto>
        {
            new() { CustomerId = 1, PetId = 10, AnnualLimit = 5000m, Deductible = 250m, ReimbursementPct = 80m },
            new() { CustomerId = 999, PetId = 10, AnnualLimit = 5000m, Deductible = 250m, ReimbursementPct = 80m }
        };

        var result = await service.CreateQuotesBatchAsync(batch);

        result.Total.Should().Be(2);
        result.Succeeded.Should().Be(1);
        result.Failed.Should().Be(1);
        result.CreatedQuoteIds.Should().ContainSingle().Which.Should().Be(42);
        result.Errors.Should().ContainSingle();
        result.Errors[0].Index.Should().Be(1);
    }

    [Test]
    public async Task QuoteService_CreateQuotesBatchAsync_EmptyList_ThrowsBusinessRuleException()
    {
        var service = new QuoteService(
            Mock.Of<ICustomerRepository>(),
            Mock.Of<IPetRepository>(),
            Mock.Of<IQuoteRepository>(),
            Mock.Of<IQuoteCoverageRepository>(),
            Mock.Of<IPremiumCalculatorService>(),
            Options.Create(new PremiumSettings()),
            Mock.Of<ILogger<QuoteService>>());

        Func<Task> act = () => service.CreateQuotesBatchAsync([]);

        await act.Should().ThrowAsync<BusinessRuleException>();
    }
}
