using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransactions");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Provider).HasMaxLength(20).IsRequired();
        builder.Property(p => p.TxnRef).HasMaxLength(PaymentTransaction.TxnRefMaxLength).IsRequired();
        builder.Property(p => p.Amount).HasPrecision(18, 0);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.ProviderTransactionNo).HasMaxLength(50);
        builder.Property(p => p.ResponseCode).HasMaxLength(10);
        builder.Property(p => p.BankCode).HasMaxLength(20);
        builder.Property(p => p.RawData).HasColumnType("jsonb");

        // TxnRef là khóa tra cứu của IPN và phải duy nhất toàn hệ thống: đây là chốt chặn cuối dù đã có phần ngẫu nhiên.
        builder.HasIndex(p => p.TxnRef).IsUnique();
        builder.HasIndex(p => p.OrderId);

        builder.ToTable(t => t.HasCheckConstraint("CK_PaymentTransactions_Amount", "\"Amount\" > 0"));

        // Order không bao giờ bị xóa nên giữ lịch sử thanh toán bằng Restrict.
        builder.HasOne<Order>().WithMany().HasForeignKey(p => p.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
