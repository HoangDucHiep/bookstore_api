using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Carts;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Catalog.Publishers;
using BookStore.Application.Common.Models;
using BookStore.Application.Wishlist;
using BookStore.IntegrationTests.Catalog;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Wishlist;

[Collection(PostgresCollection.Name)]
public class WishlistTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string WishlistUrl = "/api/v1/wishlist";
    private const string ItemsUrl = "/api/v1/wishlist/items";
    private const string CartUrl = "/api/v1/cart";

    private sealed record CatalogRefs(Guid CategoryId, Guid PublisherId, Guid AuthorId);

    private async Task<T> CreateAsync<T>(string url, string adminToken, object body)
    {
        var response = await SendAsync(HttpMethod.Post, url, adminToken, body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<CatalogRefs> CreateRefsAsync(string adminToken)
    {
        var category = await CreateAsync<CategoryResponse>("/api/v1/admin/categories", adminToken, new CategoryRequest("Văn học"));
        var publisher = await CreateAsync<PublisherResponse>("/api/v1/admin/publishers", adminToken, new PublisherRequest("NXB Trẻ"));
        var author = await CreateAsync<AuthorResponse>("/api/v1/admin/authors", adminToken, new AuthorRequest("Nguyễn Nhật Ánh"));
        return new CatalogRefs(category.Id, publisher.Id, author.Id);
    }

    private Task<BookDetailResponse> CreateBookAsync(
        string adminToken, CatalogRefs refs, string title = "Dế Mèn Phiêu Lưu Ký",
        decimal price = 100_000, decimal? discountPrice = null, int stock = 10, bool isDiscontinued = false) =>
        CreateAsync<BookDetailResponse>(
            "/api/v1/admin/books", adminToken,
            new BookRequest(title, null, null, "Mô tả", price, discountPrice, stock, 2020, 200,
                refs.CategoryId, refs.PublisherId, [refs.AuthorId], isDiscontinued));

    private async Task<PagedResult<WishlistItemResponse>> ListAsync(string token, string query = "")
    {
        var response = await SendAsync(HttpMethod.Get, WishlistUrl + query, token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResult<WishlistItemResponse>>())!;
    }

    private async Task<CartResponse> GetCartAsync(string token)
    {
        var response = await SendAsync(HttpMethod.Get, CartUrl, token);
        return (await response.Content.ReadFromJsonAsync<CartResponse>())!;
    }

    private async Task AddAsync(string token, Guid bookId) =>
        (await SendAsync(HttpMethod.Post, ItemsUrl, token, new AddWishlistItemRequest(bookId)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

    private Task<HttpResponseMessage> MoveAsync(string token, Guid bookId, object? body = null) =>
        SendAsync(HttpMethod.Post, $"{ItemsUrl}/{bookId}/move-to-cart", token, body);

    [Fact]
    public async Task Endpoints_WithoutToken_Return401()
    {
        var id = Guid.NewGuid();
        (await SendAsync(HttpMethod.Get, WishlistUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Post, ItemsUrl, body: new AddWishlistItemRequest(id)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Delete, $"{ItemsUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Post, $"{ItemsUrl}/{id}/move-to-cart")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AddItem_Twice_IsIdempotentAndCreatesSingleRow()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin), price: 120_000, discountPrice: 80_000);
        var customer = await SignUpCustomerAsync();

        await AddAsync(customer, book.Id);
        await AddAsync(customer, book.Id);

        (await Db.WishlistItems.AsNoTracking().CountAsync()).Should().Be(1);
        var item = (await ListAsync(customer)).Items.Should().ContainSingle().Subject;
        item.BookId.Should().Be(book.Id);
        item.SellingPrice.Should().Be(80_000);
        item.IsAvailable.Should().BeTrue();
        item.Authors.Should().ContainSingle();
    }

    [Fact]
    public async Task AddItem_ConcurrentSameBook_AllSucceedWithSingleRow()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin));
        var customer = await SignUpCustomerAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            SendAsync(HttpMethod.Post, ItemsUrl, customer, new AddWishlistItemRequest(book.Id))));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NoContent);
        (await Db.WishlistItems.AsNoTracking().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task AddItem_DeletedOrUnknownBook_Returns404()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin));
        await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin);
        var customer = await SignUpCustomerAsync();

        (await SendAsync(HttpMethod.Post, ItemsUrl, customer, new AddWishlistItemRequest(book.Id)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, ItemsUrl, customer, new AddWishlistItemRequest(Guid.NewGuid())))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, ItemsUrl, customer, new AddWishlistItemRequest(Guid.Empty)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_PaginatesNewestFirstAndOnlyReturnsOwnItems()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var first = await CreateBookAsync(admin, refs, "Sách A");
        var second = await CreateBookAsync(admin, refs, "Sách B");
        var third = await CreateBookAsync(admin, refs, "Sách C");
        var an = await SignUpCustomerAsync("an@example.com");
        var binh = await SignUpCustomerAsync("binh@example.com");

        foreach (var book in new[] { first, second, third })
        {
            await AddAsync(an, book.Id);
            Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        }
        await AddAsync(binh, first.Id);

        var page1 = await ListAsync(an, "?page=1&pageSize=2");
        page1.TotalCount.Should().Be(3);
        page1.Items.Select(i => i.BookId).Should().Equal(third.Id, second.Id);
        var page2 = await ListAsync(an, "?page=2&pageSize=2");
        page2.Items.Select(i => i.BookId).Should().Equal(first.Id);

        (await ListAsync(binh)).Items.Should().ContainSingle();
        (await SendAsync(HttpMethod.Get, WishlistUrl + "?pageSize=101", an)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task List_BookDeletedAfterAdding_StillListedFlaggedUnavailable()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var kept = await CreateBookAsync(admin, refs, "Còn bán");
        var deleted = await CreateBookAsync(admin, refs, "Sẽ bị xóa");
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, kept.Id);
        await AddAsync(customer, deleted.Id);
        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{deleted.Id}", admin)).StatusCode
            .Should().Be(HttpStatusCode.NoContent);

        var result = await ListAsync(customer);

        result.Items.Should().HaveCount(2);
        var deletedItem = result.Items.Single(i => i.BookId == deleted.Id);
        deletedItem.IsDeleted.Should().BeTrue();
        deletedItem.IsAvailable.Should().BeFalse();
        deletedItem.Title.Should().Be("Sẽ bị xóa");
        deletedItem.Authors.Should().ContainSingle();
        result.Items.Single(i => i.BookId == kept.Id).IsAvailable.Should().BeTrue();
    }

    [Fact]
    public async Task List_DiscontinuedAndOutOfStock_AreFlagged()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var discontinued = await CreateBookAsync(admin, refs, "Ngừng bán", isDiscontinued: true);
        var outOfStock = await CreateBookAsync(admin, refs, "Hết hàng", stock: 0);
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, discontinued.Id);
        await AddAsync(customer, outOfStock.Id);

        var items = (await ListAsync(customer)).Items;

        var d = items.Single(i => i.BookId == discontinued.Id);
        d.IsDiscontinued.Should().BeTrue();
        d.IsAvailable.Should().BeFalse();
        var o = items.Single(i => i.BookId == outOfStock.Id);
        o.InStock.Should().BeFalse();
        o.IsAvailable.Should().BeFalse();
    }

    [Fact]
    public async Task RemoveItem_IsIdempotentAndOnlyAffectsCaller()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin));
        var an = await SignUpCustomerAsync("an@example.com");
        var binh = await SignUpCustomerAsync("binh@example.com");
        await AddAsync(an, book.Id);
        await AddAsync(binh, book.Id);

        (await SendAsync(HttpMethod.Delete, $"{ItemsUrl}/{book.Id}", an)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, $"{ItemsUrl}/{book.Id}", an)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, $"{ItemsUrl}/{Guid.NewGuid()}", an)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await ListAsync(an)).Items.Should().BeEmpty();
        (await ListAsync(binh)).Items.Should().ContainSingle();
    }

    [Fact]
    public async Task MoveToCart_ValidBook_RemovesFromWishlistAndAddsToCart()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin), discountPrice: 70_000, stock: 5);
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, book.Id);

        var response = await MoveAsync(customer, book.Id, new MoveToCartRequest(2));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var cart = (await response.Content.ReadFromJsonAsync<CartResponse>())!;
        var item = cart.Items.Should().ContainSingle().Subject;
        item.BookId.Should().Be(book.Id);
        item.Quantity.Should().Be(2);
        cart.Subtotal.Should().Be(140_000);
        (await ListAsync(customer)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task MoveToCart_WithoutBody_DefaultsToQuantityOne()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin));
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, book.Id);

        var response = await MoveAsync(customer, book.Id);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetCartAsync(customer)).Items.Should().ContainSingle().Which.Quantity.Should().Be(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task MoveToCart_InvalidQuantity_Returns400AndKeepsWishlistItem(int quantity)
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin));
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, book.Id);

        (await MoveAsync(customer, book.Id, new MoveToCartRequest(quantity))).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);

        (await ListAsync(customer)).Items.Should().ContainSingle();
    }

    [Fact]
    public async Task MoveToCart_OutOfStock_Returns409AndKeepsWishlistItem()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin), stock: 1);
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, book.Id);

        (await MoveAsync(customer, book.Id, new MoveToCartRequest(2))).StatusCode
            .Should().Be(HttpStatusCode.Conflict);

        (await ListAsync(customer)).Items.Should().ContainSingle();
        (await GetCartAsync(customer)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task MoveToCart_DiscontinuedBook_Returns422AndKeepsWishlistItem()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin), isDiscontinued: true);
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, book.Id);

        (await MoveAsync(customer, book.Id)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await ListAsync(customer)).Items.Should().ContainSingle();
        (await GetCartAsync(customer)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task MoveToCart_DeletedBook_Returns404AndKeepsWishlistItem()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin));
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, book.Id);
        await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin);

        (await MoveAsync(customer, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await ListAsync(customer)).Items.Should().ContainSingle();
        (await GetCartAsync(customer)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task MoveToCart_ItemNotInWishlist_Returns404()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin));
        var an = await SignUpCustomerAsync("an@example.com");
        var binh = await SignUpCustomerAsync("binh@example.com");
        await AddAsync(an, book.Id);

        (await MoveAsync(binh, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await ListAsync(an)).Items.Should().ContainSingle();
        (await GetCartAsync(binh)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task MoveToCart_Repeated_DoesNotChangeCartQuantity()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin), stock: 10);
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, book.Id);
        (await MoveAsync(customer, book.Id, new MoveToCartRequest(2))).StatusCode.Should().Be(HttpStatusCode.OK);

        // Thêm lại vào wishlist rồi chuyển lần nữa (mô phỏng retry): giỏ đã có sách nên số lượng giữ nguyên.
        await AddAsync(customer, book.Id);
        var again = await MoveAsync(customer, book.Id, new MoveToCartRequest(2));

        again.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetCartAsync(customer)).Items.Should().ContainSingle().Which.Quantity.Should().Be(2);
        (await ListAsync(customer)).Items.Should().BeEmpty();

        // Chuyển khi wishlist đã trống: 404 và giỏ không đổi.
        (await MoveAsync(customer, book.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GetCartAsync(customer)).Items.Should().ContainSingle().Which.Quantity.Should().Be(2);
    }

    [Fact]
    public async Task MoveToCart_ConcurrentSameItem_LeavesOneCartRowAndNoWishlistRow()
    {
        var admin = await LoginAsAdminAsync();
        var book = await CreateBookAsync(admin, await CreateRefsAsync(admin), stock: 10);
        var customer = await SignUpCustomerAsync();
        await AddAsync(customer, book.Id);

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => MoveAsync(customer, book.Id)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK || r.StatusCode == HttpStatusCode.NotFound);
        responses.Should().Contain(r => r.StatusCode == HttpStatusCode.OK);
        var cartRows = await Db.CartItems.AsNoTracking().Where(i => i.BookId == book.Id).ToListAsync();
        cartRows.Should().ContainSingle().Which.Quantity.Should().Be(1);
        (await Db.WishlistItems.AsNoTracking().CountAsync()).Should().Be(0);
    }
}
