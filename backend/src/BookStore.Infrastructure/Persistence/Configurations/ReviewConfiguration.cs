using BookStore.Domain.Catalog;
using BookStore.Domain.Orders;
using BookStore.Domain.Reviews;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("Reviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Title).HasMaxLength(Review.TitleMaxLength);
        builder.Property(r => r.Content).HasMaxLength(Review.ContentMaxLength);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);

        // Một review cho mỗi cặp user + sách; đây là chốt chặn cuối khi hai request song song cùng gửi.
        builder.HasIndex(r => new { r.UserId, r.BookId }).IsUnique();
        builder.HasIndex(r => r.BookId);
        builder.HasIndex(r => r.OrderId);

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_Reviews_Rating", $"\"Rating\" BETWEEN {Review.MinRating} AND {Review.MaxRating}"));

        // Sách xóa mềm không bao giờ bị xóa cứng, nhưng Restrict vẫn bảo vệ review khỏi một lần xóa nhầm.
        builder.HasOne<Book>().WithMany().HasForeignKey(r => r.BookId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        // Đơn hàng không bao giờ bị xóa; Restrict giữ bằng chứng Verified Purchase của review.
        builder.HasOne<Order>().WithMany().HasForeignKey(r => r.OrderId).OnDelete(DeleteBehavior.Restrict);
    }
}
