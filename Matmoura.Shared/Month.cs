using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Matmoura.Shared;

/// <summary>A calendar month, saved as "2026-12".</summary>
[JsonConverter(typeof(MonthJson))]
public readonly record struct Month(int Year, int Number) : IComparable<Month>
{
    public static Month Of(DateOnly date) => new(date.Year, date.Month);

    public int Days => DateTime.DaysInMonth(Year, Number);
    public DateOnly First => new(Year, Number, 1);
    public DateOnly Last => new(Year, Number, Days);

    /// <summary>The given day, or the last one in shorter months.</summary>
    public DateOnly Day(int day) => new(Year, Number, Math.Min(day, Days));

    public Month Add(int months) => Of(First.AddMonths(months));

    /// <summary>How many months this one is after <paramref name="other"/>.</summary>
    public int Since(Month other) => (Year - other.Year) * 12 + Number - other.Number;

    public int CompareTo(Month other) => Since(other);
    public static bool operator <(Month a, Month b) => a.CompareTo(b) < 0;
    public static bool operator >(Month a, Month b) => a.CompareTo(b) > 0;
    public static bool operator <=(Month a, Month b) => a.CompareTo(b) <= 0;
    public static bool operator >=(Month a, Month b) => a.CompareTo(b) >= 0;

    public override string ToString() => $"{Year:0000}-{Number:00}";

    public static Month Parse(string? text) =>
        DateOnly.TryParseExact(text + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? Of(date)
            : throw new JsonException($"'{text}' is not a month.");
}

/// <summary>Also lets a month be the key of a dictionary.</summary>
public sealed class MonthJson : JsonConverter<Month>
{
    public override Month Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => Month.Parse(reader.GetString());
    public override void Write(Utf8JsonWriter writer, Month value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
    public override Month ReadAsPropertyName(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => Month.Parse(reader.GetString());
    public override void WriteAsPropertyName(Utf8JsonWriter writer, Month value, JsonSerializerOptions options) => writer.WritePropertyName(value.ToString());
}
