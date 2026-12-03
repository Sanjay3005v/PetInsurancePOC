using System;
using PetInsurance.Models;

namespace PetInsurance.Services.Interfaces;

public interface IPremiumCalculatorService
{
    (
        decimal BasePremium,
        decimal AgeAdjustment,
        decimal WellnessAmount,
        decimal DiscountAmount,
        decimal FinalPremium
    ) CalculatePremium(
        int petAge,
        bool wellnessSelected,
        bool applyDiscount);

    (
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
        bool applyDiscount);
}
