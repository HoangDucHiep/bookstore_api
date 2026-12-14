using BookStore.Domain.Catalog;
using BookStore.Domain.Coupons;
using BookStore.Domain.Email;
using BookStore.Domain.Locations;
using BookStore.Domain.Orders;
using BookStore.Domain.Reviews;
using BookStore.Domain.Shopping;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace BookStore.Application.Common.Interfaces;

/// <summary>Cổng truy cập dữ liệu cho service; AppDbContext (Infrastructure) cài đặt.</summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<EmailToken> EmailTokens { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Address> Addresses { get; }
    DbSet<Province> Provinces { get; }
    DbSet<Ward> Wards { get; }
    DbSet<Category> Categories { get; }
    DbSet<Author> Authors { get; }
    DbSet<Publisher> Publishers { get; }
    DbSet<Book> Books { get; }
    DbSet<BookImage> BookImages { get; }
    DbSet<Cart> Carts { get; }
    DbSet<CartItem> CartItems { get; }
    DbSet<Coupon> Coupons { get; }
    DbSet<CouponUsage> CouponUsages { get; }
    DbSet<WishlistItem> WishlistItems { get; }
    DbSet<EmailOutbox> EmailOutbox { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<PaymentTransaction> PaymentTransactions { get; }
    DbSet<Review> Reviews { get; }

    /// <summary>Chỉ dành cho câu SQL có tham số mà LINQ không diễn đạt được (trừ kho kèm RETURNING, upsert bộ đếm mã đơn).</summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Mở transaction để nhiều SaveChanges thành một đơn vị (vd đổi địa chỉ mặc định, checkout).</summary>
    // Nếu sau này bật retrying execution strategy thì phải bọc trong Database.CreateExecutionStrategy().ExecuteAsync.
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
}
