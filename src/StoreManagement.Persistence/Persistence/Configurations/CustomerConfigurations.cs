using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Sales;

namespace StoreManagement.Infrastructure.Persistence.Configurations;

public sealed class CustomerTypeConfiguration : IEntityTypeConfiguration<CustomerType>
{
    public void Configure(EntityTypeBuilder<CustomerType> builder)
    {
        builder.ToTable("CustomerTypes", "Customers");
        builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(100);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

public sealed class CreditTermsConfiguration : IEntityTypeConfiguration<CreditTerms>
{
    public void Configure(EntityTypeBuilder<CreditTerms> builder)
    {
        builder.ToTable("CreditTerms", "Customers"); builder.ConfigureAudit();
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(100);
        builder.Property(x => x.BillingCycle).HasConversion<short>();
        builder.Property(x => x.CreditLimit).HasPrecision(18, 2);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers", "Customers");
        builder.ConfigureAudit();
        builder.Property(x => x.CustomerCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.Address).HasMaxLength(300);
        builder.Property(x => x.TaxNumber).HasMaxLength(50);
        builder.Property(x => x.CreditLimit).HasPrecision(18, 2);
        builder.Property(x => x.OpeningBalance).HasPrecision(18, 2);
        builder.HasIndex(x => x.CustomerCode).IsUnique();
        builder.HasIndex(x => x.Name);
        builder.HasIndex(x => x.Phone);
        builder.HasOne(x => x.CustomerType).WithMany().HasForeignKey(x => x.CustomerTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CreditTerms).WithMany().HasForeignKey(x => x.CreditTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CreditPeriodConfiguration : IEntityTypeConfiguration<CreditPeriod>
{
    public void Configure(EntityTypeBuilder<CreditPeriod> builder)
    {
        builder.ToTable("CreditPeriods", "Customers");
        builder.ConfigureAudit();
        builder.Property(x => x.Status).HasConversion<short>();
        builder.Property(x => x.OpeningBalance).HasPrecision(18, 2);
        builder.Property(x => x.Charges).HasPrecision(18, 2);
        builder.Property(x => x.Payments).HasPrecision(18, 2);
        builder.Property(x => x.Credits).HasPrecision(18, 2);
        builder.Ignore(x => x.ClosingBalance);
        builder.HasIndex(x => new { x.CustomerId, x.Status });
        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerPaymentConfiguration : IEntityTypeConfiguration<CustomerPayment>
{
    public void Configure(EntityTypeBuilder<CustomerPayment> builder)
    {
        builder.ToTable("CustomerPayments", "Customers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.PaymentNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.Status).HasConversion<short>();
        builder.Ignore(x => x.AllocatedAmount);
        builder.Ignore(x => x.UnallocatedAmount);
        builder.HasIndex(x => x.PaymentNumber).IsUnique();
        builder.HasIndex(x => new { x.CustomerId, x.PaymentDateUtc });
        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.PaymentMethod).WithMany().HasForeignKey(x => x.PaymentMethodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PaymentAllocationConfiguration : IEntityTypeConfiguration<PaymentAllocation>
{
    public void Configure(EntityTypeBuilder<PaymentAllocation> builder)
    {
        builder.ToTable("PaymentAllocations", "Customers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.AllocatedAmount).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.CustomerPaymentId, x.SalesInvoiceId }).IsUnique();
        builder.HasOne(x => x.CustomerPayment).WithMany(x => x.Allocations).HasForeignKey(x => x.CustomerPaymentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<SalesInvoice>().WithMany().HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerTransactionConfiguration : IEntityTypeConfiguration<CustomerTransaction>
{
    public void Configure(EntityTypeBuilder<CustomerTransaction> builder)
    {
        builder.ToTable("CustomerTransactions", "Customers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.TransactionType).HasConversion<short>();
        builder.Property(x => x.Debit).HasPrecision(18, 2);
        builder.Property(x => x.Credit).HasPrecision(18, 2);
        builder.Property(x => x.RunningBalance).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.CustomerId, x.TransactionDateUtc });
        builder.HasIndex(x => new { x.ReferenceType, x.ReferenceId });
        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CustomerTransaction>().WithMany().HasForeignKey(x => x.ReversalOfTransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SalesInvoiceCustomerConfiguration : IEntityTypeConfiguration<SalesInvoice>
{
    public void Configure(EntityTypeBuilder<SalesInvoice> builder)
    {
        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}
