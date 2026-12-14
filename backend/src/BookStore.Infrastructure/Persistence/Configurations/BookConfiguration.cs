using BookStore.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class BookConfiguration : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> builder)
    {
        builder.ToTable("Books");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Title).HasMaxLength(300).IsRequired();
        builder.Property(b => b.Slug).HasMaxLength(320).IsRequired();
        builder.Property(b => b.Isbn).HasMaxLength(13);
        builder.Property(b => b.Description).HasMaxLength(5000);
        builder.Property(b => b.Price).HasPrecision(18, 0);
        builder.Property(b => b.DiscountPrice).HasPrecision(18, 0);
        builder.Property(b => b.AverageRating).HasPrecision(3, 2);
        builder.Ignore(b => b.SellingPrice);
        // xmin đổi mỗi lần dòng bị ghi (kể cả khi checkout trừ kho bằng SQL), nên PUT Book giữ bản cũ sẽ bị từ chối thay vì ghi đè Stock.
        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasIndex(b => b.Slug).IsUnique();
        // ISBN chỉ duy nhất giữa các sách chưa xóa để có thể tạo lại sách sau khi xóa mềm.
        builder.HasIndex(b => b.Isbn).IsUnique().HasFilter("\"Isbn\" IS NOT NULL AND NOT \"IsDeleted\"");
        builder.HasIndex(b => b.CategoryId);
        builder.HasIndex(b => b.PublisherId);
        builder.HasIndex(b => b.IsDiscontinued);
        builder.HasIndex(b => b.CreatedAt);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(
                "CK_Books_DiscountPrice",
                "\"DiscountPrice\" IS NULL OR (\"DiscountPrice\" >= 0 AND \"DiscountPrice\" < \"Price\")");
            t.HasCheckConstraint("CK_Books_Stock", "\"Stock\" >= 0");
        });

        builder.HasQueryFilter(b => !b.IsDeleted);

        builder.HasOne<Category>().WithMany().HasForeignKey(b => b.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Publisher>().WithMany().HasForeignKey(b => b.PublisherId).OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(b => b.BookAuthors).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
