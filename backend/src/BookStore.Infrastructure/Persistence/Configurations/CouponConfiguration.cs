using BookStore.Domain.Coupons;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> builder)
    {
        builder.ToTable("Coupons");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Code).HasMaxLength(Coupon.CodeMaxLength).IsRequired();
        builder.Property(c => c.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Value).HasPrecision(18, 0);
        builder.Property(c => c.MinOrderAmount).HasPrecision(18, 0);
        builder.Property(c => c.MaxDiscountAmount).HasPrecision(18, 0);

        // Code đã được chuẩn hóa (trim + chữ hoa) trước khi lưu; duy nhất giữa các coupon chưa xóa để có thể tạo lại mã sau khi xóa mềm.
        builder.HasIndex(c => c.Code).IsUnique().HasFilter("NOT \"IsDeleted\"");
        builder.HasIndex(c => c.IsActive);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Coupons_Value", "\"Value\" > 0");
            t.HasCheckConstraint("CK_Coupons_Limits", "\"UsedCount\" >= 0 AND \"PerUserLimit\" >= 0 AND (\"UsageLimit\" IS NULL OR \"UsageLimit\" >= 0)");
            t.HasCheckConstraint("CK_Coupons_Period", "\"ExpiresAt\" > \"StartsAt\"");
        });

        builder.HasQueryFilter(c => !c.IsDeleted);
    }
}
