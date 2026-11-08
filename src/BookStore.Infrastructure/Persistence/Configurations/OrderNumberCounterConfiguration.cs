using BookStore.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookStore.Infrastructure.Persistence.Configurations;

public class OrderNumberCounterConfiguration : IEntityTypeConfiguration<OrderNumberCounter>
{
    public void Configure(EntityTypeBuilder<OrderNumberCounter> builder)
    {
        builder.ToTable("OrderNumberCounters");
        builder.HasKey(c => c.Date);
        builder.Property(c => c.Date).ValueGeneratedNever();
        builder.ToTable(t => t.HasCheckConstraint("CK_OrderNumberCounters_LastValue", "\"LastValue\" >= 1"));
    }
}
