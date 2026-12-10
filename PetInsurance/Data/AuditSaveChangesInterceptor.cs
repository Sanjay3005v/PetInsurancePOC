using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PetInsurance.Models;

namespace PetInsurance.Data;

public class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly List<PendingAuditEntry> _pendingEntries = new();

    public AuditSaveChangesInterceptor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            CaptureAuditEntries(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null && _pendingEntries.Count > 0)
        {
            var logs = _pendingEntries.Select(p =>
            {
                p.AuditLog.EntityId = p.ResolveEntityId();
                return p.AuditLog;
            }).ToList();

            _pendingEntries.Clear();

            eventData.Context.Set<AuditLog>().AddRange(logs);
            await eventData.Context.SaveChangesAsync(cancellationToken);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        _pendingEntries.Clear();
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void CaptureAuditEntries(DbContext context)
    {
        _pendingEntries.Clear();
        string performedBy = _httpContextAccessor.HttpContext?.User?.Identity?.Name ?? "System";
        DateTime now = DateTime.UtcNow;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog || entry.State is EntityState.Detached or EntityState.Unchanged)
            {
                continue;
            }

            string action = entry.State switch
            {
                EntityState.Added => "Created",
                EntityState.Modified => "Updated",
                EntityState.Deleted => "Deleted",
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(action))
            {
                continue;
            }

            var changes = BuildChangesDictionary(entry);
            var auditLog = new AuditLog
            {
                EntityName = entry.Metadata.ClrType.Name,
                Action = action,
                PerformedBy = performedBy,
                TimestampUtc = now,
                ChangesJson = JsonSerializer.Serialize(changes)
            };

            _pendingEntries.Add(new PendingAuditEntry(entry, auditLog));
        }
    }

    private static Dictionary<string, object?> BuildChangesDictionary(EntityEntry entry)
    {
        var changes = new Dictionary<string, object?>();

        foreach (var prop in entry.Properties)
        {
            if (prop.Metadata.IsPrimaryKey() && entry.State == EntityState.Added)
            {
                continue;
            }

            if (string.Equals(prop.Metadata.Name, "PasswordHash", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    changes[prop.Metadata.Name] = prop.CurrentValue;
                    break;
                case EntityState.Deleted:
                    changes[prop.Metadata.Name] = prop.OriginalValue;
                    break;
                case EntityState.Modified when prop.IsModified:
                    changes[prop.Metadata.Name] = new
                    {
                        Old = prop.OriginalValue,
                        New = prop.CurrentValue
                    };
                    break;
            }
        }

        return changes;
    }

    private sealed class PendingAuditEntry(EntityEntry entry, AuditLog auditLog)
    {
        public AuditLog AuditLog { get; } = auditLog;

        public string ResolveEntityId()
        {
            var pkProps = entry.Properties.Where(p => p.Metadata.IsPrimaryKey()).ToList();
            if (pkProps.Count == 0)
            {
                return string.Empty;
            }

            return string.Join(",", pkProps.Select(p => p.CurrentValue?.ToString() ?? p.OriginalValue?.ToString() ?? ""));
        }
    }
}
