using System;
using Microsoft.Extensions.Options;
using PetInsurance.Models;
using PetInsurance.Services.Interfaces;
using PetInsurance.Settings;

namespace PetInsurance.Services;

public class PremiumCalculatorService : IPremiumCalculatorService
{
    private readonly PremiumSettings _settings;
 
    public PremiumCalculatorService(IOptions<PremiumSettings> settings)
    {
        _settings = settings.Value;
    }
     
    public (
        decimal BasePremium,
        decimal AgeAdjustment,
        decimal WellnessAmount,
        decimal DiscountAmount,
        decimal FinalPremium
    ) CalculatePremium(
        int petAge,
        bool wellnessSelected,
        bool applyDiscount)
    {
        return CalculatePremium(
            petAge,
            new Pet(),
            0m,
            0m,
            0m,
            wellnessSelected,
            applyDiscount);
    }

    public (
        decimal BasePremium,
        decimal AgeAdjustment,
        decimal WellnessAmount,
        decimal DiscountAmount,
        decimal FinalPremium
    ) CalculatePremium(
        int petAge,
        Pet pet,
        decimal annualLimit,
        decimal deductible,
        decimal reimbursementPct,
        bool wellnessSelected,
        bool applyDiscount)
    {
        decimal speciesFactor = pet.Species.Trim().Equals("Cat", StringComparison.OrdinalIgnoreCase)
            ? 0.90m
            : 1.00m;

        decimal limitFactor = annualLimit switch
        {
            <= 0 => 1.00m,
            <= 5000 => 0.90m,
            <= 10000 => 1.00m,
            _ => 1.15m
        };

        decimal deductibleFactor = deductible switch
        {
            <= 0 => 1.00m,
            <= 100 => 1.10m,
            <= 250 => 1.00m,
            _ => 0.90m
        };

        decimal normalizedReimb = reimbursementPct > 0 && reimbursementPct <= 1m
            ? reimbursementPct * 100m
            : reimbursementPct;

        decimal reimbursementFactor = normalizedReimb switch
        {
            <= 0 => 1.00m,
            <= 70 => 0.90m,
            < 90 => 1.00m,
            _ => 1.10m
        };

        decimal basePremium = Math.Round(
            _settings.BasePremium * speciesFactor * limitFactor * deductibleFactor * reimbursementFactor,
            2);

        decimal riskAdjustment = 0m;
        if (petAge >= _settings.SeniorPetAge)
        {
            riskAdjustment += _settings.SeniorPetAdjustment;
        }
        if (pet.Weight > 50m)
        {
            riskAdjustment += 20m;
        }
        else if (pet.Weight > 25m)
        {
            riskAdjustment += 10m;
        }
        if (pet.HasPreExistingCondition)
        {
            riskAdjustment += 20m;
        }

        string vacStatus = pet.VaccinationStatus.Trim();
        bool isVaccinated = vacStatus.Equals("UpToDate", StringComparison.OrdinalIgnoreCase) ||
                            vacStatus.Equals("Up To Date", StringComparison.OrdinalIgnoreCase) ||
                            vacStatus.Equals("Vaccinated", StringComparison.OrdinalIgnoreCase);
        bool isOverdue = vacStatus.Equals("Overdue", StringComparison.OrdinalIgnoreCase) ||
                         vacStatus.Equals("NotVaccinated", StringComparison.OrdinalIgnoreCase) ||
                         vacStatus.Equals("Not Vaccinated", StringComparison.OrdinalIgnoreCase);

        if (isOverdue)
        {
            riskAdjustment += 15m;
        }

        decimal wellnessAmount = wellnessSelected ? _settings.WellnessAmount : 0m;

        decimal discountAmount = 0m;
        if (applyDiscount)
        {
            discountAmount += _settings.DiscountAmount > 0 ? _settings.DiscountAmount : 10m;
        }
        if (isVaccinated)
        {
            discountAmount += 5m;
        }
        if (!string.IsNullOrWhiteSpace(pet.MicrochipNumber))
        {
            discountAmount += 5m;
        }

        decimal finalPremium = Math.Max(0m, Math.Round(basePremium + riskAdjustment + wellnessAmount - discountAmount, 2));

        return (
            basePremium,
            riskAdjustment,
            wellnessAmount,
            discountAmount,
            finalPremium);
    }
}
