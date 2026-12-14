using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.ToTable("Addresses");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.ReceiverName).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Phone).HasMaxLength(20).IsRequired();
        builder.Property(a => a.ProvinceCode).HasMaxLength(10).IsRequired();
        builder.Property(a => a.WardCode).HasMaxLength(10).IsRequired();
        builder.Property(a => a.AddressLine).HasMaxLength(200).IsRequired();

        builder.HasOne(a => a.Province).WithMany().HasForeignKey(a => a.ProvinceCode).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Ward).WithMany().HasForeignKey(a => a.WardCode).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => new { a.UserId, a.CreatedAt });

        // Database là chốt chặn cuối: hai request đổi mặc định song song không thể tạo hai địa chỉ mặc định.
        builder.HasIndex(a => a.UserId)
            .IsUnique()
            .HasFilter("\"IsDefault\" = true")
            .HasDatabaseName("IX_Addresses_UserId_Default");
    }
}
