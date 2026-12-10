using System;
using Microsoft.EntityFrameworkCore;
using PetInsurance.Models;

namespace PetInsurance.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
        
    }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<QuoteCoverage> QuoteCoverages => Set<QuoteCoverage>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Map AppUser explicitly to the database table "Users"
        modelBuilder.Entity<AppUser>().ToTable("Users");
        modelBuilder.Entity<Customer>().ToTable("Customers");
        modelBuilder.Entity<Pet>().ToTable("Pets");
        modelBuilder.Entity<Quote>().ToTable("Quotes");
        modelBuilder.Entity<QuoteCoverage>().ToTable("QuoteCoverages");
        modelBuilder.Entity<AuditLog>().ToTable("AuditLogs");

        // Convert DateOnly for Pet.DateOfBirth to handle Postgres timestamp/date smoothly
        modelBuilder.Entity<Pet>()
            .Property(p => p.DateOfBirth)
            .HasConversion(
                d => d.ToDateTime(TimeOnly.MinValue),
                dt => DateOnly.FromDateTime(dt));

        // Customer -> Pets (1:M)
        modelBuilder.Entity<Customer>()
        .HasMany(c => c.Pets)
        .WithOne(p => p.Customer)
        .HasForeignKey(p => p.CustomerId);
         
        // Customer -> Quotes (1:M)
        modelBuilder.Entity<Customer>()
        .HasMany(c => c.Quotes)
        .WithOne(q => q.Customer)
        .HasForeignKey(q => q.CustomerId);
         
        // Pet -> Quotes (1:M)
        modelBuilder.Entity<Pet>()
        .HasMany(p => p.Quotes)
        .WithOne(q => q.Pet)
        .HasForeignKey(q => q.PetId);
         
        // Quote -> QuoteCoverage (1:1)
        modelBuilder.Entity<Quote>()
        .HasOne(q => q.QuoteCoverage)
        .WithOne(qc => qc.Quote)
        .HasForeignKey<QuoteCoverage>(qc => qc.QuoteId);

        // Shared DB default values
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.Property(c => c.CommunicationPreference).HasDefaultValue(string.Empty);
            entity.Property(c => c.IsActive).HasDefaultValue(true);
            entity.Property(c => c.AddressLine1).HasDefaultValue(string.Empty);
            entity.Property(c => c.City).HasDefaultValue(string.Empty);
            entity.Property(c => c.State).HasDefaultValue(string.Empty);
        });

        modelBuilder.Entity<Pet>(entity =>
        {
            entity.Property(p => p.IsActive).HasDefaultValue(true);
            entity.Property(p => p.Weight).HasDefaultValue(0m);
            entity.Property(p => p.VaccinationStatus).HasDefaultValue("Unknown");
            entity.Property(p => p.MicrochipNumber).HasDefaultValue(string.Empty);
            entity.Property(p => p.Color).HasDefaultValue("Unknown");
        });

        modelBuilder.Entity<Quote>(entity =>
        {
            entity.Property(q => q.CustomerName).HasDefaultValue(string.Empty);
            entity.Property(q => q.CustomerEmail).HasDefaultValue(string.Empty);
            entity.Property(q => q.CustomerPhone).HasDefaultValue(string.Empty);
            entity.Property(q => q.PetName).HasDefaultValue(string.Empty);
            entity.Property(q => q.PetType).HasDefaultValue(string.Empty);
            entity.Property(q => q.Breed).HasDefaultValue(string.Empty);
            entity.Property(q => q.Age).HasDefaultValue(0);
            entity.Property(q => q.AnnualPremium).HasDefaultValue(0m);
            entity.Property(q => q.PaymentFrequency).HasDefaultValue(string.Empty);
            entity.Property(q => q.CoverageType).HasDefaultValue(string.Empty);
            entity.Property(q => q.AnnualLimit).HasDefaultValue(0m);
            entity.Property(q => q.Deductible).HasDefaultValue(0m);
            entity.Property(q => q.ReimbursementPct).HasDefaultValue(0m);
        });
    }

}
