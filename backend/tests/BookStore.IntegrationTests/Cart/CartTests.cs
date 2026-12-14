using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using BookStore.Application.Carts;
using BookStore.Application.Catalog.Authors;
using BookStore.Application.Catalog.Books;
using BookStore.Application.Catalog.Categories;
using BookStore.Application.Catalog.Publishers;
using BookStore.Domain.Shopping;
using BookStore.IntegrationTests.Catalog;
using BookStore.IntegrationTests.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace BookStore.IntegrationTests.Carts;

[Collection(PostgresCollection.Name)]
public class CartTests(PostgresFixture postgres) : CatalogApiTestBase(postgres)
{
    private const string CartUrl = "/api/v1/cart";
    private const string CartItemsUrl = "/api/v1/cart/items";

    private sealed record CatalogRefs(Guid CategoryId, Guid PublisherId, Guid AuthorId);

    private async Task<T> CreateCatalogEntityAsync<T>(string url, string adminToken, object body)
    {
        var response = await SendAsync(HttpMethod.Post, url, adminToken, body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<CatalogRefs> CreateRefsAsync(string adminToken)
    {
        var category = await CreateCatalogEntityAsync<CategoryResponse>(
            "/api/v1/admin/categories", adminToken, new CategoryRequest("Văn học"));
        var publisher = await CreateCatalogEntityAsync<PublisherResponse>(
            "/api/v1/admin/publishers", adminToken, new PublisherRequest("NXB Trẻ"));
        var author = await CreateCatalogEntityAsync<AuthorResponse>(
            "/api/v1/admin/authors", adminToken, new AuthorRequest("Nguyễn Nhật Ánh"));
        return new CatalogRefs(category.Id, publisher.Id, author.Id);
    }

    private Task<BookDetailResponse> CreateBookAsync(
        string adminToken,
        CatalogRefs refs,
        string title = "Dế Mèn Phiêu Lưu Ký",
        decimal price = 100_000,
        decimal? discountPrice = null,
        int stock = 10,
        bool isDiscontinued = false) =>
        CreateCatalogEntityAsync<BookDetailResponse>(
            "/api/v1/admin/books",
            adminToken,
            new BookRequest(title, null, null, "Mô tả", price, discountPrice, stock, 2020, 200,
                refs.CategoryId, refs.PublisherId, [refs.AuthorId], isDiscontinued));

    private async Task<CartResponse> GetCartAsync(string token)
    {
        var response = await SendAsync(HttpMethod.Get, CartUrl, token);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<CartResponse>())!;
    }

    [Fact]
    public async Task Endpoints_WithoutToken_Return401()
    {
        var id = Guid.NewGuid();
        (await SendAsync(HttpMethod.Get, CartUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Post, CartItemsUrl, body: new AddCartItemRequest(id, 1)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Put, $"{CartItemsUrl}/{id}", body: new UpdateCartItemRequest(1)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Delete, $"{CartItemsUrl}/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(HttpMethod.Delete, CartUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetCart_WhenEmpty_ReturnsEmptyCartWithZeroSubtotal()
    {
        var customer = await SignUpCustomerAsync();

        var cart = await GetCartAsync(customer);

        cart.Items.Should().BeEmpty();
        cart.Subtotal.Should().Be(0);
        cart.TotalQuantity.Should().Be(0);
        cart.HasInvalidItems.Should().BeFalse();
    }

    [Fact]
    public async Task AddItem_ValidBooks_UsesSellingPriceForSubtotalAndDoesNotReserveStock()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var plainBook = await CreateBookAsync(admin, refs, "Sách thường", price: 100_000, discountPrice: null, stock: 5);
        var discountedBook = await CreateBookAsync(admin, refs, "Sách giảm giá", price: 120_000, discountPrice: 75_000, stock: 5);
        var customer = await SignUpCustomerAsync();

        var firstResponse = await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(plainBook.Id, 2));
        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var secondResponse = await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(discountedBook.Id, 3));
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var cart = (await secondResponse.Content.ReadFromJsonAsync<CartResponse>())!;
        cart.Items.Should().HaveCount(2);
        cart.Subtotal.Should().Be(2 * 100_000 + 3 * 75_000);
        cart.TotalQuantity.Should().Be(5);
        cart.HasInvalidItems.Should().BeFalse();

        // Giỏ hàng không giữ chỗ tồn kho: Stock của sách vẫn giữ nguyên.
        var storedPlain = await Db.Books.AsNoTracking().SingleAsync(b => b.Id == plainBook.Id);
        var storedDiscounted = await Db.Books.AsNoTracking().SingleAsync(b => b.Id == discountedBook.Id);
        storedPlain.Stock.Should().Be(5);
        storedDiscounted.Stock.Should().Be(5);
    }

    [Fact]
    public async Task AddItem_SameBookTwice_IncrementsQuantity()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, stock: 5);
        var customer = await SignUpCustomerAsync();

        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 2));
        var second = await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 3));

        second.StatusCode.Should().Be(HttpStatusCode.OK);
        var cart = (await second.Content.ReadFromJsonAsync<CartResponse>())!;
        var item = cart.Items.Should().ContainSingle().Subject;
        item.BookId.Should().Be(book.Id);
        item.Quantity.Should().Be(5);
        item.IsValid.Should().BeTrue();
        item.InvalidReason.Should().BeNull();
    }

    [Fact]
    public async Task AddItem_ExceedingStock_Returns409AndDoesNotModifyCart()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, stock: 3);
        var customer = await SignUpCustomerAsync();

        var initialExceed = await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 4));
        initialExceed.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 2));
        var cumulativeExceed = await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 2));
        cumulativeExceed.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var cart = await GetCartAsync(customer);
        cart.Items.Should().ContainSingle().Which.Quantity.Should().Be(2);
    }

    [Fact]
    public async Task AddItem_DiscontinuedBook_Returns422()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, isDiscontinued: true);
        var customer = await SignUpCustomerAsync();

        var response = await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 1));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await GetCartAsync(customer)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task AddItem_DeletedOrUnknownBook_Returns404()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs);
        await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{book.Id}", admin);
        var customer = await SignUpCustomerAsync();

        (await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 1)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(Guid.NewGuid(), 1)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AddItem_ConcurrentSameBook_DoesNotCreateDuplicateRowsAndRespectsStock()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, stock: 3);
        var customer = await SignUpCustomerAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 1))));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(3);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(3);

        var items = await Db.CartItems.AsNoTracking().Where(i => i.BookId == book.Id).ToListAsync();
        items.Should().ContainSingle().Which.Quantity.Should().Be(3);
    }

    [Fact]
    public async Task AddItem_ConcurrentFirstAddsDifferentBooks_CreatesSingleCartWithBothItems()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book1 = await CreateBookAsync(admin, refs, "Sách 1", stock: 5);
        var book2 = await CreateBookAsync(admin, refs, "Sách 2", stock: 5);
        var customer = await SignUpCustomerAsync();

        var responses = await Task.WhenAll(
            SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book1.Id, 1)),
            SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book2.Id, 2)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        (await Db.Carts.AsNoTracking().CountAsync()).Should().Be(1);
        var cart = await GetCartAsync(customer);
        cart.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetCart_DiscontinuedBookAfterAdding_MarksInvalidAndExcludesFromSubtotal()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var validBook = await CreateBookAsync(admin, refs, "Sách còn bán", price: 100_000, stock: 5);
        var targetBook = await CreateBookAsync(admin, refs, "Sách sắp ngừng bán", price: 200_000, stock: 5);
        var customer = await SignUpCustomerAsync();

        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(validBook.Id, 1));
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(targetBook.Id, 2));

        // Admin đánh dấu sách ngừng bán sau khi khách đã thêm vào giỏ.
        var updateBook = new BookRequest(
            targetBook.Title, targetBook.Slug, targetBook.Isbn, targetBook.Description,
            targetBook.Price, targetBook.DiscountPrice, targetBook.Stock, targetBook.PublishedYear,
            targetBook.Pages, refs.CategoryId, refs.PublisherId, [refs.AuthorId], true);
        (await SendAsync(HttpMethod.Put, $"/api/v1/admin/books/{targetBook.Id}", admin, updateBook))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var cart = await GetCartAsync(customer);
        cart.Items.Should().HaveCount(2);
        cart.HasInvalidItems.Should().BeTrue();
        cart.Subtotal.Should().Be(100_000);
        cart.TotalQuantity.Should().Be(1);

        var discontinuedItem = cart.Items.Single(i => i.BookId == targetBook.Id);
        discontinuedItem.IsValid.Should().BeFalse();
        discontinuedItem.InvalidReason.Should().Be(CartItemInvalidReasons.Discontinued);
    }

    [Fact]
    public async Task GetCart_DeletedBookAfterAdding_StillReturnsItemWithAuthors_MarksDeletedAndExcludesFromSubtotal()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var validBook = await CreateBookAsync(admin, refs, "Sách còn bán", price: 100_000, stock: 5);
        var deletedBook = await CreateBookAsync(admin, refs, "Sách sắp bị xóa", price: 150_000, stock: 5);
        var customer = await SignUpCustomerAsync();

        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(validBook.Id, 2));
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(deletedBook.Id, 1));

        (await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{deletedBook.Id}", admin))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cart = await GetCartAsync(customer);
        cart.Items.Should().HaveCount(2);
        cart.HasInvalidItems.Should().BeTrue();
        cart.Subtotal.Should().Be(200_000);
        cart.TotalQuantity.Should().Be(2);

        var deletedItem = cart.Items.Single(i => i.BookId == deletedBook.Id);
        deletedItem.Title.Should().Be("Sách sắp bị xóa");
        deletedItem.Authors.Should().ContainSingle().Which.Id.Should().Be(refs.AuthorId);
        deletedItem.IsValid.Should().BeFalse();
        deletedItem.InvalidReason.Should().Be(CartItemInvalidReasons.Deleted);
    }

    [Fact]
    public async Task GetCart_StockDropsBelowQuantity_MarksExceedsStockAndExcludesFromSubtotal()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var validBook = await CreateBookAsync(admin, refs, "Sách đủ kho", price: 80_000, stock: 5);
        var lowStockBook = await CreateBookAsync(admin, refs, "Sách giảm kho", price: 120_000, stock: 5);
        var customer = await SignUpCustomerAsync();

        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(validBook.Id, 1));
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(lowStockBook.Id, 4));

        var updateBook = new BookRequest(
            lowStockBook.Title, lowStockBook.Slug, lowStockBook.Isbn, lowStockBook.Description,
            lowStockBook.Price, lowStockBook.DiscountPrice, 2, lowStockBook.PublishedYear,
            lowStockBook.Pages, refs.CategoryId, refs.PublisherId, [refs.AuthorId], false);
        (await SendAsync(HttpMethod.Put, $"/api/v1/admin/books/{lowStockBook.Id}", admin, updateBook))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var cart = await GetCartAsync(customer);
        cart.HasInvalidItems.Should().BeTrue();
        cart.Subtotal.Should().Be(80_000);
        cart.TotalQuantity.Should().Be(1);

        var invalidItem = cart.Items.Single(i => i.BookId == lowStockBook.Id);
        invalidItem.IsValid.Should().BeFalse();
        invalidItem.InvalidReason.Should().Be(CartItemInvalidReasons.ExceedsStock);
        invalidItem.Stock.Should().Be(2);
    }

    [Fact]
    public async Task UpdateItem_ValidQuantity_UpdatesQuantityAndSubtotal()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, price: 100_000, discountPrice: 60_000, stock: 5);
        var customer = await SignUpCustomerAsync();
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 2));

        var response = await SendAsync(HttpMethod.Put, $"{CartItemsUrl}/{book.Id}", customer, new UpdateCartItemRequest(4));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var cart = (await response.Content.ReadFromJsonAsync<CartResponse>())!;
        cart.Items.Should().ContainSingle().Which.Quantity.Should().Be(4);
        cart.Subtotal.Should().Be(4 * 60_000);
    }

    [Fact]
    public async Task UpdateItem_ExceedingStock_Returns409AndKeepsOriginalQuantity()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, stock: 3);
        var customer = await SignUpCustomerAsync();
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 2));

        var response = await SendAsync(HttpMethod.Put, $"{CartItemsUrl}/{book.Id}", customer, new UpdateCartItemRequest(4));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await GetCartAsync(customer)).Items.Should().ContainSingle().Which.Quantity.Should().Be(2);
    }

    [Fact]
    public async Task UpdateItem_DiscontinuedOrDeletedBook_Returns422()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var discontinuedBook = await CreateBookAsync(admin, refs, "Sách 1", stock: 5);
        var deletedBook = await CreateBookAsync(admin, refs, "Sách 2", stock: 5);
        var customer = await SignUpCustomerAsync();
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(discontinuedBook.Id, 1));
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(deletedBook.Id, 1));

        var updateBook = new BookRequest(
            discontinuedBook.Title, discontinuedBook.Slug, discontinuedBook.Isbn, discontinuedBook.Description,
            discontinuedBook.Price, discontinuedBook.DiscountPrice, discontinuedBook.Stock, discontinuedBook.PublishedYear,
            discontinuedBook.Pages, refs.CategoryId, refs.PublisherId, [refs.AuthorId], true);
        await SendAsync(HttpMethod.Put, $"/api/v1/admin/books/{discontinuedBook.Id}", admin, updateBook);
        await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{deletedBook.Id}", admin);

        (await SendAsync(HttpMethod.Put, $"{CartItemsUrl}/{discontinuedBook.Id}", customer, new UpdateCartItemRequest(2)))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await SendAsync(HttpMethod.Put, $"{CartItemsUrl}/{deletedBook.Id}", customer, new UpdateCartItemRequest(2)))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task UpdateAndRemoveItem_NotInOwnCartOrBelongsToOtherUser_Returns404()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, stock: 5);
        var an = await SignUpCustomerAsync("an@example.com");
        var binh = await SignUpCustomerAsync("binh@example.com");
        await SendAsync(HttpMethod.Post, CartItemsUrl, an, new AddCartItemRequest(book.Id, 2));

        (await SendAsync(HttpMethod.Put, $"{CartItemsUrl}/{book.Id}", binh, new UpdateCartItemRequest(1)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(HttpMethod.Delete, $"{CartItemsUrl}/{book.Id}", binh))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await GetCartAsync(an)).Items.Should().ContainSingle().Which.Quantity.Should().Be(2);
    }

    [Fact]
    public async Task RemoveItem_ValidOrDeletedBook_RemovesFromCart()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var validBook = await CreateBookAsync(admin, refs, "Sách còn", stock: 5);
        var deletedBook = await CreateBookAsync(admin, refs, "Sách xóa", stock: 5);
        var customer = await SignUpCustomerAsync();
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(validBook.Id, 1));
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(deletedBook.Id, 1));
        await SendAsync(HttpMethod.Delete, $"/api/v1/admin/books/{deletedBook.Id}", admin);

        var deleteDeleted = await SendAsync(HttpMethod.Delete, $"{CartItemsUrl}/{deletedBook.Id}", customer);
        deleteDeleted.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cart = await GetCartAsync(customer);
        cart.Items.Should().ContainSingle().Which.BookId.Should().Be(validBook.Id);
        cart.HasInvalidItems.Should().BeFalse();
    }

    [Fact]
    public async Task ClearCart_RemovesOnlyOwnItemsAndIsIdempotent()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, stock: 10);
        var an = await SignUpCustomerAsync("an@example.com");
        var binh = await SignUpCustomerAsync("binh@example.com");
        await SendAsync(HttpMethod.Post, CartItemsUrl, an, new AddCartItemRequest(book.Id, 2));
        await SendAsync(HttpMethod.Post, CartItemsUrl, binh, new AddCartItemRequest(book.Id, 3));

        (await SendAsync(HttpMethod.Delete, CartUrl, an)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, CartUrl, an)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await GetCartAsync(an)).Items.Should().BeEmpty();
        (await GetCartAsync(binh)).Items.Should().ContainSingle().Which.Quantity.Should().Be(3);
    }

    [Fact]
    public async Task AddAndUpdate_InvalidQuantities_Return400()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, stock: 10);
        var customer = await SignUpCustomerAsync();

        (await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(Guid.Empty, 1)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 0)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 100)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Put, $"{CartItemsUrl}/{book.Id}", customer, new UpdateCartItemRequest(0)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SendAsync(HttpMethod.Put, $"{CartItemsUrl}/{book.Id}", customer, new UpdateCartItemRequest(100)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Database_RejectsDuplicateCartItemForSameBook()
    {
        var admin = await LoginAsAdminAsync();
        var refs = await CreateRefsAsync(admin);
        var book = await CreateBookAsync(admin, refs, stock: 10);
        var customer = await SignUpCustomerAsync();
        await SendAsync(HttpMethod.Post, CartItemsUrl, customer, new AddCartItemRequest(book.Id, 1));

        var cartId = await Db.Carts.AsNoTracking().Select(c => c.Id).SingleAsync();
        Db.CartItems.Add(CartItem.Create(cartId, book.Id, 1, Clock.UtcNow));

        var act = () => Db.SaveChangesAsync();

        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        ex.Which.InnerException.Should().BeAssignableTo<DbException>().Which.SqlState.Should().Be("23505");
    }
}
