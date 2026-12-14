using BookStore.Domain.Coupons;
using BookStore.Domain.Orders;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class CouponUsageConfiguration : IEntityTypeConfiguration<CouponUsage>
{
    public void Configure(EntityTypeBuilder<CouponUsage> builder)
    {
        builder.ToTable("CouponUsages");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.DiscountAmount).HasPrecision(18, 0);

        builder.HasIndex(u => new { u.CouponId, u.UserId });
        builder.HasIndex(u => u.UserId);
        // Mỗi đơn tối đa một coupon; NULL (usage chưa gắn đơn) không bị tính là trùng.
        builder.HasIndex(u => u.OrderId).IsUnique();

        // Coupon chỉ bị xóa mềm nên dùng Restrict để không mất lịch sử sử dụng.
        builder.HasOne<Coupon>().WithMany().HasForeignKey(u => u.CouponId).OnDelete(DeleteBehavior.Restrict);
        // Order không bị xóa; Coupon Release xóa CouponUsage chứ không xóa Order.
        builder.HasOne<Order>().WithMany().HasForeignKey(u => u.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(u => u.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
