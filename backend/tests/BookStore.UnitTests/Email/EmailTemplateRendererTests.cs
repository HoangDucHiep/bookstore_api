using BookStore.Infrastructure.Email;
using FluentAssertions;

namespace BookStore.UnitTests.Email;

public class EmailTemplateRendererTests
{
    private readonly EmailTemplateRenderer _renderer = new();

    [Fact]
    public void Render_UserData_IsHtmlEncoded()
    {
        var html = _renderer.Render("generic", new Dictionary<string, string>
        {
            ["Title"] = "<script>alert(1)</script>",
            ["Message"] = "Tom & \"Jerry\" <b>bold</b>",
        });

        html.Should().NotContain("<script>").And.NotContain("<b>bold</b>");
        html.Should().Contain("&lt;script&gt;alert(1)&lt;/script&gt;");
        html.Should().Contain("Tom &amp; &quot;Jerry&quot; &lt;b&gt;bold&lt;/b&gt;");
    }

    [Fact]
    public void Render_MissingPlaceholderValue_Throws()
    {
        var act = () => _renderer.Render("generic", new Dictionary<string, string> { ["Title"] = "x" });

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Render_UnknownTemplate_Throws()
    {
        var act = () => _renderer.Render("nope", new Dictionary<string, string>());

        act.Should().Throw<InvalidOperationException>();
    }
}
