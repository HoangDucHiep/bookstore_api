using BookStore.Application.Addresses;
using BookStore.Application.Locations;
using BookStore.Application.Auth;
using BookStore.Application.Carts;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Catalog.Books.Images;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Catalog.Publishers;
using BookStore.Application.Coupons;
using BookStore.Application.Emails;
using BookStore.Application.Maintenance;
using BookStore.Application.Orders;
using BookStore.Application.Payments;
using BookStore.Application.Profile;
using BookStore.Application.Reviews;
using BookStore.Application.Stats;
using BookStore.Application.Users;
using BookStore.Application.Wishlist;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IRefreshTokenRevoker, RefreshTokenRevoker>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<IPasswordService, PasswordService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IAddressService, AddressService>();
        services.AddScoped<ILocationService, LocationService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IAuthorService, AuthorService>();
        services.AddScoped<IPublisherService, PublisherService>();
        services.AddScoped<IBookService, BookService>();
        services.AddScoped<IBookImageService, BookImageService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<ICouponService, CouponService>();
        services.AddScoped<ICouponPreviewService, CouponPreviewService>();
        services.AddScoped<IWishlistService, WishlistService>();
        services.AddScoped<ICheckoutService, CheckoutService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IOrderCompensation, OrderCompensationService>();
        services.AddScoped<IOrderCancellationService, OrderCancellationService>();
        services.AddScoped<IOrderFulfillmentService, OrderFulfillmentService>();
        services.AddScoped<IAdminOrderStatusService, AdminOrderStatusService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IWishlistPriceDropNotifier, WishlistPriceDropNotifier>();
        services.AddScoped<IOrderExpirer, OrderExpirer>();
        services.AddScoped<IOrderExpirationService, OrderExpirationService>();
        services.AddScoped<IAdminOrderService, AdminOrderService>();
        services.AddScoped<IAdminEmailOutboxService, AdminEmailOutboxService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IVnPayIpnService, VnPayIpnService>();
        services.AddScoped<IVnPayReturnService, VnPayReturnService>();
        services.AddScoped<IBookRatingService, BookRatingService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IAdminReviewService, AdminReviewService>();
        services.AddScoped<IAdminStatsService, AdminStatsService>();
        services.AddScoped<IDataCleanupService, DataCleanupService>();
        return services;
    }
}
