using System.Data.Common;
using BookStore.Application.Common.Exceptions;
using BookStore.Application.Common.Interfaces;
using BookStore.Application.Common.Models;
using BookStore.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace BookStore.Application.Addresses;

public class AddressService(IAppDbContext db, ICurrentUser currentUser, IClock clock) : IAddressService
{
    private const string UniqueViolation = "23505";
    private const string RaceMessage = "Địa chỉ mặc định vừa được thay đổi bởi một yêu cầu khác, vui lòng thử lại.";

    public async Task<PagedResult<AddressResponse>> ListAsync(AddressListQuery query, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        var addresses = db.Addresses.AsNoTracking().Where(a => a.UserId == userId);

        var total = await addresses.CountAsync(cancellationToken);
        var items = await addresses
            .OrderByDescending(a => a.IsDefault).ThenByDescending(a => a.CreatedAt).ThenBy(a => a.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(a => new AddressResponse(
                a.Id, a.ReceiverName, a.Phone, a.Province, a.District, a.Ward, a.Street, a.IsDefault, a.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<AddressResponse>(items, query.Page, query.PageSize, total);
    }

    public async Task<AddressResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        return await db.Addresses.AsNoTracking()
                   .Where(a => a.Id == id && a.UserId == userId)
                   .Select(a => new AddressResponse(
                       a.Id, a.ReceiverName, a.Phone, a.Province, a.District, a.Ward, a.Street, a.IsDefault, a.CreatedAt))
                   .SingleOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException("Không tìm thấy địa chỉ.");
    }

    public Task<AddressResponse> CreateAsync(AddressRequest request, CancellationToken cancellationToken) =>
        InTransactionAsync(async () =>
        {
            var userId = RequireUserId();
            var hasAny = await db.Addresses.AnyAsync(a => a.UserId == userId, cancellationToken);
            var makeDefault = request.IsDefault || !hasAny;
            if (makeDefault)
                await ClearCurrentDefaultAsync(userId, exceptId: null, cancellationToken);

            var address = Address.Create(
                userId, request.ReceiverName, request.Phone, request.Province, request.District,
                request.Ward, request.Street, makeDefault, clock.UtcNow);
            db.Addresses.Add(address);
            await db.SaveChangesAsync(cancellationToken);
            return ToResponse(address);
        }, cancellationToken);

    public Task<AddressResponse> UpdateAsync(Guid id, AddressRequest request, CancellationToken cancellationToken) =>
        InTransactionAsync(async () =>
        {
            var address = await FindOwnedAsync(id, cancellationToken);
            address.Update(request.ReceiverName, request.Phone, request.Province, request.District, request.Ward, request.Street);
            if (request.IsDefault && !address.IsDefault)
            {
                await ClearCurrentDefaultAsync(address.UserId, address.Id, cancellationToken);
                address.MakeDefault();
            }
            await db.SaveChangesAsync(cancellationToken);
            return ToResponse(address);
        }, cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        InTransactionAsync(async () =>
        {
            var address = await FindOwnedAsync(id, cancellationToken);
            db.Addresses.Remove(address);
            await db.SaveChangesAsync(cancellationToken);

            if (address.IsDefault)
            {
                var next = await db.Addresses
                    .Where(a => a.UserId == address.UserId)
                    .OrderByDescending(a => a.CreatedAt).ThenBy(a => a.Id)
                    .FirstOrDefaultAsync(cancellationToken);
                if (next is not null)
                {
                    next.MakeDefault();
                    await db.SaveChangesAsync(cancellationToken);
                }
            }
            return true;
        }, cancellationToken);

    public Task SetDefaultAsync(Guid id, CancellationToken cancellationToken) =>
        InTransactionAsync(async () =>
        {
            var address = await FindOwnedAsync(id, cancellationToken);
            if (address.IsDefault)
                return true;

            await ClearCurrentDefaultAsync(address.UserId, address.Id, cancellationToken);
            address.MakeDefault();
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    // Phải lưu việc bỏ mặc định cũ TRƯỚC khi đặt mặc định mới, nếu không unique index một phần sẽ báo trùng.
    private async Task ClearCurrentDefaultAsync(Guid userId, Guid? exceptId, CancellationToken cancellationToken)
    {
        var current = await db.Addresses
            .Where(a => a.UserId == userId && a.IsDefault && a.Id != exceptId)
            .ToListAsync(cancellationToken);
        if (current.Count == 0)
            return;

        foreach (var a in current)
            a.ClearDefault();
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Chạy trong một transaction; unique index bắt race nên đổi lỗi trùng thành 409 thay vì 500.</summary>
    private async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await work();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateException ex) when (ex.InnerException is DbException { SqlState: UniqueViolation })
        {
            throw new ConflictException(RaceMessage);
        }
    }

    private async Task<Address> FindOwnedAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();
        // Lọc theo UserId nên địa chỉ của người khác và địa chỉ không tồn tại đều là 404.
        return await db.Addresses.SingleOrDefaultAsync(a => a.Id == id && a.UserId == userId, cancellationToken)
               ?? throw new NotFoundException("Không tìm thấy địa chỉ.");
    }

    private Guid RequireUserId() => currentUser.UserId ?? throw new UnauthorizedException("Chưa đăng nhập.");

    private static AddressResponse ToResponse(Address a) =>
        new(a.Id, a.ReceiverName, a.Phone, a.Province, a.District, a.Ward, a.Street, a.IsDefault, a.CreatedAt);
}
