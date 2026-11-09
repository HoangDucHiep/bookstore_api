using BookStore.Domain.Coupons;
using BookStore.Domain.Orders;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.OrderNumber).HasMaxLength(32).IsRequired();
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.PaymentMethod).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.PaymentStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.Subtotal).HasPrecision(18, 0);
        builder.Property(o => o.DiscountAmount).HasPrecision(18, 0);
        builder.Property(o => o.ShippingFee).HasPrecision(18, 0);
        builder.Property(o => o.Total).HasPrecision(18, 0);
        builder.Property(o => o.CouponCode).HasMaxLength(Coupon.CodeMaxLength);
        builder.Property(o => o.ReceiverName).HasMaxLength(200).IsRequired();
        builder.Property(o => o.ReceiverPhone).HasMaxLength(30).IsRequired();
        builder.Property(o => o.Province).HasMaxLength(200).IsRequired();
        builder.Property(o => o.District).HasMaxLength(200).IsRequired();
        builder.Property(o => o.Ward).HasMaxLength(200).IsRequired();
        builder.Property(o => o.Street).HasMaxLength(500).IsRequired();
        builder.Property(o => o.Note).HasMaxLength(Order.NoteMaxLength);
        builder.Property(o => o.CancelReason).HasMaxLength(500);

        builder.HasIndex(o => o.OrderNumber).IsUnique();
        builder.HasIndex(o => o.UserId);
        builder.HasIndex(o => o.Status);
        builder.HasIndex(o => o.CreatedAt);
        builder.HasIndex(o => o.CouponId);

        // Lớp bảo vệ cuối ngay trong DB: tiền không âm và Total luôn khớp công thức.
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Orders_Money",
                "\"Subtotal\" >= 0 AND \"DiscountAmount\" >= 0 AND \"DiscountAmount\" <= \"Subtotal\" AND \"ShippingFee\" >= 0");
            t.HasCheckConstraint("CK_Orders_Total", "\"Total\" = \"Subtotal\" - \"DiscountAmount\" + \"ShippingFee\"");
        });

        // Order không bao giờ bị xóa theo User/Coupon: giữ lịch sử mua bán.
        builder.HasOne<User>().WithMany().HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Coupon>().WithMany().HasForeignKey(o => o.CouponId).OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(o => o.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
