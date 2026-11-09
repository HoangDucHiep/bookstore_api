using BookStore.Domain.Catalog;
using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.BookTitleSnapshot).HasMaxLength(300).IsRequired();
        builder.Property(i => i.UnitPrice).HasPrecision(18, 0);
        builder.Property(i => i.LineTotal).HasPrecision(18, 0);

        builder.HasIndex(i => i.OrderId);
        builder.HasIndex(i => i.BookId);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_OrderItems_Quantity", "\"Quantity\" >= 1");
            t.HasCheckConstraint("CK_OrderItems_LineTotal", "\"UnitPrice\" >= 0 AND \"LineTotal\" = \"UnitPrice\" * \"Quantity\"");
        });

        builder.HasOne<Order>().WithMany(o => o.Items).HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
        // Sách chỉ bị xóa mềm; Restrict để Deleted Book vẫn được đơn cũ tham chiếu.
        builder.HasOne<Book>().WithMany().HasForeignKey(i => i.BookId).OnDelete(DeleteBehavior.Restrict);
    }
}
