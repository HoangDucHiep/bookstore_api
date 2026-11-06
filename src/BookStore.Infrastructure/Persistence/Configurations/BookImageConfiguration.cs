using BookStore.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class BookImageConfiguration : IEntityTypeConfiguration<BookImage>
{
    public void Configure(EntityTypeBuilder<BookImage> builder)
    {
        builder.ToTable("BookImages");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Url).HasMaxLength(500).IsRequired();
        builder.Property(i => i.ThumbnailUrl).HasMaxLength(500).IsRequired();

        builder.HasIndex(i => i.BookId);
        // Chốt ở tầng DB: mỗi sách tối đa một ảnh chính, kể cả khi hai request chạy song song.
        builder.HasIndex(i => i.BookId).IsUnique().HasFilter("\"IsPrimary\"").HasDatabaseName("IX_BookImages_BookId_Primary");

        builder.ToTable(t => t.HasCheckConstraint("CK_BookImages_SortOrder", "\"SortOrder\" >= 0"));

        // Cùng điều kiện lọc với Book để ảnh của sách đã xóa không lộ ra.
        builder.HasQueryFilter(i => !i.Book.IsDeleted);

        builder.HasOne(i => i.Book).WithMany().HasForeignKey(i => i.BookId).OnDelete(DeleteBehavior.Cascade);
    }
}
