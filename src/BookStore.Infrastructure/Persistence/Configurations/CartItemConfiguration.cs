using BookStore.Domain.Catalog;
using BookStore.Domain.Shopping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class CartItemConfiguration : IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.ToTable("CartItems");
        builder.HasKey(i => i.Id);

        builder.HasIndex(i => new { i.CartId, i.BookId }).IsUnique();
        builder.HasIndex(i => i.BookId);

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_CartItems_Quantity",
            $"\"Quantity\" >= {CartItem.MinQuantity} AND \"Quantity\" <= {CartItem.MaxQuantity}"));

        builder.HasOne<Cart>().WithMany(c => c.Items).HasForeignKey(i => i.CartId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Book>().WithMany().HasForeignKey(i => i.BookId).OnDelete(DeleteBehavior.Restrict);
    }
}
