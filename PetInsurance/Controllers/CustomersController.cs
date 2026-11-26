using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetInsurance.DTOs;
using PetInsurance.Repositories.Interfaces;

namespace PetInsurance.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public class CustomersController : ControllerBase
{
    private readonly ICustomerRepository _customerRepository;

    public CustomersController(ICustomerRepository customerRepository)
    {
        _customerRepository = customerRepository;
    }

    [HttpGet("search")]
    public async Task<IActionResult> SearchCustomers([FromQuery] string? query, [FromQuery] int limit = 20)
    {
        var customers = await _customerRepository.SearchActiveCustomersAsync(query, limit);
        var today = DateOnly.FromDateTime(DateTime.Today);

        var result = customers.Select(c =>
        {
            var primaryAddress = c.Addresses.FirstOrDefault();
            return new CustomerSearchDto
            {
                CustomerId = c.CustomerId,
                FirstName = c.FirstName,
                LastName = c.LastName,
                FullName = $"{c.FirstName} {c.LastName}".Trim(),
                Email = c.Email,
                Phone = c.Phone,
                ZipCode = c.ZipCode,
                CommunicationPreference = c.CommunicationPreference,
                AddressLine1 = primaryAddress?.Line1 ?? string.Empty,
                City = primaryAddress?.City ?? string.Empty,
                State = primaryAddress?.State ?? string.Empty,
                Pets = c.Pets.Where(p => p.IsActive).Select(p =>
                {
                    int age = today.Year - p.DateOfBirth.Year;
                    if (p.DateOfBirth > today.AddYears(-age)) age--;
                    return new CustomerPetSummaryDto
                    {
                        PetId = p.PetId,
                        PetName = p.PetName,
                        Species = p.Species,
                        Breed = p.Breed,
                        DateOfBirth = p.DateOfBirth,
                        Age = Math.Max(0, age),
                        Gender = p.Gender,
                        HasPreExistingCondition = p.HasPreExistingCondition
                    };
                }).ToList()
            };
        }).ToList();

        return Ok(result);
    }
}
