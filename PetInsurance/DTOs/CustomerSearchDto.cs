using System;

namespace PetInsurance.DTOs;

public class CustomerSearchDto
{
    public int CustomerId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string ZipCode { get; set; } = string.Empty;
    public string CommunicationPreference { get; set; } = string.Empty;
    public string AddressLine1 { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public List<CustomerPetSummaryDto> Pets { get; set; } = [];
}

public class CustomerPetSummaryDto
{
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public int Age { get; set; }
    public string Gender { get; set; } = string.Empty;
    public bool HasPreExistingCondition { get; set; }
    public decimal Weight { get; set; }
    public string VaccinationStatus { get; set; } = "Unknown";
    public string MicrochipNumber { get; set; } = string.Empty;
    public string Color { get; set; } = "Unknown";
}
