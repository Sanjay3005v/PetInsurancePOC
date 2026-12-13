using System;
using Microsoft.Extensions.Options;
using PetInsurance.DTOs;
using PetInsurance.Exceptions;
using PetInsurance.Models;
using PetInsurance.Repositories.Interfaces;
using PetInsurance.Services.Interfaces;
using PetInsurance.Settings;

namespace PetInsurance.Services;

public class QuoteService : IQuoteService
{
    private readonly ICustomerRepository _customerRepository;
 
    private readonly IPetRepository _petRepository;
     
    private readonly IQuoteRepository _quoteRepository;
     
    private readonly IQuoteCoverageRepository _quoteCoverageRepository;
     
    private readonly IPremiumCalculatorService _premiumCalculatorService;
     
    private readonly PremiumSettings _settings;
     
    private readonly ILogger<QuoteService> _logger;
 
    public QuoteService(
        ICustomerRepository customerRepository,
        IPetRepository petRepository,
        IQuoteRepository quoteRepository,
        IQuoteCoverageRepository quoteCoverageRepository,
        IPremiumCalculatorService premiumCalculatorService,
        IOptions<PremiumSettings> settings,
        ILogger<QuoteService> logger)
        {
            _customerRepository = customerRepository;
            _petRepository = petRepository;
            _quoteRepository = quoteRepository;
            _quoteCoverageRepository = quoteCoverageRepository;
            _premiumCalculatorService = premiumCalculatorService;
            _settings = settings.Value;
            _logger = logger;
        }
         
    public async Task<int> CreateQuoteAsync(CreateQuoteDto dto)
    {
        Customer? customer;
        if (dto.CustomerId.HasValue && dto.CustomerId.Value > 0)
        {
            customer = await _customerRepository.GetCustomerByIdAsync(dto.CustomerId.Value);
        }
        else if (!string.IsNullOrWhiteSpace(dto.Email))
        {
            customer = await _customerRepository.GetCustomerByEmailAsync(dto.Email);
        }
        else
        {
            throw new BusinessRuleException("CustomerId or Customer email is required.");
        }

        if (customer is null || !customer.IsActive)
        {
            throw new BusinessRuleException("Customer not found. Please select an existing active customer.");
        }

        Pet? pet;
        if (dto.PetId.HasValue && dto.PetId.Value > 0)
        {
            pet = await _petRepository.GetPetByIdAsync(dto.PetId.Value);
        }
        else if (!string.IsNullOrWhiteSpace(dto.PetName))
        {
            pet = await _petRepository.GetPetByCustomerAndNameAsync(customer.CustomerId, dto.PetName);
        }
        else
        {
            throw new BusinessRuleException("PetId or Pet name is required.");
        }

        if (pet is null || !pet.IsActive || pet.CustomerId != customer.CustomerId)
        {
            throw new BusinessRuleException("Pet not found for this customer. Please select an existing active pet.");
        }

        DateOnly dob = pet.DateOfBirth != default ? pet.DateOfBirth : dto.DateOfBirth;
        int petAge = dob != default ? DateTime.Today.Year - dob.Year : 0;

        if (petAge <= 0)
        {
            throw new BusinessRuleException("Pet age must be greater than zero.");
        }

        if (petAge > _settings.MaxEligibleAge)
        {
            throw new BusinessRuleException("Pet is not eligible.");
        }
         
        bool duplicate = await _quoteRepository 
            .HasDuplicateActiveQuoteAsync(
            customer.CustomerId,
            pet.PetId,
            dto.AnnualLimit,
            dto.Deductible,
            dto.ReimbursementPct,
            dto.Wellness);
         
        if (duplicate)
        {
            throw new BusinessRuleException("Duplicate active quote exists.");
        }
         
        var premium = _premiumCalculatorService.CalculatePremium(
            petAge,
            pet,
            dto.AnnualLimit,
            dto.Deductible,
            dto.ReimbursementPct,
            dto.Wellness,
            false);
         
        var quote = new Quote
        {
            QuoteNumber =$"QT-{Guid.NewGuid():N}"[..10],
             
            CustomerId = customer.CustomerId,
             
            PetId = pet.PetId,
             
            CreatedDate = DateTime.UtcNow,
             
            ExpiryDate = DateTime.UtcNow.AddDays(_settings.QuoteExpiryDays > 0 ? _settings.QuoteExpiryDays : 5),
             
            Status = QuoteStatus.Active,
             
            BasePremium = premium.BasePremium,
             
            AgeAdjustment = premium.AgeAdjustment,
             
            WellnessAmount = premium.WellnessAmount,
             
            DiscountAmount = premium.DiscountAmount,
             
            FinalPremium = premium.FinalPremium
        };

        SyncQuoteDenormalizedFields(
            quote,
            customer,
            pet,
            dto.AnnualLimit,
            dto.Deductible,
            dto.ReimbursementPct,
            dto.Wellness,
            dto.PaymentFrequency,
            dto.CoverageType,
            petAge);
         
        await _quoteRepository.AddQuoteAsync(quote);
        await _quoteRepository.SaveQuoteChangesAsync();
         
        var coverage = new QuoteCoverage
        {
            QuoteId = quote.QuoteId,
            AnnualLimit = dto.AnnualLimit,
            Deductible = dto.Deductible,
            ReimbursementPct = dto.ReimbursementPct,
            Wellness = dto.Wellness
        };
        
        await _quoteCoverageRepository.AddQuoteAsync(coverage);
        
        await _quoteCoverageRepository.SaveQuoteChangesAsync();
        
        _logger.LogInformation("Quote created {QuoteNumber}",quote.QuoteNumber);
        
        return quote.QuoteId;
    }
    
    public async Task<PagedResultDto<QuoteListDto>> GetQuotesAsync(SearchQuoteDto dto)
    {
        var (quotes, totalCount) = await _quoteRepository.SearchQuotesAsync(dto);

        var items = quotes.Select(q => new QuoteListDto
        {
            QuoteId = q.QuoteId,
            QuoteNumber = q.QuoteNumber,
            CustomerName = q.Customer != null ? $"{q.Customer.FirstName} {q.Customer.LastName}".Trim() : string.Empty,
            PetName = q.Pet?.PetName ?? string.Empty,
            Species = q.Pet?.Species ?? string.Empty,
            FinalPremium = q.FinalPremium,
            ExpiryDate = q.ExpiryDate,
            Status = q.Status.ToString()
        }).ToList();

        return new PagedResultDto<QuoteListDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = dto.PageNumber > 0 ? dto.PageNumber : 1,
            PageSize = dto.PageSize > 0 ? dto.PageSize : 10
        };
    }
     
    public async Task<QuoteDetailsDto?> GetQuoteByIdAsync(int quoteId)
    {
        var quote = await _quoteRepository.GetQuoteByIdAsync(quoteId);
         
        if (quote is null)
        {
            return null;
        }
         
        return new QuoteDetailsDto
        {
            QuoteId = quote.QuoteId,
            QuoteNumber = quote.QuoteNumber,
            CustomerName = $"{quote.Customer?.FirstName} {quote.Customer?.LastName}".Trim(),
            FirstName = quote.Customer?.FirstName ?? "",
            LastName = quote.Customer?.LastName ?? "",
            Phone = quote.Customer?.Phone ?? "",
            Email = quote.Customer?.Email ?? "",
            ZipCode = quote.Customer?.ZipCode ?? "",
            AddressLine1 = quote.Customer?.AddressLine1 ?? "",
            City = quote.Customer?.City ?? "",
            State = quote.Customer?.State ?? "",
            CommunicationPreference = quote.Customer?.CommunicationPreference ?? "",
            PetName = quote.Pet?.PetName ?? "",
            Species = quote.Pet?.Species ?? "",
            Breed = quote.Pet?.Breed ?? "",
            DateOfBirth = quote.Pet?.DateOfBirth,
            Gender = quote.Pet?.Gender ?? "" , 
            HasPreExistingCondition = quote.Pet?.HasPreExistingCondition ?? false,
            Weight = quote.Pet?.Weight ?? 0m,
            VaccinationStatus = quote.Pet?.VaccinationStatus ?? "Unknown",
            MicrochipNumber = quote.Pet?.MicrochipNumber ?? "",
            Color = quote.Pet?.Color ?? "Unknown",
            CreatedDate = quote.CreatedDate,
            ExpiryDate = quote.ExpiryDate,
            Status = quote.Status.ToString(),
            AnnualLimit = quote.QuoteCoverage?.AnnualLimit ?? quote.AnnualLimit,
            Deductible = quote.QuoteCoverage?.Deductible ?? quote.Deductible,
            ReimbursementPct = quote.QuoteCoverage?.ReimbursementPct ?? quote.ReimbursementPct,
            Wellness = quote.QuoteCoverage?.Wellness ?? true, 
            BasePremium = quote.BasePremium,
            AgeAdjustment = quote.AgeAdjustment,
            WellnessAmount = quote.WellnessAmount,
            DiscountAmount = quote.DiscountAmount,
            FinalPremium = quote.FinalPremium,
            AnnualPremium = quote.AnnualPremium > 0 ? quote.AnnualPremium : quote.FinalPremium * 12,
            PaymentFrequency = !string.IsNullOrWhiteSpace(quote.PaymentFrequency) ? quote.PaymentFrequency : "Monthly",
            CoverageType = !string.IsNullOrWhiteSpace(quote.CoverageType)
                ? quote.CoverageType
                : ResolveCoverageType(null, quote.QuoteCoverage?.Wellness ?? false)
        };
    }
     
    public async Task<bool> UpdateQuoteAsync(int quoteId, UpdateQuoteDto dto)
    {
        var quote = await _quoteRepository.GetQuoteByIdAsync(quoteId);

        if (quote is null)
        {
            return false;
        }

        if (quote.Status == QuoteStatus.Expired || quote.Status == QuoteStatus.Cancelled || quote.Status == QuoteStatus.Converted)
        {
            throw new BusinessRuleException("An expired, cancelled, or converted quote cannot be modified.");
        }

        // Customer, Address, and Pet records are owned by POC 4 (read-only in POC 1).
        if (quote.QuoteCoverage != null)
        {
            quote.QuoteCoverage.AnnualLimit = dto.AnnualLimit > 0 ? dto.AnnualLimit : quote.QuoteCoverage.AnnualLimit;
            quote.QuoteCoverage.Deductible = dto.Deductible > 0 ? dto.Deductible : quote.QuoteCoverage.Deductible;
            quote.QuoteCoverage.ReimbursementPct = dto.ReimbursementPct > 0 ? dto.ReimbursementPct : quote.QuoteCoverage.ReimbursementPct;
            quote.QuoteCoverage.Wellness = dto.Wellness;
        }

        int petAge = quote.Pet != null && quote.Pet.DateOfBirth != default
            ? CalculatePetAge(quote.Pet.DateOfBirth)
            : 1;

        decimal annualLimit = quote.QuoteCoverage?.AnnualLimit ?? (dto.AnnualLimit > 0 ? dto.AnnualLimit : quote.AnnualLimit);
        decimal deductible = quote.QuoteCoverage?.Deductible ?? (dto.Deductible > 0 ? dto.Deductible : quote.Deductible);
        decimal reimbursementPct = quote.QuoteCoverage?.ReimbursementPct ?? (dto.ReimbursementPct > 0 ? dto.ReimbursementPct : quote.ReimbursementPct);

        bool wellness = quote.QuoteCoverage?.Wellness ?? dto.Wellness;
        var premium = quote.Pet != null
            ? _premiumCalculatorService.CalculatePremium(petAge, quote.Pet, annualLimit, deductible, reimbursementPct, wellness, false)
            : _premiumCalculatorService.CalculatePremium(petAge, wellness, false);

        quote.BasePremium = premium.BasePremium;
        quote.AgeAdjustment = premium.AgeAdjustment;
        quote.WellnessAmount = premium.WellnessAmount;
        quote.DiscountAmount = premium.DiscountAmount;
        quote.FinalPremium = premium.FinalPremium;

        string? resolvedCoverageTypeInput = !string.IsNullOrWhiteSpace(dto.CoverageType)
            ? dto.CoverageType
            : (quote.CoverageType is "Comprehensive + Wellness" or "Accident & Illness" or "" ? null : quote.CoverageType);

        SyncQuoteDenormalizedFields(
            quote,
            quote.Customer,
            quote.Pet,
            annualLimit,
            deductible,
            reimbursementPct,
            wellness,
            !string.IsNullOrWhiteSpace(dto.PaymentFrequency) ? dto.PaymentFrequency : quote.PaymentFrequency,
            resolvedCoverageTypeInput,
            petAge);

        _quoteRepository.UpdateQuote(quote);
        await _quoteRepository.SaveQuoteChangesAsync();

        return true;
    }
     
    public async Task<bool> ConvertQuoteAsync(int quoteId)
    {
        var quote = await _quoteRepository.GetQuoteByIdAsync(quoteId);
         
        if (quote is null)
        {
            return false;
        }
         
        if (quote.Status == QuoteStatus.Expired || quote.Status == QuoteStatus.Cancelled || quote.Status == QuoteStatus.Converted)
        {
            throw new BusinessRuleException("Quote cannot be converted.");
        }
         
        quote.Status = QuoteStatus.Converted;
         
        _quoteRepository.UpdateQuote(quote);
         
        await _quoteRepository.SaveQuoteChangesAsync();
         
        return true;
    }
     
    public async Task<bool> CancelQuoteAsync(int quoteId)
    {
        var quote = await _quoteRepository.GetQuoteByIdAsync(quoteId);
         
        if (quote is null)
        {
            return false;
        }
         
        quote.Status = QuoteStatus.Cancelled;
         
        _quoteRepository.UpdateQuote(quote);
         
        await _quoteRepository.SaveQuoteChangesAsync();
         
        return true;
    }
     
    public async Task<bool> RecalculateQuoteAsync(int quoteId, bool applyDiscount)
    {
        var quote = await _quoteRepository.GetQuoteByIdAsync(quoteId);
        
        if (quote is null)
        {
            return false;
        }
        
        if (quote.Pet is null || quote.QuoteCoverage is null)
        {
            return false;
        }
    
        int petAge = DateTime.Today.Year - quote.Pet.DateOfBirth.Year;
        
        // Toggle discount if not specified, or use specified applyDiscount value
        bool effectiveDiscount = applyDiscount || quote.DiscountAmount == 0;
        
        var premium = _premiumCalculatorService.CalculatePremium(
            petAge,
            quote.Pet,
            quote.QuoteCoverage.AnnualLimit,
            quote.QuoteCoverage.Deductible,
            quote.QuoteCoverage.ReimbursementPct,
            quote.QuoteCoverage.Wellness,
            effectiveDiscount);
        
        quote.BasePremium = premium.BasePremium;
        quote.AgeAdjustment = premium.AgeAdjustment;
        quote.WellnessAmount = premium.WellnessAmount;
        quote.DiscountAmount = premium.DiscountAmount;
        quote.FinalPremium = premium.FinalPremium;
        quote.AnnualPremium = premium.FinalPremium * 12;
        
        _quoteRepository.UpdateQuote(quote);
        await _quoteRepository.SaveQuoteChangesAsync();
        
        return true;
    }

    public async Task<DashboardDto> GetDashboardMetricsAsync()
    {
        return await _quoteRepository.GetDashboardMetricsAsync();
    }

    private static int CalculatePetAge(DateOnly dateOfBirth)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        int age = today.Year - dateOfBirth.Year;
        if (dateOfBirth > today.AddYears(-age))
        {
            age--;
        }
        return Math.Max(0, age);
    }

    private static string NormalizePaymentFrequency(string? paymentFrequency)
    {
        if (!string.IsNullOrWhiteSpace(paymentFrequency) &&
            paymentFrequency.Trim().Equals("Annual", StringComparison.OrdinalIgnoreCase))
        {
            return "Annual";
        }
        return "Monthly";
    }

    private static string ResolveCoverageType(string? coverageType, bool wellness)
    {
        if (string.IsNullOrWhiteSpace(coverageType))
        {
            return wellness ? "Comprehensive + Wellness" : "Accident & Illness";
        }

        string trimmed = coverageType.Trim();
        if (trimmed.Equals("Comprehensive + Wellness", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Comprehensive+Wellness", StringComparison.OrdinalIgnoreCase))
        {
            return "Comprehensive + Wellness";
        }
        if (trimmed.Equals("Wellness", StringComparison.OrdinalIgnoreCase))
        {
            return "Wellness";
        }
        if (trimmed.Equals("Illness Only", StringComparison.OrdinalIgnoreCase))
        {
            return "Illness Only";
        }
        if (trimmed.Equals("Comprehensive", StringComparison.OrdinalIgnoreCase))
        {
            return "Comprehensive";
        }

        return trimmed;
    }

    private static void SyncQuoteDenormalizedFields(
        Quote quote,
        Customer? customer,
        Pet? pet,
        decimal annualLimit,
        decimal deductible,
        decimal reimbursementPct,
        bool wellness,
        string? paymentFrequency,
        string? coverageType,
        int petAge)
    {
        if (customer != null)
        {
            quote.CustomerName = $"{customer.FirstName} {customer.LastName}".Trim();
            quote.CustomerEmail = customer.Email;
            quote.CustomerPhone = customer.Phone;
        }

        if (pet != null)
        {
            quote.PetName = pet.PetName;
            quote.PetType = pet.Species;
            quote.Breed = pet.Breed;
        }

        quote.Age = petAge;
        quote.AnnualPremium = quote.FinalPremium * 12;
        quote.PaymentFrequency = NormalizePaymentFrequency(paymentFrequency);
        quote.CoverageType = ResolveCoverageType(coverageType, wellness);
        quote.AnnualLimit = annualLimit;
        quote.Deductible = deductible;
        quote.ReimbursementPct = reimbursementPct;
    }

    public async Task<BatchQuoteResultDto> CreateQuotesBatchAsync(IEnumerable<CreateQuoteDto> quotes)
    {
        var items = quotes?.ToList() ?? [];
        if (items.Count == 0)
        {
            throw new BusinessRuleException("At least one quote item is required for batch creation.");
        }

        var result = new BatchQuoteResultDto
        {
            Total = items.Count
        };

        for (int i = 0; i < items.Count; i++)
        {
            try
            {
                int quoteId = await CreateQuoteAsync(items[i]);
                result.CreatedQuoteIds.Add(quoteId);
                result.Succeeded++;
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.Errors.Add(new BatchItemErrorDto
                {
                    Index = i,
                    Message = ex.Message
                });
            }
        }

        return result;
    }

    public async Task<int> ExpireOverdueQuotesAsync()
    {
        int expiredCount = await _quoteRepository.ExpireOverdueQuotesAsync(DateTime.UtcNow);
        _logger.LogInformation("Expired {ExpiredCount} overdue active quotes.", expiredCount);
        return expiredCount;
    }
}
