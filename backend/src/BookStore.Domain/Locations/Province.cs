namespace BookStore.Domain.Locations;

/// <summary>Tỉnh/thành phố (cấp 1 sau sáp nhập 07/2025). Dữ liệu tham chiếu, khóa chính là mã hành chính.</summary>
public class Province
{
    private Province() { }

    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";

    public static Province Create(string code, string name) => new() { Code = code, Name = name };

    public void Rename(string name) => Name = name;
}
