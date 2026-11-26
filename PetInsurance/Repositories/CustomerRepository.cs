using System;
using Microsoft.EntityFrameworkCore;
using PetInsurance.Data;
using PetInsurance.Models;
using PetInsurance.Repositories.Interfaces;

namespace PetInsurance.Repositories;

public class CustomerRepository : ICustomerRepository
{
    private readonly AppDbContext _context;
 
    public CustomerRepository(AppDbContext context)
    {
        _context = context;
    }
     
    public async Task<Customer?> GetCustomerByIdAsync(int customerId)
    {
        return await _context.Customers
            .Include(c => c.Addresses)
            .FirstOrDefaultAsync(c => c.CustomerId == customerId);
    }
     
    public async Task<Customer?> GetCustomerByEmailAsync(string email)
    {
        return await _context.Customers
            .Include(c => c.Addresses)
            .FirstOrDefaultAsync(c => c.Email == email);
    }

    public async Task<List<Customer>> SearchActiveCustomersAsync(string? query, int limit = 20)
    {
        int safeLimit = limit is > 0 and <= 50 ? limit : 20;

        var customersQuery = _context.Customers
            .Include(c => c.Addresses)
            .Include(c => c.Pets.Where(p => p.IsActive))
            .Where(c => c.IsActive);

        if (!string.IsNullOrWhiteSpace(query))
        {
            string qLower = query.Trim().ToLower();
            customersQuery = customersQuery.Where(c =>
                c.FirstName.ToLower().Contains(qLower) ||
                c.LastName.ToLower().Contains(qLower) ||
                (c.FirstName + " " + c.LastName).ToLower().Contains(qLower) ||
                c.Email.ToLower().Contains(qLower) ||
                c.Phone.ToLower().Contains(qLower));
        }

        return await customersQuery
            .OrderBy(c => c.FirstName)
            .ThenBy(c => c.LastName)
            .Take(safeLimit)
            .ToListAsync();
    }
     
    public async Task AddCustomerAsync(Customer customer)
    {
        await _context.Customers.AddAsync(customer);
    }
     
    public async Task SaveCustomerChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
