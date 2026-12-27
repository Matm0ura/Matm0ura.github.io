using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Matmoura.Shared;

/// <summary>Amounts in euros: how they are typed and how they are shown.</summary>
public static partial class Money
{
    public const decimal Max = 9_999_999;

    /// <summary>1,400.50. Whole amounts have no cents unless <paramref name="cents"/> is set.</summary>
    public static string Number(decimal amount, bool cents = false)
    {
        amount = Round(amount);
        return amount.ToString(cents || amount != decimal.Truncate(amount) ? "#,##0.00" : "#,##0", CultureInfo.InvariantCulture);
    }

    public static string Euro(decimal amount, bool cents = false) => (Round(amount) < 0 ? "−" : "") + "€" + Number(Math.Abs(amount), cents);

    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>Reads 1,400.50 as well as 1.400,50, with Western, Arabic or Persian digits. Null when there is no number in it.</summary>
    public static decimal? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var digits = new StringBuilder();
        foreach (var c in text)
        {
            if (char.IsDigit(c)) digits.Append((char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c)));
            else if (c is '.' or '٫') digits.Append('.');
            else if (c is ',' or '٬') digits.Append(',');
        }
        // One or two digits after the last separator are cents; everything before it is grouping.
        var match = Cents().Match(digits.ToString());
        var plain = match.Success ? $"{Whole(match.Groups[1].Value)}.{match.Groups[2].Value}" : Whole(digits.ToString());
        if (!digits.ToString().Any(char.IsDigit) || !decimal.TryParse(plain, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount > Max) return null;
        return text.TrimStart() is ['-' or '−', ..] ? -amount : amount;
    }

    private static string Whole(string text) => text.Replace(".", "").Replace(",", "") is { Length: > 0 } whole ? whole : "0";

    [GeneratedRegex(@"^(.*)[.,](\d{1,2})$")]
    private static partial Regex Cents();
}
