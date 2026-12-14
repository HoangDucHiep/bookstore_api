using System.Xml.Linq;
using FluentAssertions;

namespace BookStore.UnitTests.Architecture;

/// <summary>
/// Đọc ProjectReference trong .csproj (không dựa vào assembly) để bắt cả tham chiếu thừa chưa dùng tới.
/// </summary>
public class DependencyRulesTests
{
    public static TheoryData<string, string[]> Rules => new()
    {
        { "src/BookStore.Domain", [] },
        { "src/BookStore.Application", ["BookStore.Domain"] },
        { "src/BookStore.Infrastructure", ["BookStore.Application"] },
        { "src/BookStore.Api", ["BookStore.Application", "BookStore.Infrastructure"] },
    };

    [Theory]
    [MemberData(nameof(Rules))]
    public void Project_ReferencesOnlyAllowedProjects(string projectDir, string[] allowed)
    {
        var name = Path.GetFileName(projectDir);
        var csproj = Path.Combine(FindRepoRoot(), projectDir, $"{name}.csproj");

        var referenced = XDocument.Load(csproj)
            .Descendants("ProjectReference")
            // Include dùng dấu '\' kiểu Windows; trên Linux (CI) phải đổi sang '/' thì Path mới tách đúng tên file.
            .Select(e => Path.GetFileNameWithoutExtension(((string)e.Attribute("Include")!).Replace('\\', '/')));

        referenced.Should().BeEquivalentTo(allowed);
    }

    [Fact]
    public void Domain_HasNoPackageReferences()
    {
        var csproj = Path.Combine(FindRepoRoot(), "src/BookStore.Domain/BookStore.Domain.csproj");

        XDocument.Load(csproj).Descendants("PackageReference").Should().BeEmpty();
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BookStore.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Không tìm thấy BookStore.slnx.");
    }
}
