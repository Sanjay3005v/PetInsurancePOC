using FluentAssertions;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using PetInsurance.Models;
using PetInsurance.Services;
using PetInsurance.Settings;

namespace PetInsuranceTests;

[TestFixture]
public class PremiumCalculatorServiceTests
{
    private PremiumCalculatorService _calculator = null!;

    [SetUp]
    public void Setup()
    {
        var settings = Options.Create(new PremiumSettings
        {
            BasePremium = 50.00m,
            SeniorPetAge = 7,
            SeniorPetAdjustment = 20.00m,
            WellnessAmount = 15.00m,
            DiscountAmount = 10.00m,
            MaxEligibleAge = 15
        });

        _calculator = new PremiumCalculatorService(settings);
    }

    [Test]
    public void CalculatePremium_StandardPet_ReturnsBasePremium()
    {
        // Arrange & Act
        var result = _calculator.CalculatePremium(petAge: 3, wellnessSelected: false, applyDiscount: false);

        // Assert
        result.BasePremium.Should().Be(50.00m);
        result.AgeAdjustment.Should().Be(0.00m);
        result.WellnessAmount.Should().Be(0.00m);
        result.DiscountAmount.Should().Be(0.00m);
        result.FinalPremium.Should().Be(50.00m);
    }

    [Test]
    public void CalculatePremium_SeniorPetWithWellnessAndDiscount_AppliesAllAdjustments()
    {
        // Arrange & Act
        var result = _calculator.CalculatePremium(petAge: 8, wellnessSelected: true, applyDiscount: true);

        // Assert: 50 (base) + 20 (senior) + 15 (wellness) - 10 (discount) = 75
        result.BasePremium.Should().Be(50.00m);
        result.AgeAdjustment.Should().Be(20.00m);
        result.WellnessAmount.Should().Be(15.00m);
        result.DiscountAmount.Should().Be(10.00m);
        result.FinalPremium.Should().Be(75.00m);
    }

    [Test]
    public void CalculatePremium_HighDiscount_FinalPremiumCannotBeNegative()
    {
        // Arrange
        var settingsHighDiscount = Options.Create(new PremiumSettings
        {
            BasePremium = 50.00m,
            SeniorPetAge = 7,
            SeniorPetAdjustment = 0.00m,
            WellnessAmount = 0.00m,
            DiscountAmount = 100.00m,
            MaxEligibleAge = 15
        });
        var calculator = new PremiumCalculatorService(settingsHighDiscount);

        // Act
        var result = calculator.CalculatePremium(petAge: 2, wellnessSelected: false, applyDiscount: true);

        // Assert: 50 - 100 = -50, max(0, -50) = 0
        result.FinalPremium.Should().Be(0.00m);
    }

    [Test]
    public void CalculatePremium_WithWeightPreExistingOverdueVaccinationAndHighCoverage_AppliesRiskAndScaling()
    {
        var pet = new Pet
        {
            Species = "Dog",
            Weight = 60m,
            HasPreExistingCondition = true,
            VaccinationStatus = "Overdue",
            MicrochipNumber = ""
        };

        // Base: 50 * 1.0 (Dog) * 1.15 (15000 limit) * 1.10 (100 deductible) * 1.10 (90% reimb) = 69.575 -> 69.58
        // Risk: +20 (senior) + 20 (>50 lbs) + 20 (pre-existing) + 15 (overdue) = 75
        // Wellness: +15, Discount: 0
        // Final: 69.58 + 75 + 15 = 159.58
        var result = _calculator.CalculatePremium(
            petAge: 8,
            pet: pet,
            annualLimit: 15000m,
            deductible: 100m,
            reimbursementPct: 90m,
            wellnessSelected: true,
            applyDiscount: false);

        result.BasePremium.Should().Be(69.58m);
        result.AgeAdjustment.Should().Be(75.00m);
        result.WellnessAmount.Should().Be(15.00m);
        result.DiscountAmount.Should().Be(0.00m);
        result.FinalPremium.Should().Be(159.58m);
    }

    [Test]
    public void CalculatePremium_CatWithUpToDateVaccinationAndMicrochip_AppliesDiscounts()
    {
        var pet = new Pet
        {
            Species = "Cat",
            Weight = 12m,
            HasPreExistingCondition = false,
            VaccinationStatus = "UpToDate",
            MicrochipNumber = "CHIP-999"
        };

        // Base: 50 * 0.90 (Cat) * 0.90 (5000 limit) * 0.90 (500 deductible) * 0.90 (70% reimb) = 32.805 -> 32.80
        // Risk: 0, Wellness: 0
        // Discount: 10 (promo) + 5 (vaccinated) + 5 (microchip) = 20
        // Final: 32.80 - 20 = 12.80
        var result = _calculator.CalculatePremium(
            petAge: 3,
            pet: pet,
            annualLimit: 5000m,
            deductible: 500m,
            reimbursementPct: 70m,
            wellnessSelected: false,
            applyDiscount: true);

        result.BasePremium.Should().Be(32.80m);
        result.AgeAdjustment.Should().Be(0.00m);
        result.DiscountAmount.Should().Be(20.00m);
        result.FinalPremium.Should().Be(12.80m);
    }
}
