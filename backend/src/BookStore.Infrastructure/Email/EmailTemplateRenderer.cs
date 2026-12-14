using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

namespace BookStore.Infrastructure.Email;

/// <summary>Thay <c>{{Key}}</c> trong template HTML bằng dữ liệu đã HTML-encode.</summary>
public partial class EmailTemplateRenderer
{
    [GeneratedRegex(@"\{\{(\w+)\}\}")]
    private static partial Regex Placeholder();

    public string Render(string templateName, IReadOnlyDictionary<string, string> data)
    {
        var template = LoadTemplate(templateName);

        return Placeholder().Replace(template, match =>
        {
            var key = match.Groups[1].Value;
            if (!data.TryGetValue(key, out var value))
                throw new InvalidOperationException($"Template '{templateName}' thiếu giá trị cho '{key}'.");
            return WebUtility.HtmlEncode(value);
        });
    }

    private static string LoadTemplate(string templateName)
    {
        var assembly = typeof(EmailTemplateRenderer).Assembly;
        var resource = $"BookStore.Infrastructure.Email.Templates.{templateName}.html";
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Không tìm thấy email template '{templateName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
