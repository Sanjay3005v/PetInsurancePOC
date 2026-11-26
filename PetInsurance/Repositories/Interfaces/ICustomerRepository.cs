using System;
using PetInsurance.Models;

namespace PetInsurance.Repositories.Interfaces;

public interface ICustomerRepository
{
    Task<Customer?> GetCustomerByIdAsync(int customerId);
    Task<Customer?> GetCustomerByEmailAsync(string email);
    Task<List<Customer>> SearchActiveCustomersAsync(string? query, int limit = 20);
    Task AddCustomerAsync(Customer customer);
    Task SaveCustomerChangesAsync();
}
