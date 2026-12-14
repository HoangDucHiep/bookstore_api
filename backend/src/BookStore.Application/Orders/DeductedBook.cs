namespace BookStore.Application.Orders;

/// <summary>Cột trả về từ câu UPDATE trừ kho (RETURNING); không phải entity.</summary>
public record DeductedBook(string Title, decimal Price, decimal? DiscountPrice);
