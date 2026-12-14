using BookStore.Application.Common.Exceptions;
using BookStore.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.IntegrationTests.ErrorHandling;

[ApiController]
[Route("test/throw")]
public class ThrowingController : ControllerBase
{
    [HttpGet("{kind}")]
    public IActionResult Throw(string kind) => throw (kind switch
    {
        "notfound" => new NotFoundException("Sách không tồn tại."),
        "conflict" => new ConflictException("Hết hàng."),
        "forbidden" => new ForbiddenException("Không đủ quyền."),
        "rule" => new BusinessRuleException("Đơn không thể hủy."),
        "domain" => new DomainException("Chuyển trạng thái sai."),
        "validation" => new ValidationException(new Dictionary<string, string[]> { ["email"] = ["Email không hợp lệ."] }),
        _ => new InvalidOperationException("SECRET-INTERNAL-DETAIL connection string xyz"),
    });
}
