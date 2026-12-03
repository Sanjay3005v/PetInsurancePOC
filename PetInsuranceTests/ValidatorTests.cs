using FluentAssertions;
using NUnit.Framework;
using PetInsurance.DTOs;
using PetInsurance.Validators;

namespace PetInsuranceTests;

[TestFixture]
public class ValidatorTests
{
    private CreateQuoteDtoValidator _validator = null!;

    [SetUp]
    public void Setup()
    {
        _validator = new CreateQuoteDtoValidator();
    }

    [Test]
    public void CreateQuoteDtoValidator_ValidDto_PassesValidation()
    {
        var dto = new CreateQuoteDto
        {
            Email = "john@example.com",
            PetName = "Buddy"
        };

        var result = _validator.Validate(dto);

        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void CreateQuoteDtoValidator_MissingEmailAndPetName_FailsValidation()
    {
        var dto = new CreateQuoteDto
        {
            Email = "",
            PetName = ""
        };

        var result = _validator.Validate(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateQuoteDto.Email));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateQuoteDto.PetName));
    }

    [TestCase("Monthly")]
    [TestCase("Annual")]
    [TestCase("monthly")]
    [TestCase("ANNUAL")]
    [TestCase("")]
    public void CreateQuoteDtoValidator_ValidPaymentFrequencies_PassesValidation(string frequency)
    {
        var dto = new CreateQuoteDto
        {
            Email = "john@example.com",
            PetName = "Buddy",
            PaymentFrequency = frequency
        };

        var result = _validator.Validate(dto);

        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void CreateQuoteDtoValidator_InvalidPaymentFrequency_FailsValidation()
    {
        var dto = new CreateQuoteDto
        {
            Email = "john@example.com",
            PetName = "Buddy",
            PaymentFrequency = "Weekly"
        };

        var result = _validator.Validate(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateQuoteDto.PaymentFrequency));
    }

    [Test]
    public void CreateQuoteDtoValidator_InvalidEmailFormat_FailsValidation()
    {
        var dto = new CreateQuoteDto
        {
            Email = "not-an-email",
            PetName = "Buddy"
        };

        var result = _validator.Validate(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateQuoteDto.Email));
    }

    [Test]
    public void CreateQuoteDtoValidator_WithCustomerIdAndPetId_PassesValidationWithoutEmailOrPetName()
    {
        var dto = new CreateQuoteDto
        {
            CustomerId = 1,
            PetId = 10,
            PaymentFrequency = "Monthly"
        };

        var result = _validator.Validate(dto);

        result.IsValid.Should().BeTrue();
    }

    [TestCase("Comprehensive + Wellness")]
    [TestCase("Wellness")]
    [TestCase("Illness Only")]
    [TestCase("Comprehensive")]
    [TestCase("")]
    public void CreateQuoteDtoValidator_ValidCoverageTypes_PassesValidation(string coverageType)
    {
        var dto = new CreateQuoteDto
        {
            CustomerId = 1,
            PetId = 10,
            CoverageType = coverageType
        };

        var result = _validator.Validate(dto);

        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void CreateQuoteDtoValidator_InvalidCoverageType_FailsValidation()
    {
        var dto = new CreateQuoteDto
        {
            CustomerId = 1,
            PetId = 10,
            CoverageType = "Dental Only"
        };

        var result = _validator.Validate(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateQuoteDto.CoverageType));
    }
}
