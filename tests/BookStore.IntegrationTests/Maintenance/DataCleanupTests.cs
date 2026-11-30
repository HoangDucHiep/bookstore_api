using BookStore.Application.Common.Interfaces;
using BookStore.Application.Maintenance;
using BookStore.Domain.Catalog;
using BookStore.Domain.Email;
using BookStore.Domain.Orders;
using BookStore.Domain.Users;
using BookStore.IntegrationTests.Infrastructure;
using BookStore.IntegrationTests.Payments;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookStore.IntegrationTests.Maintenance;

[Collection(PostgresCollection.Name)]
public class DataCleanupTests(PostgresFixture postgres) : VnPayIpnTestBase(postgres)
{
    private readonly RecordingStorage _storage = new();

    private sealed class RecordingStorage : IFileStorage
    {
        public List<string> Deleted { get; } = [];
        public string? ThrowFor { get; set; }

        public Task<string> SaveAsync(string path, Stream content, string contentType, CancellationToken cancellationToken) =>
            Task.FromResult(path);

        public Task DeleteAsync(string url, CancellationToken cancellationToken)
        {
            if (url == ThrowFor)
                throw new IOException("storage down");
            Deleted.Add(url);
            return Task.CompletedTask;
        }
    }

    protected override IReadOnlyDictionary<string, string> ExtraSettings => new Dictionary<string, string>(base.ExtraSettings)
    {
        ["Cleanup:BatchSize"] = "2",
    };

    protected override void ConfigureExtraServices(IServiceCollection services)
    {
        base.ConfigureExtraServices(services);
        foreach (var d in services.Where(d => d.ServiceType == typeof(IFileStorage)).ToList())
            services.Remove(d);
        services.AddSingleton<IFileStorage>(_storage);
    }

    private async Task<DataCleanupResult> CleanAsync()
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IDataCleanupService>().CleanAsync(CancellationToken.None);
    }

    private DateTime DaysAgo(int days) => Clock.UtcNow.AddDays(-days);

    private Task<Guid> UserIdAsync(string email) => Db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).SingleAsync();

    // ---------- RefreshTokens ----------

    private RefreshToken NewRefreshToken(Guid userId, string hash, int expiredDaysAgo) =>
        RefreshToken.Create(userId, hash, DaysAgo(expiredDaysAgo + 30), TimeSpan.FromDays(30));

    [Fact]
    public async Task Clean_RefreshTokens_DeletesOnlyTokensExpiredBeyondRetention()
    {
        var userId = await UserIdAsync((await NewCustomerAsync("a@example.com")).Email);
        var old = NewRefreshToken(userId, "old", expiredDaysAgo: 10);
        var recentlyExpired = NewRefreshToken(userId, "recent", expiredDaysAgo: 2);
        var active = RefreshToken.Create(userId, "active", Clock.UtcNow, TimeSpan.FromDays(7));
        // ADR 0002: token đã bị rotation thay thế nhưng chưa hết hạn phải còn để phát hiện bị dùng lại.
        var replaced = RefreshToken.Create(userId, "replaced", Clock.UtcNow, TimeSpan.FromDays(7));
        replaced.Rotate("next", Clock.UtcNow);
        Db.RefreshTokens.AddRange(old, recentlyExpired, active, replaced);
        await Db.SaveChangesAsync();

        var result = await CleanAsync();

        result.RefreshTokens.Should().Be(1);
        var remaining = await Db.RefreshTokens.AsNoTracking().Select(t => t.TokenHash).ToListAsync();
        remaining.Should().NotContain("old").And.Contain(["recent", "active", "replaced"]);
    }

    [Fact]
    public async Task Clean_RefreshTokensMoreThanOneBatch_DeletesAll()
    {
        var userId = await UserIdAsync((await NewCustomerAsync("a@example.com")).Email);
        for (var i = 0; i < 5; i++)
            Db.RefreshTokens.Add(NewRefreshToken(userId, $"old{i}", expiredDaysAgo: 10)); // BatchSize = 2
        await Db.SaveChangesAsync();

        (await CleanAsync()).RefreshTokens.Should().Be(5);

        (await Db.RefreshTokens.AsNoTracking().CountAsync(t => t.TokenHash.StartsWith("old"))).Should().Be(0);
    }

    [Fact]
    public async Task Clean_RunTwice_SecondRunChangesNothing()
    {
        var userId = await UserIdAsync((await NewCustomerAsync("a@example.com")).Email);
        Db.RefreshTokens.Add(NewRefreshToken(userId, "old", expiredDaysAgo: 10));
        await Db.SaveChangesAsync();

        (await CleanAsync()).Total.Should().Be(1);
        (await CleanAsync()).Total.Should().Be(0);
    }

    // ---------- EmailTokens ----------

    [Fact]
    public async Task Clean_EmailTokens_DeletesExpiredAndUsedBeyondRetentionKeepsOthers()
    {
        var userId = await UserIdAsync((await NewCustomerAsync("a@example.com")).Email);
        var expired = EmailToken.Create(userId, EmailTokenType.ResetPassword, "expired", DaysAgo(40), TimeSpan.FromDays(1));
        var usedLongAgo = EmailToken.Create(userId, EmailTokenType.ResetPassword, "used-old", DaysAgo(40), TimeSpan.FromDays(60));
        usedLongAgo.MarkUsed(DaysAgo(20));
        var usedRecently = EmailToken.Create(userId, EmailTokenType.ResetPassword, "used-recent", DaysAgo(3), TimeSpan.FromDays(60));
        usedRecently.MarkUsed(DaysAgo(1));
        var usable = EmailToken.Create(userId, EmailTokenType.ResetPassword, "usable", Clock.UtcNow, TimeSpan.FromHours(1));
        Db.EmailTokens.AddRange(expired, usedLongAgo, usedRecently, usable);
        await Db.SaveChangesAsync();

        await CleanAsync();

        var remaining = await Db.EmailTokens.AsNoTracking().Select(t => t.TokenHash).ToListAsync();
        remaining.Should().NotContain(["expired", "used-old"]).And.Contain(["used-recent", "usable"]);
    }

    // ---------- EmailOutbox ----------

    private static EmailOutbox Outbox(string to, DateTime now) => EmailOutbox.Create(to, "S", "<p>x</p>", "generic", now);

    [Fact]
    public async Task Clean_EmailOutbox_DeletesOldSentAndOldFailedKeepsRecentAndPending()
    {
        var sentOld = Outbox("sent-old@x.com", DaysAgo(40));
        sentOld.MarkSent(DaysAgo(40));
        var sentRecent = Outbox("sent-recent@x.com", DaysAgo(5));
        sentRecent.MarkSent(DaysAgo(5));
        var failedOld = Outbox("failed-old@x.com", DaysAgo(120));
        for (var i = 0; i < EmailOutbox.MaxRetries; i++)
            failedOld.RegisterFailure("boom", DaysAgo(120));
        var failedRecent = Outbox("failed-recent@x.com", DaysAgo(40));
        for (var i = 0; i < EmailOutbox.MaxRetries; i++)
            failedRecent.RegisterFailure("boom", DaysAgo(40));
        var pendingOld = Outbox("pending-old@x.com", DaysAgo(200)); // chưa gửi được: không bao giờ xóa
        Db.EmailOutbox.AddRange(sentOld, sentRecent, failedOld, failedRecent, pendingOld);
        await Db.SaveChangesAsync();

        var result = await CleanAsync();

        (result.SentEmails, result.FailedEmails).Should().Be((1, 1));
        var remaining = await Db.EmailOutbox.AsNoTracking().Select(e => e.ToEmail).ToListAsync();
        remaining.Should().Contain(["sent-recent@x.com", "failed-recent@x.com", "pending-old@x.com"])
            .And.NotContain(["sent-old@x.com", "failed-old@x.com"]);
    }

    // ---------- Books ----------

    private async Task SoftDeleteBookAsync(Guid bookId, int daysAgo)
    {
        var book = await Db.Books.SingleAsync(b => b.Id == bookId);
        book.Delete(DaysAgo(daysAgo));
        await Db.SaveChangesAsync();
    }

    private Task<bool> BookExistsAsync(Guid id) => Db.Books.IgnoreQueryFilters().AsNoTracking().AnyAsync(b => b.Id == id);

    [Fact]
    public async Task Clean_OldSoftDeletedBook_DeletesBookWithCartItemsImagesAndFiles()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);
        Db.BookImages.Add(BookImage.Create(book.Id, "/uploads/books/a.webp", "/uploads/books/a-thumb.webp", 0, true, Clock.UtcNow));
        await Db.SaveChangesAsync();
        await SoftDeleteBookAsync(book.Id, 40);

        var result = await CleanAsync();

        result.Books.Should().Be(1);
        (await BookExistsAsync(book.Id)).Should().BeFalse();
        (await Db.CartItems.AsNoTracking().CountAsync(i => i.BookId == book.Id)).Should().Be(0);
        (await Db.BookImages.IgnoreQueryFilters().AsNoTracking().CountAsync(i => i.BookId == book.Id)).Should().Be(0);
        _storage.Deleted.Should().BeEquivalentTo("/uploads/books/a.webp", "/uploads/books/a-thumb.webp");
    }

    [Fact]
    public async Task Clean_StorageDeleteFails_BookStillDeletedAndOtherFileStillTried()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin);
        Db.BookImages.Add(BookImage.Create(book.Id, "/uploads/books/a.webp", "/uploads/books/a-thumb.webp", 0, true, Clock.UtcNow));
        await Db.SaveChangesAsync();
        await SoftDeleteBookAsync(book.Id, 40);
        _storage.ThrowFor = "/uploads/books/a.webp";

        (await CleanAsync()).Books.Should().Be(1);

        (await BookExistsAsync(book.Id)).Should().BeFalse();
        _storage.Deleted.Should().Equal("/uploads/books/a-thumb.webp");
    }

    [Fact]
    public async Task Clean_RecentlySoftDeletedBook_IsKept()
    {
        var book = await CreateBookAsync(await LoginAsAdminAsync());
        await SoftDeleteBookAsync(book.Id, 5);

        (await CleanAsync()).Books.Should().Be(0);

        (await BookExistsAsync(book.Id)).Should().BeTrue();
    }

    [Fact]
    public async Task Clean_OldSoftDeletedBookReferencedByOrderItem_IsKept()
    {
        var p = await NewPendingPaymentAsync();
        await SoftDeleteBookAsync(p.BookId, 40);

        (await CleanAsync()).Books.Should().Be(0);

        (await BookExistsAsync(p.BookId)).Should().BeTrue();
    }

    // ---------- Coupons ----------

    private async Task SoftDeleteCouponAsync(Guid couponId, int daysAgo)
    {
        var coupon = await Db.Coupons.SingleAsync(c => c.Id == couponId);
        coupon.SoftDelete(DaysAgo(daysAgo));
        await Db.SaveChangesAsync();
    }

    private Task<bool> CouponExistsAsync(Guid id) => Db.Coupons.IgnoreQueryFilters().AsNoTracking().AnyAsync(c => c.Id == id);

    [Fact]
    public async Task Clean_Coupons_DeletesOnlyOldUnreferencedSoftDeleted()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, stock: 20);
        var unused = await CreateCouponAsync(admin, "UNUSED");
        var recent = await CreateCouponAsync(admin, "RECENT");
        var used = await CreateCouponAsync(admin, "USED");
        var customer = await NewCustomerAsync("a@example.com");
        await AddToCartAsync(customer, book.Id, 1);
        await ReadOrderAsync(await CheckoutAsync(customer, "USED", paymentMethod: "VNPay"));
        await SoftDeleteCouponAsync(unused.Id, 40);
        await SoftDeleteCouponAsync(recent.Id, 5);
        await SoftDeleteCouponAsync(used.Id, 40);

        (await CleanAsync()).Coupons.Should().Be(1);

        (await CouponExistsAsync(unused.Id)).Should().BeFalse();
        (await CouponExistsAsync(recent.Id)).Should().BeTrue();
        (await CouponExistsAsync(used.Id)).Should().BeTrue();
    }

    // ---------- Stale payments ----------

    private Task<int> ExpireOrderAsync(Guid orderId) =>
        Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Orders" SET "Status" = 'Expired' WHERE "Id" = {orderId}""");

    [Fact]
    public async Task Clean_PendingAttemptOfStillPendingOrder_IsKept()
    {
        var p = await NewPendingPaymentAsync();
        Clock.UtcNow += TimeSpan.FromHours(30);

        (await CleanAsync()).StalePayments.Should().Be(0);

        (await AttemptAsync(p.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Pending);
    }

    [Fact]
    public async Task Clean_StaleAttemptOfExpiredOrder_BecomesExpiredOnceAndRecentOneIsKept()
    {
        var stale = await NewPendingPaymentAsync("a@example.com");
        var buyer = await NewCustomerAsync("b@example.com");
        var recentOrder = await PlaceVnPayOrderAsync(buyer, stale.BookId, 1);
        var recent = new { Order = recentOrder, TxnRef = (await ReadPaymentAsync(await CreatePaymentAsync(buyer.Token, recentOrder.Id))).TxnRef };
        await ExpireOrderAsync(stale.Order.Id);
        await ExpireOrderAsync(recent.Order.Id);
        var oldDate = DaysAgo(2);
        await Db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "PaymentTransactions" SET "CreatedAt" = {oldDate} WHERE "TxnRef" = {stale.TxnRef}""");

        (await CleanAsync()).StalePayments.Should().Be(1);
        (await CleanAsync()).StalePayments.Should().Be(0);

        (await AttemptAsync(stale.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Expired);
        (await AttemptAsync(recent.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Pending);
    }

    [Fact]
    public async Task Ipn_SuccessOnExpiredAttemptOfExpiredOrder_HandledAsLatePaymentThenRepeatIsAlreadyConfirmed()
    {
        var p = await NewPendingPaymentAsync();
        var stockBefore = await StockOfAsync(p.BookId);
        await ExpireOrderAsync(p.Order.Id);
        Clock.UtcNow += TimeSpan.FromHours(30);
        await CleanAsync();
        (await AttemptAsync(p.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Expired);

        var (_, code, _) = await CallIpnAsync(SignedQuery(p.TxnRef, 230_000));

        code.Should().Be("00");
        var order = await OrderAsync(p.Order.Id);
        (order.Status, order.PaymentStatus).Should().Be((OrderStatus.Expired, PaymentStatus.Paid));
        (await AttemptAsync(p.TxnRef)).Status.Should().Be(PaymentTransactionStatus.Succeeded);
        (await StockOfAsync(p.BookId)).Should().Be(stockBefore);
        Logs.Messages.Should().Contain(m => m.Contains("Thanh toán đến muộn") && m.Contains(p.Order.OrderNumber));
        (await CallIpnAsync(SignedQuery(p.TxnRef, 230_000))).Code.Should().Be("02");
    }

    // ---------- Isolation ----------

    [Fact]
    public async Task Clean_OneCategoryFails_OtherCategoriesStillRun()
    {
        var userId = await UserIdAsync((await NewCustomerAsync("a@example.com")).Email);
        Db.RefreshTokens.Add(NewRefreshToken(userId, "old", expiredDaysAgo: 10));
        await Db.SaveChangesAsync();
        // Làm nhóm EmailTokens lỗi (bảng không còn) để kiểm tra các nhóm khác không bị chặn.
        await Db.Database.ExecuteSqlRawAsync("DROP TABLE \"EmailTokens\"");

        var result = await CleanAsync();

        result.EmailTokens.Should().Be(0);
        result.RefreshTokens.Should().Be(1);
    }
}
