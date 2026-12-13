using FluentValidation;
using PetInsurance.DTOs;

namespace PetInsurance.Validators;

public class CreateQuoteDtoValidator : AbstractValidator<CreateQuoteDto>
{
    public CreateQuoteDtoValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Customer email is required when CustomerId is not provided.")
            .When(x => !x.CustomerId.HasValue || x.CustomerId.Value <= 0);

        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("Please provide a valid email address.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.PetName)
            .NotEmpty().WithMessage("Pet name is required when PetId is not provided.")
            .When(x => !x.PetId.HasValue || x.PetId.Value <= 0);

        RuleFor(x => x.PaymentFrequency)
            .Must(pf => string.IsNullOrWhiteSpace(pf) ||
                        pf.Equals("Monthly", StringComparison.OrdinalIgnoreCase) ||
                        pf.Equals("Annual", StringComparison.OrdinalIgnoreCase))
            .WithMessage("PaymentFrequency must be either 'Monthly' or 'Annual'.");

        RuleFor(x => x.CoverageType)
            .Must(ct => string.IsNullOrWhiteSpace(ct) ||
                        ct.Equals("Comprehensive + Wellness", StringComparison.OrdinalIgnoreCase) ||
                        ct.Equals("Wellness", StringComparison.OrdinalIgnoreCase) ||
                        ct.Equals("Illness Only", StringComparison.OrdinalIgnoreCase) ||
                        ct.Equals("Comprehensive", StringComparison.OrdinalIgnoreCase))
            .WithMessage("CoverageType must be 'Comprehensive + Wellness', 'Wellness', 'Illness Only', or 'Comprehensive'.");
    }
}
