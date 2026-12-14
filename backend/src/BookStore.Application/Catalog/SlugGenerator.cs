using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BookStore.Application.Catalog;

public static partial class SlugGenerator
{
    public static string FromName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";

        // FormD tách dấu thanh/mũ khỏi chữ cái, riêng 'đ'/'Đ' không tách được nên phải đổi tay trước.
        var replaced = name.Trim().Replace('đ', 'd').Replace('Đ', 'd').Normalize(NormalizationForm.FormD);
        var ascii = new StringBuilder(replaced.Length);
        foreach (var ch in replaced)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                ascii.Append(char.ToLowerInvariant(ch));
        }

        return NonSlugChars().Replace(ascii.ToString(), "-").Trim('-');
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugChars();
}
