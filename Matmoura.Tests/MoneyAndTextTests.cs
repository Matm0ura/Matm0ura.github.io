using System.Reflection;
using Matmoura.Shared;

namespace Matmoura.Tests;

public class MoneyAndTextTests
{
    [Theory]
    [InlineData("12", 12)]
    [InlineData("12.5", 12.5)]
    [InlineData("1,400.50", 1400.50)]
    [InlineData("1.400,50", 1400.50)]
    [InlineData("1.400", 1400)]
    [InlineData("1,400", 1400)]
    [InlineData("€ 20", 20)]
    [InlineData(",50", 0.50)]
    [InlineData("-2,50", -2.50)]
    [InlineData("−3", -3)]
    [InlineData("١٢٫٥", 12.5)]
    [InlineData("١٬٤٠٠", 1400)]
    [InlineData("۱۲", 12)]
    public void Amounts_are_read_however_they_are_typed(string text, double expected) => Assert.Equal((decimal)expected, Money.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData(".")]
    [InlineData("99999999999999999999999999999999999")]
    public void Anything_else_is_no_amount(string? text) => Assert.Null(Money.Parse(text));

    [Fact]
    public void Amounts_are_shown_with_cents_only_when_needed()
    {
        Assert.Equal("€1,138", Money.Euro(1138));
        Assert.Equal("−€20.50", Money.Euro(-20.5m));
        Assert.Equal("€20.00", Money.Euro(20, cents: true));
        Assert.Equal("€0", Money.Euro(-0.001m));
    }

    /// <summary>Calls every text with sample values: none may be empty, and the two languages must differ.</summary>
    [Fact]
    public void Every_text_exists_in_both_languages()
    {
        string[] same = [nameof(Texts.Code)];
        foreach (var member in typeof(Texts).GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (Call(member, new Texts(false)) is not { } english) continue;
            var arabic = Call(member, new Texts(true))!;
            Assert.False(string.IsNullOrWhiteSpace(english), member.Name);
            Assert.False(string.IsNullOrWhiteSpace(arabic), member.Name);
            if (same.Contains(member.Name) || member.Name is nameof(Texts.Euro) or nameof(Texts.Percent)) continue;
            Assert.NotEqual(english, arabic);
            Assert.DoesNotContain(english, c => c is >= '\u0600' and <= '\u06FF');
            Assert.Contains(arabic, c => c is >= '\u0600' and <= '\u06FF');
        }

        static string? Call(MemberInfo member, Texts t) => member switch
        {
            PropertyInfo p when p.PropertyType == typeof(string) => (string)p.GetValue(t)!,
            MethodInfo { IsSpecialName: false } m when m.ReturnType == typeof(string) && m.GetParameters().All(p => p.ParameterType != typeof(Planner)) =>
                (string)m.Invoke(t, m.GetParameters().Select(p => Sample(p.ParameterType)).ToArray())!,
            _ => null
        };

        static object Sample(Type type) =>
            type == typeof(string) ? "X" : type == typeof(int) ? 5 : type == typeof(decimal) ? 5m : type == typeof(bool) ? true
            : type == typeof(DateOnly) ? new DateOnly(2026, 12, 27) : type == typeof(Month) ? new Month(2026, 12) : Enum.GetValues(type).GetValue(0)!;
    }

    [Fact]
    public void Arabic_keeps_names_and_amounts_apart_and_counts_correctly()
    {
        var t = new Texts(true);
        Assert.Equal("المتبقي في \u2068كانون الأول\u2069", t.LeftIn(t.Name(new Month(2026, 12))));
        Assert.Equal("منتجان", t.Products(2));
        Assert.Equal("3 منتجات", t.Products(3));
        Assert.Equal("11 منتجاً", t.Products(11));
        Assert.Contains("يومين", t.Late(2, "x"));
    }

    [Fact]
    public void Bills_say_when_they_are_due()
    {
        var t = new Texts(false);
        var today = new DateOnly(2026, 12, 27);
        string Text(int day, bool paid = false)
        {
            var month = new Month(2026, 12);
            var bill = new Bill { Name = "x", Price = 1, Day = day, From = month, Paid = paid ? new Dictionary<Month, Month> { [month] = month } : [] };
            var planner = new Planner(new Plan { Month = month, Bills = [bill] }, today);
            return t.DueText(planner.BillsIn(0)[0], planner);
        }
        Assert.Equal("Due today", Text(27));
        Assert.Equal("Due tomorrow, 28 December", Text(28));
        Assert.Equal("Due in 3 days, 30 December", Text(30));
        Assert.Equal("Due 31 December", Text(31));
        Assert.Equal("1 day late, was due 26 December", Text(26));
        Assert.Equal("Paid, was due 1 December", Text(1, paid: true));
    }
}
