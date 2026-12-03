using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using PetInsurance.DTOs;
using PetInsurance.Exceptions;
using PetInsurance.Models;
using PetInsurance.Repositories.Interfaces;
using PetInsurance.Services;
using PetInsurance.Services.Interfaces;
using PetInsurance.Settings;

namespace PetInsuranceTests;

[TestFixture]
public class QuoteServiceTests
{
    private Mock<ICustomerRepository> _mockCustomerRepo = null!;
    private Mock<IPetRepository> _mockPetRepo = null!;
    private Mock<IQuoteRepository> _mockQuoteRepo = null!;
    private Mock<IQuoteCoverageRepository> _mockCoverageRepo = null!;
    private Mock<IPremiumCalculatorService> _mockCalculator = null!;
    private Mock<ILogger<QuoteService>> _mockLogger = null!;
    private IOptions<PremiumSettings> _settings = null!;
    private QuoteService _quoteService = null!;

    [SetUp]
    public void Setup()
    {
        _mockCustomerRepo = new Mock<ICustomerRepository>();
        _mockPetRepo = new Mock<IPetRepository>();
        _mockQuoteRepo = new Mock<IQuoteRepository>();
        _mockCoverageRepo = new Mock<IQuoteCoverageRepository>();
        _mockCalculator = new Mock<IPremiumCalculatorService>();
        _mockLogger = new Mock<ILogger<QuoteService>>();

        _settings = Options.Create(new PremiumSettings
        {
            BasePremium = 50.00m,
            SeniorPetAge = 7,
            SeniorPetAdjustment = 20.00m,
            WellnessAmount = 15.00m,
            DiscountAmount = 10.00m,
            MaxEligibleAge = 15
        });

        _quoteService = new QuoteService(
            _mockCustomerRepo.Object,
            _mockPetRepo.Object,
            _mockQuoteRepo.Object,
            _mockCoverageRepo.Object,
            _mockCalculator.Object,
            _settings,
            _mockLogger.Object);
    }

    [Test]
    public async Task CreateQuoteAsync_ValidInput_CalculatesPremiumAndSets1yYearExpiry()
    {
        // Arrange
        var dto = new CreateQuoteDto
        {
            FirstName = "Alice",
            LastName = "Smith",
            Email = "alice@example.com",
            Phone = "555-1234",
            ZipCode = "12345",
            PetName = "Max",
            Species = "Dog",
            Breed = "Labrador",
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-3),
            Gender = "Male",
            HasPreExistingCondition = false,
            AnnualLimit = 5000,
            Deductible = 250,
            ReimbursementPct = 80,
            Wellness = true
        };

        var customer = new Customer { CustomerId = 1, Email = dto.Email };
        var pet = new Pet { PetId = 10, CustomerId = 1, PetName = dto.PetName };

        _mockCustomerRepo.Setup(r => r.GetCustomerByEmailAsync(dto.Email)).ReturnsAsync(customer);
        _mockPetRepo.Setup(r => r.GetPetByCustomerAndNameAsync(1, dto.PetName)).ReturnsAsync(pet);
        _mockQuoteRepo.Setup(r => r.HasDuplicateActiveQuoteAsync(1, 10, 5000, 250, 80, true)).ReturnsAsync(false);
        _mockCalculator.Setup(c => c.CalculatePremium(3, pet, 5000, 250, 80, true, false)).Returns((50, 0, 15, 0, 65));

        // Act
        int quoteId = await _quoteService.CreateQuoteAsync(dto);

        // Assert
        _mockQuoteRepo.Verify(r => r.AddQuoteAsync(It.Is<Quote>(q =>
            q.Status == QuoteStatus.Active &&
            q.FinalPremium == 65 &&
            (q.ExpiryDate - q.CreatedDate).TotalDays >= 4)), Times.Once);

        _mockQuoteRepo.Verify(r => r.SaveQuoteChangesAsync(), Times.AtLeastOnce);
    }

    [Test]
    public void CreateQuoteAsync_ZeroOrNegativeAge_ThrowsBusinessRuleException()
    {
        // Arrange
        var dto = new CreateQuoteDto
        {
            Email = "test@example.com",
            PetName = "Puppy",
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today) // Age 0
        };
        var customer = new Customer { CustomerId = 1, Email = dto.Email, IsActive = true };
        var pet = new Pet { PetId = 10, CustomerId = 1, PetName = dto.PetName, DateOfBirth = DateOnly.FromDateTime(DateTime.Today), IsActive = true };

        _mockCustomerRepo.Setup(r => r.GetCustomerByEmailAsync(dto.Email)).ReturnsAsync(customer);
        _mockPetRepo.Setup(r => r.GetPetByCustomerAndNameAsync(1, dto.PetName)).ReturnsAsync(pet);

        // Act
        Func<Task> act = async () => await _quoteService.CreateQuoteAsync(dto);

        // Assert
        act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*Pet age must be greater than zero*");
    }

    [Test]
    public void CreateQuoteAsync_DuplicateActiveQuote_ThrowsBusinessRuleException()
    {
        // Arrange
        var dto = new CreateQuoteDto
        {
            Email = "dup@example.com",
            PetName = "Rover",
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-2),
            AnnualLimit = 5000,
            Deductible = 250,
            ReimbursementPct = 80,
            Wellness = false
        };

        var customer = new Customer { CustomerId = 2, Email = dto.Email };
        var pet = new Pet { PetId = 20, CustomerId = 2, PetName = dto.PetName };

        _mockCustomerRepo.Setup(r => r.GetCustomerByEmailAsync(dto.Email)).ReturnsAsync(customer);
        _mockPetRepo.Setup(r => r.GetPetByCustomerAndNameAsync(2, dto.PetName)).ReturnsAsync(pet);
        _mockQuoteRepo.Setup(r => r.HasDuplicateActiveQuoteAsync(2, 20, 5000, 250, 80, false)).ReturnsAsync(true);

        // Act
        Func<Task> act = async () => await _quoteService.CreateQuoteAsync(dto);

        // Assert
        act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*Duplicate active quote exists*");
    }

    [Test]
    public async Task ConvertQuoteAsync_ActiveQuote_ConvertsSuccessfully()
    {
        // Arrange
        var quote = new Quote { QuoteId = 5, Status = QuoteStatus.Active };
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(5)).ReturnsAsync(quote);

        // Act
        bool result = await _quoteService.ConvertQuoteAsync(5);

        // Assert
        result.Should().BeTrue();
        quote.Status.Should().Be(QuoteStatus.Converted);
        _mockQuoteRepo.Verify(r => r.UpdateQuote(quote), Times.Once);
        _mockQuoteRepo.Verify(r => r.SaveQuoteChangesAsync(), Times.Once);
    }

    [Test]
    public void ConvertQuoteAsync_AlreadyConvertedOrExpired_ThrowsBusinessRuleException()
    {
        // Arrange
        var quote = new Quote { QuoteId = 6, Status = QuoteStatus.Converted };
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(6)).ReturnsAsync(quote);

        // Act
        Func<Task> act = async () => await _quoteService.ConvertQuoteAsync(6);

        // Assert
        act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*Quote cannot be converted*");
    }

    [Test]
    public void UpdateQuoteAsync_ExpiredQuote_ThrowsBusinessRuleException()
    {
        // Arrange
        var quote = new Quote { QuoteId = 7, Status = QuoteStatus.Expired };
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(7)).ReturnsAsync(quote);

        // Act
        Func<Task> act = async () => await _quoteService.UpdateQuoteAsync(7, new UpdateQuoteDto());

        // Assert
        act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*An expired, cancelled, or converted quote cannot be modified*");
    }

    [Test]
    public async Task CreateQuoteAsync_ByCustomerIdAndPetId_PopulatesQuoteWithoutModifyingCustomerOrPet()
    {
        // Arrange
        var customer = new Customer
        {
            CustomerId = 1,
            FirstName = "Jane",
            LastName = "Doe",
            Email = "jane.doe@example.com",
            Phone = "555-9876",
            ZipCode = "90210",
            CommunicationPreference = "Email",
            IsActive = true
        };
        var pet = new Pet
        {
            PetId = 10,
            CustomerId = 1,
            PetName = "Bella",
            Species = "Dog",
            Breed = "Poodle",
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-4),
            Gender = "Female",
            IsActive = true
        };
        var dto = new CreateQuoteDto
        {
            CustomerId = 1,
            PetId = 10,
            AnnualLimit = 10000,
            Deductible = 500,
            ReimbursementPct = 90,
            Wellness = true,
            PaymentFrequency = "Annual"
        };

        _mockCustomerRepo.Setup(r => r.GetCustomerByIdAsync(1)).ReturnsAsync(customer);
        _mockPetRepo.Setup(r => r.GetPetByIdAsync(10)).ReturnsAsync(pet);
        _mockQuoteRepo.Setup(r => r.HasDuplicateActiveQuoteAsync(1, 10, 10000, 500, 90, true)).ReturnsAsync(false);
        _mockCalculator.Setup(c => c.CalculatePremium(4, pet, 10000, 500, 90, true, false)).Returns((50, 0, 15, 0, 65));

        // Act
        await _quoteService.CreateQuoteAsync(dto);

        // Assert: Customer & Pet are read-only (never added or saved)
        _mockCustomerRepo.Verify(r => r.AddCustomerAsync(It.IsAny<Customer>()), Times.Never);
        _mockCustomerRepo.Verify(r => r.SaveCustomerChangesAsync(), Times.Never);
        _mockPetRepo.Verify(r => r.AddPetAsync(It.IsAny<Pet>()), Times.Never);
        _mockPetRepo.Verify(r => r.SavePetChangesAsync(), Times.Never);

        _mockQuoteRepo.Verify(r => r.AddQuoteAsync(It.Is<Quote>(q =>
            q.CustomerId == 1 &&
            q.PetId == 10 &&
            q.CustomerName == "Jane Doe" &&
            q.CustomerEmail == "jane.doe@example.com" &&
            q.CustomerPhone == "555-9876" &&
            q.PetName == "Bella" &&
            q.PetType == "Dog" &&
            q.Breed == "Poodle" &&
            q.Age == 4 &&
            q.FinalPremium == 65 &&
            q.AnnualPremium == 780 &&
            q.PaymentFrequency == "Annual" &&
            q.CoverageType == "Comprehensive + Wellness" &&
            q.AnnualLimit == 10000 &&
            q.Deductible == 500 &&
            q.ReimbursementPct == 90)), Times.Once);
    }

    [Test]
    public void CreateQuoteAsync_CustomerNotFound_ThrowsBusinessRuleException()
    {
        var dto = new CreateQuoteDto { CustomerId = 999, PetId = 1 };
        _mockCustomerRepo.Setup(r => r.GetCustomerByIdAsync(999)).ReturnsAsync((Customer?)null);

        Func<Task> act = async () => await _quoteService.CreateQuoteAsync(dto);

        act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*Customer not found*");
    }

    [Test]
    public void CreateQuoteAsync_PetNotFoundForCustomer_ThrowsBusinessRuleException()
    {
        var customer = new Customer { CustomerId = 1, Email = "c@example.com", IsActive = true };
        var dto = new CreateQuoteDto { CustomerId = 1, PetId = 99 };
        _mockCustomerRepo.Setup(r => r.GetCustomerByIdAsync(1)).ReturnsAsync(customer);
        _mockPetRepo.Setup(r => r.GetPetByIdAsync(99)).ReturnsAsync((Pet?)null);

        Func<Task> act = async () => await _quoteService.CreateQuoteAsync(dto);

        act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*Pet not found*");
    }

    [Test]
    public async Task UpdateQuoteAsync_ActiveQuote_UpdatesCoverageAndDenormalizedQuoteWithoutModifyingCustomerOrPet()
    {
        // Arrange
        var customer = new Customer
        {
            CustomerId = 1,
            FirstName = "Jane",
            LastName = "Doe",
            Email = "jane@example.com",
            Phone = "111-1111",
            ZipCode = "00000",
            AddressLine1 = "Old St",
            City = "OldCity",
            State = "OS"
        };
        var pet = new Pet
        {
            PetId = 2,
            CustomerId = 1,
            PetName = "Rex",
            Species = "Dog",
            Breed = "Beagle",
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-5)
        };
        var coverage = new QuoteCoverage
        {
            QuoteCoverageId = 3,
            QuoteId = 10,
            AnnualLimit = 5000,
            Deductible = 250,
            ReimbursementPct = 80,
            Wellness = false
        };
        var quote = new Quote
        {
            QuoteId = 10,
            CustomerId = 1,
            PetId = 2,
            Status = QuoteStatus.Active,
            Customer = customer,
            Pet = pet,
            QuoteCoverage = coverage
        };

        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(10)).ReturnsAsync(quote);
        _mockCalculator.Setup(c => c.CalculatePremium(5, pet, 15000, 100, 90, true, false)).Returns((50, 0, 15, 0, 65));

        var dto = new UpdateQuoteDto
        {
            FirstName = "AttemptedChange",
            PetName = "AttemptedPetChange",
            AnnualLimit = 15000,
            Deductible = 100,
            ReimbursementPct = 90,
            Wellness = true,
            PaymentFrequency = "Monthly"
        };

        // Act
        bool updated = await _quoteService.UpdateQuoteAsync(10, dto);

        // Assert: Customer & Pet remain untouched; Quote & QuoteCoverage are updated
        updated.Should().BeTrue();
        customer.FirstName.Should().Be("Jane");
        customer.AddressLine1.Should().Be("Old St");
        pet.PetName.Should().Be("Rex");

        quote.CustomerName.Should().Be("Jane Doe");
        quote.PetName.Should().Be("Rex");
        quote.AnnualPremium.Should().Be(780);
        quote.PaymentFrequency.Should().Be("Monthly");
        quote.CoverageType.Should().Be("Comprehensive + Wellness");
        quote.AnnualLimit.Should().Be(15000);
        quote.Deductible.Should().Be(100);
        quote.ReimbursementPct.Should().Be(90);

        _mockQuoteRepo.Verify(r => r.SaveQuoteChangesAsync(), Times.Once);
    }

    [Test]
    public void CreateQuoteAsync_PetAgeExceedsMaxEligible_ThrowsBusinessRuleException()
    {
        var dto = new CreateQuoteDto
        {
            Email = "senior@example.com",
            PetName = "Oldie",
            DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-16)
        };
        var customer = new Customer { CustomerId = 1, Email = dto.Email, IsActive = true };
        var pet = new Pet { PetId = 10, CustomerId = 1, PetName = dto.PetName, DateOfBirth = dto.DateOfBirth, IsActive = true };

        _mockCustomerRepo.Setup(r => r.GetCustomerByEmailAsync(dto.Email)).ReturnsAsync(customer);
        _mockPetRepo.Setup(r => r.GetPetByCustomerAndNameAsync(1, dto.PetName)).ReturnsAsync(pet);

        Func<Task> act = async () => await _quoteService.CreateQuoteAsync(dto);

        act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*Pet is not eligible*");
    }

    [Test]
    public async Task GetQuoteByIdAsync_ExistingQuote_MapsAddressAndDenormalizedFields()
    {
        var quote = new Quote
        {
            QuoteId = 20,
            QuoteNumber = "QT-20",
            Status = QuoteStatus.Active,
            FinalPremium = 60m,
            AnnualPremium = 720m,
            PaymentFrequency = "Annual",
            CoverageType = "Comprehensive + Wellness",
            Customer = new Customer
            {
                FirstName = "Sam",
                LastName = "Lee",
                Email = "sam@example.com",
                Phone = "555-3333",
                ZipCode = "30301",
                CommunicationPreference = "Email",
                AddressLine1 = "10 Peachtree St",
                City = "Atlanta",
                State = "GA"
            },
            Pet = new Pet
            {
                PetName = "Coco",
                Species = "Dog",
                Breed = "Boxer",
                DateOfBirth = new DateOnly(2022, 1, 1),
                Gender = "Female",
                Weight = 42m,
                VaccinationStatus = "UpToDate",
                MicrochipNumber = "MC-888",
                Color = "Fawn"
            },
            QuoteCoverage = new QuoteCoverage
            {
                AnnualLimit = 10000,
                Deductible = 500,
                ReimbursementPct = 80,
                Wellness = true
            }
        };
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(20)).ReturnsAsync(quote);

        var result = await _quoteService.GetQuoteByIdAsync(20);

        result.Should().NotBeNull();
        result!.AddressLine1.Should().Be("10 Peachtree St");
        result.City.Should().Be("Atlanta");
        result.State.Should().Be("GA");
        result.CommunicationPreference.Should().Be("Email");
        result.AnnualPremium.Should().Be(720m);
        result.PaymentFrequency.Should().Be("Annual");
        result.CoverageType.Should().Be("Comprehensive + Wellness");
    }

    [Test]
    public async Task GetQuoteByIdAsync_MissingQuote_ReturnsNull()
    {
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(999)).ReturnsAsync((Quote?)null);

        var result = await _quoteService.GetQuoteByIdAsync(999);

        result.Should().BeNull();
    }

    [Test]
    public async Task UpdateQuoteAsync_MissingQuote_ReturnsFalse()
    {
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(999)).ReturnsAsync((Quote?)null);

        bool result = await _quoteService.UpdateQuoteAsync(999, new UpdateQuoteDto());

        result.Should().BeFalse();
    }

    [TestCase(QuoteStatus.Cancelled)]
    [TestCase(QuoteStatus.Converted)]
    public void UpdateQuoteAsync_CancelledOrConvertedQuote_ThrowsBusinessRuleException(QuoteStatus status)
    {
        var quote = new Quote { QuoteId = 8, Status = status };
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(8)).ReturnsAsync(quote);

        Func<Task> act = async () => await _quoteService.UpdateQuoteAsync(8, new UpdateQuoteDto());

        act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*An expired, cancelled, or converted quote cannot be modified*");
    }

    [Test]
    public async Task RecalculateQuoteAsync_ActiveQuote_UpdatesFinalAndAnnualPremium()
    {
        var quote = new Quote
        {
            QuoteId = 12,
            Status = QuoteStatus.Active,
            DiscountAmount = 0m,
            Pet = new Pet { DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-3) },
            QuoteCoverage = new QuoteCoverage { Wellness = true }
        };
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(12)).ReturnsAsync(quote);
        _mockCalculator.Setup(c => c.CalculatePremium(3, quote.Pet!, 0, 0, 0, true, true)).Returns((50, 0, 15, 10, 55));

        bool result = await _quoteService.RecalculateQuoteAsync(12, applyDiscount: true);

        result.Should().BeTrue();
        quote.FinalPremium.Should().Be(55m);
        quote.AnnualPremium.Should().Be(660m);
        _mockQuoteRepo.Verify(r => r.SaveQuoteChangesAsync(), Times.Once);
    }

    [Test]
    public async Task CancelQuoteAsync_ExistingQuote_SetsStatusCancelled()
    {
        var quote = new Quote { QuoteId = 15, Status = QuoteStatus.Active };
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(15)).ReturnsAsync(quote);

        bool result = await _quoteService.CancelQuoteAsync(15);

        result.Should().BeTrue();
        quote.Status.Should().Be(QuoteStatus.Cancelled);
        _mockQuoteRepo.Verify(r => r.SaveQuoteChangesAsync(), Times.Once);
    }

    [Test]
    public async Task UpdateQuoteAsync_WellnessToggledOffWithoutCoverageType_UpdatesCoverageTypeToAccidentAndIllness()
    {
        var quote = new Quote
        {
            QuoteId = 16,
            Status = QuoteStatus.Active,
            CoverageType = "Comprehensive + Wellness",
            Pet = new Pet { DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddYears(-2) },
            QuoteCoverage = new QuoteCoverage { AnnualLimit = 5000, Deductible = 250, ReimbursementPct = 80, Wellness = true }
        };
        _mockQuoteRepo.Setup(r => r.GetQuoteByIdAsync(16)).ReturnsAsync(quote);
        _mockCalculator.Setup(c => c.CalculatePremium(2, quote.Pet!, 5000, 250, 80, false, false)).Returns((50, 0, 0, 0, 50));

        bool result = await _quoteService.UpdateQuoteAsync(16, new UpdateQuoteDto { Wellness = false });

        result.Should().BeTrue();
        quote.CoverageType.Should().Be("Accident & Illness");
    }
}
