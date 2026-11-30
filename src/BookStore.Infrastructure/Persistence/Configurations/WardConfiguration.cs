using BookStore.Domain.Locations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class WardConfiguration : IEntityTypeConfiguration<Ward>
{
    public void Configure(EntityTypeBuilder<Ward> builder)
    {
        builder.ToTable("Wards");
        builder.HasKey(w => w.Code);
        builder.Property(w => w.Code).HasMaxLength(10);
        builder.Property(w => w.Name).HasMaxLength(100).IsRequired();
        builder.Property(w => w.ProvinceCode).HasMaxLength(10).IsRequired();

        builder.HasOne(w => w.Province).WithMany().HasForeignKey(w => w.ProvinceCode).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(w => w.ProvinceCode);
    }
}
