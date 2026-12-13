using System;
using System.Collections.Generic;

namespace PetInsurance.DTOs;

public class BatchItemErrorDto
{
    public int Index { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class BatchQuoteResultDto
{
    public int Total { get; set; }
    public int Succeeded { get; set; }
    public int Failed { get; set; }
    public List<int> CreatedQuoteIds { get; set; } = new();
    public List<BatchItemErrorDto> Errors { get; set; } = new();
}

public class BatchJobStatusDto
{
    public Guid JobId { get; set; }
    public string JobType { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int ImportedQuotes { get; set; }
    public int ImportedCustomers { get; set; }
    public int ImportedPets { get; set; }
    public string? ErrorMessage { get; set; }
}
