using System;

namespace PetInsurance.Models;

public class AuditLog
{
    public int AuditLogId { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string PerformedBy { get; set; } = "System";
    public DateTime TimestampUtc { get; set; }
    public string ChangesJson { get; set; } = "{}";
}
