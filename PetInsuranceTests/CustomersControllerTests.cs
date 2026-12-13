using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NUnit.Framework;
using PetInsurance.Controllers;
using PetInsurance.DTOs;
using PetInsurance.Models;
using PetInsurance.Repositories.Interfaces;

namespace PetInsuranceTests;

[TestFixture]
public class CustomersControllerTests
{
    private Mock<ICustomerRepository> _mockCustomerRepo = null!;
    private CustomersController _controller = null!;

    [SetUp]
    public void Setup()
    {
        _mockCustomerRepo = new Mock<ICustomerRepository>();
        _controller = new CustomersController(_mockCustomerRepo.Object);
    }

    [Test]
    public async Task SearchCustomers_ReturnsMappedCustomersWithAddressAndActivePets()
    {
        var customers = new List<Customer>
        {
            new()
            {
                CustomerId = 1,
                FirstName = "Alice",
                LastName = "Johnson",
                Email = "alice@example.com",
                Phone = "555-0101",
                ZipCode = "10001",
                CommunicationPreference = "Email",
                AddressLine1 = "120 Broadway",
                City = "New York",
                State = "NY",
                IsActive = true,
                Pets =
                [
                    new Pet
                    {
                        PetId = 10,
                        CustomerId = 1,
                        PetName = "Bella",
                        Species = "Dog",
                        Breed = "Golden Retriever",
                        DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-3),
                        Gender = "Female",
                        HasPreExistingCondition = false,
                        Weight = 55m,
                        VaccinationStatus = "UpToDate",
                        MicrochipNumber = "MC-123",
                        Color = "Golden",
                        IsActive = true
                    },
                    new Pet
                    {
                        PetId = 11,
                        CustomerId = 1,
                        PetName = "InactivePet",
                        IsActive = false
                    }
                ]
            }
        };

        _mockCustomerRepo.Setup(r => r.SearchActiveCustomersAsync("alice", 20)).ReturnsAsync(customers);

        var result = await _controller.SearchCustomers("alice", 20);

        result.Should().BeOfType<OkObjectResult>();
        var okResult = (OkObjectResult)result;
        var dtos = okResult.Value.Should().BeAssignableTo<List<CustomerSearchDto>>().Subject;

        dtos.Should().HaveCount(1);
        dtos[0].FullName.Should().Be("Alice Johnson");
        dtos[0].AddressLine1.Should().Be("120 Broadway");
        dtos[0].City.Should().Be("New York");
        dtos[0].State.Should().Be("NY");
        dtos[0].Pets.Should().HaveCount(1);
        dtos[0].Pets[0].PetName.Should().Be("Bella");
        dtos[0].Pets[0].Age.Should().Be(3);
    }
}
