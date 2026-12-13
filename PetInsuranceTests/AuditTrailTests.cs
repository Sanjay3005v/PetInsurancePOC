using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;
using PetInsurance.Controllers;
using PetInsurance.Data;
using PetInsurance.Models;

namespace PetInsuranceTests;

[TestFixture]
public class AuditTrailTests
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;

    [SetUp]
    public async Task Setup()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        await _connection.OpenAsync();

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "agent.jane")],
                "TestAuth"))
        };
        var httpContextAccessor = new Mock<IHttpContextAccessor>();
        httpContextAccessor.Setup(a => a.HttpContext).Returns(httpContext);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new AuditSaveChangesInterceptor(httpContextAccessor.Object))
            .Options;

        _context = new AppDbContext(options);
        await _context.Database.EnsureCreatedAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public async Task SaveChangesAsync_AddAndUpdateCustomer_WritesAuditLogsWithEntityIdAndUser()
    {
        var customer = new Customer
        {
            FirstName = "Jane",
            LastName = "Doe",
            Email = "jane@example.com",
            Phone = "555-0100",
            ZipCode = "10001"
        };

        _context.Customers.Add(customer);
        await _context.SaveChangesAsync();

        customer.Phone = "555-0200";
        await _context.SaveChangesAsync();

        var logs = await _context.AuditLogs
            .OrderBy(a => a.AuditLogId)
            .ToListAsync();

        logs.Should().HaveCount(2);
        logs[0].EntityName.Should().Be("Customer");
        logs[0].Action.Should().Be("Created");
        logs[0].EntityId.Should().Be(customer.CustomerId.ToString());
        logs[0].PerformedBy.Should().Be("agent.jane");

        logs[1].Action.Should().Be("Updated");
        logs[1].EntityId.Should().Be(customer.CustomerId.ToString());
        logs[1].ChangesJson.Should().Contain("555-0100").And.Contain("555-0200");
    }

    [Test]
    public async Task AuditController_GetAuditLogs_FiltersByEntityName()
    {
        _context.Customers.Add(new Customer
        {
            FirstName = "Alex",
            LastName = "Smith",
            Email = "alex@example.com",
            Phone = "555-0111",
            ZipCode = "90210"
        });
        await _context.SaveChangesAsync();

        var controller = new AuditController(_context);
        var result = await controller.GetAuditLogs(entityName: "Customer", entityId: null, limit: 10);

        result.Should().BeOfType<OkObjectResult>();
        var ok = result as OkObjectResult;
        var items = ok!.Value as List<AuditLog>;
        items.Should().NotBeNull();
        items!.Should().ContainSingle(l => l.EntityName == "Customer" && l.Action == "Created");
    }
}
