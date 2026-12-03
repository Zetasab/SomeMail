using System.Text.RegularExpressions;

namespace SomeMail.Services;

public static partial class UnreadParser
{
    // Gmail agrupa miles según el idioma: "(1.234)", "(1,234)" o con espacio fino
    [GeneratedRegex(@"\((\d[\d.,  ]*)\)")]
    private static partial Regex CountRegex();

    public static int Parse(string? title)
    {
        if (string.IsNullOrEmpty(title))
        {
            return 0;
        }

        var match = CountRegex().Match(title);
        if (!match.Success)
        {
            return 0;
        }

        var digits = new string(match.Groups[1].Value.Where(char.IsAsciiDigit).ToArray());
        return int.TryParse(digits, out var count) ? count : 0;
    }
}
