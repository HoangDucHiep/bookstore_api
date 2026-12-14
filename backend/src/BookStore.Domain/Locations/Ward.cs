namespace BookStore.Domain.Locations;

/// <summary>Phường/xã/đặc khu (cấp 2 sau sáp nhập 07/2025, không còn quận/huyện). Thuộc đúng một tỉnh.</summary>
public class Ward
{
    private Ward() { }

    public string Code { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string ProvinceCode { get; private set; } = "";
    public Province? Province { get; private set; }

    public static Ward Create(string code, string name, string provinceCode) =>
        new() { Code = code, Name = name, ProvinceCode = provinceCode };

    public void Rename(string name) => Name = name;
}
