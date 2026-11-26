using System;

namespace PetInsurance.DTOs;

public class CreateQuoteDto
{
    public int? CustomerId { get; set; }
    public int? PetId { get; set; }

    public string FirstName {get; set;} = string.Empty;
    public string LastName {get; set;} = string.Empty;
    public string Email {get; set;} = string.Empty;
    public string Phone {get; set;} = string.Empty;
    public string ZipCode {get; set;} = string.Empty;
    public string AddressLine1 {get; set;} = string.Empty;
    public string City {get; set;} = string.Empty;
    public string State {get; set;} = string.Empty;
    public string CommunicationPreference { get; set; } = string.Empty;

    public string PetName {get; set;} = string.Empty;
    public string Species {get; set;} = string.Empty;
    public string Breed {get; set;} = string.Empty;
    public DateOnly DateOfBirth {get; set;} 
    public string Gender {get; set;} = string.Empty;
    public bool HasPreExistingCondition {get; set;}

    public decimal AnnualLimit {get; set;}
    public decimal Deductible {get; set;}
    public decimal ReimbursementPct {get; set;}
    public bool Wellness {get; set;}
    public string PaymentFrequency { get; set; } = "Monthly";
    public string CoverageType { get; set; } = string.Empty;

}
