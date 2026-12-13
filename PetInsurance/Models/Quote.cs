using System;

namespace PetInsurance.Models;

public class Quote
{
    public int QuoteId {get; set;}
    public string QuoteNumber {get; set;} = string.Empty;
    public int CustomerId {get; set;}
    public int PetId {get; set;}
    public DateTime CreatedDate {get; set;}
    public DateTime ExpiryDate {get; set;}
    public QuoteStatus Status {get; set;}
    public decimal BasePremium {get; set;}
    public decimal AgeAdjustment {get; set;}
    public decimal WellnessAmount {get; set;}
    public decimal DiscountAmount {get; set;}
    public decimal FinalPremium {get; set;}

    // Denormalized fields synced across shared DB applications
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string PetName { get; set; } = string.Empty;
    public string PetType { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public int Age { get; set; }
    public decimal AnnualPremium { get; set; }
    public string PaymentFrequency { get; set; } = string.Empty;
    public string CoverageType { get; set; } = string.Empty;
    public decimal AnnualLimit { get; set; }
    public decimal Deductible { get; set; }
    public decimal ReimbursementPct { get; set; }

    public Customer? Customer {get; set;}
    public Pet? Pet {get; set;}
    public QuoteCoverage? QuoteCoverage {get; set;}
}
