namespace BookStore.Application.Locations;

/// <summary>Tra cứu đơn vị hành chính (chỉ đọc, công khai).</summary>
public interface ILocationService
{
    Task<IReadOnlyList<LocationResponse>> ListProvincesAsync(CancellationToken cancellationToken);

    /// <summary>Phường/xã của một tỉnh; ném NotFoundException nếu không có tỉnh đó.</summary>
    Task<IReadOnlyList<LocationResponse>> ListWardsAsync(string provinceCode, CancellationToken cancellationToken);
}
