using System.Net;
using BookStore.Application.Catalog.Books;
using BookStore.Domain.Shopping;
using BookStore.IntegrationTests.Infrastructure;
using BookStore.IntegrationTests.Orders;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Wishlist;

/// <summary>WISH-3: admin giảm giá bán của sách thì người có sách trong wishlist nhận email qua outbox.</summary>
[Collection(PostgresCollection.Name)]
public class WishlistPriceDropTests(PostgresFixture postgres) : CheckoutTestBase(postgres)
{
    private const string Template = "wishlist-price-drop";

    // Chèn thẳng vào DB để test chỉ phụ thuộc vào luồng cập nhật sách, không vào route wishlist.
    private async Task WishAsync(string email, Guid bookId)
    {
        var userId = await Db.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        Db.WishlistItems.Add(WishlistItem.Create(userId, bookId, Clock.UtcNow));
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();
    }

    private async Task UpdateBookAsync(string admin, BookDetailResponse book, decimal price, decimal? discountPrice, bool isDiscontinued = false)
    {
        var request = new BookRequest(book.Title, null, book.Isbn, book.Description, price, discountPrice, book.Stock,
            book.PublishedYear, book.Pages, book.Category.Id, book.Publisher.Id, book.Authors.Select(a => a.Id).ToList(), isDiscontinued);
        var response = await SendAsync(HttpMethod.Put, $"/api/v1/admin/books/{book.Id}", admin, request);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private Task<List<string>> PriceDropRecipientsAsync() =>
        Db.EmailOutbox.AsNoTracking().Where(e => e.TemplateName == Template).Select(e => e.ToEmail).ToListAsync();

    [Fact]
    public async Task Update_SellingPriceDrops_QueuesOneEmailPerActiveConfirmedWisher()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, "Nhà Giả Kim", price: 120_000);
        await NewCustomerAsync("an@example.com");
        await NewCustomerAsync("binh@example.com");
        await NewCustomerAsync("other@example.com");
        await RegisterAsync("unconfirmed@example.com");
        await WishAsync("an@example.com", book.Id);
        await WishAsync("binh@example.com", book.Id);
        await WishAsync("unconfirmed@example.com", book.Id);

        await UpdateBookAsync(admin, book, 120_000, 90_000);

        (await PriceDropRecipientsAsync()).Should().BeEquivalentTo("an@example.com", "binh@example.com");
        var body = await Db.EmailOutbox.AsNoTracking().Where(e => e.TemplateName == Template).Select(e => e.Body).FirstAsync();
        WebUtility.HtmlDecode(body).Should().Contain("Nhà Giả Kim").And.Contain("120.000đ").And.Contain("90.000đ");
    }

    [Fact]
    public async Task Update_SamePriceRaisedPriceOrDiscontinued_QueuesNothing()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000, discountPrice: 80_000);
        await NewCustomerAsync("an@example.com");
        await WishAsync("an@example.com", book.Id);

        await UpdateBookAsync(admin, book, 100_000, 80_000);           // lưu lại cùng giá
        await UpdateBookAsync(admin, book, 100_000, 95_000);           // tăng giá bán
        await UpdateBookAsync(admin, book, 100_000, 50_000, isDiscontinued: true); // giảm nhưng ngừng bán

        (await PriceDropRecipientsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Update_PriceDropsTwice_QueuesOneEmailPerDrop()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, price: 100_000);
        await NewCustomerAsync("an@example.com");
        await WishAsync("an@example.com", book.Id);

        await UpdateBookAsync(admin, book, 100_000, 90_000);
        await UpdateBookAsync(admin, book, 100_000, 90_000);
        await UpdateBookAsync(admin, book, 100_000, 80_000);

        (await PriceDropRecipientsAsync()).Should().HaveCount(2);
    }
}
