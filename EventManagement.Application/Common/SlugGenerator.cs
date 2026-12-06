using System.Text.RegularExpressions;

namespace EventManagement.Application.Common;

internal static class SlugGenerator
{
    private static readonly Regex InvalidCharsRegex = new(@"[^a-z0-9\s-]", RegexOptions.Compiled);
    private static readonly Regex MultiDashRegex = new(@"-+", RegexOptions.Compiled);

    public static string ToSlug(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim().ToLowerInvariant();
        normalized = InvalidCharsRegex.Replace(normalized, string.Empty);
        normalized = normalized.Replace(' ', '-');
        normalized = MultiDashRegex.Replace(normalized, "-");
        return normalized.Trim('-');
    }
}
