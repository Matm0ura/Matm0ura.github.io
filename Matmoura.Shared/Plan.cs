using System.Text.Json;
using System.Text.Json.Serialization;

namespace Matmoura.Shared;

/// <summary>
/// Everything the user has planned. Nothing in it is ever changed in place: a change makes a new plan, so Undo is
/// simply the plan from before and a suggestion can be tried out without touching the real one.
/// </summary>
public sealed record Plan
{
    /// <summary>The month the plan was last brought up to date for (see <see cref="Planner.MoveTo"/>).</summary>
    public required Month Month { get; init; }

    /// <summary>What was left (or missing) when <see cref="Month"/> began.</summary>
    public decimal Start { get; init; }

    /// <summary>Set when the app was not opened for a whole month, so nobody knows what is left from before.</summary>
    public bool StartUnknown { get; init; }

    public decimal Salary { get; init; }

    /// <summary>Planned for groceries each month.</summary>
    public decimal Food { get; init; }

    /// <summary>Put aside in each month. Nothing in a month that is missing.</summary>
    public IReadOnlyDictionary<Month, decimal>? Saved { get; init; }

    /// <summary>One amount for all months, as in older plans. <see cref="FromJson"/> turns it into <see cref="Saved"/>.</summary>
    [JsonPropertyName("savings")] public decimal? SavedEachMonth { get; init; }

    public IReadOnlyList<Bill> Bills { get; init; } = [];
    public IReadOnlyList<Item> Items { get; init; } = [];
    public IReadOnlyList<Receipt> Receipts { get; init; } = [];

    /// <summary>Suggestions answered with "Not now". They may come back next month.</summary>
    public IReadOnlyList<string> Hidden { get; init; } = [];

    /// <summary>Receipt photos read with Gemini this month.</summary>
    public int Photos { get; init; }

    public decimal SavedIn(Month month) => Saved is not null && Saved.TryGetValue(month, out var amount) ? amount : 0;

    public string ToJson() => JsonSerializer.Serialize(this, PlanJson.Default.Plan);

    /// <summary>Null when the text is not a saved plan.</summary>
    public static Plan? FromJson(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return JsonSerializer.Deserialize(text, PlanJson.Default.Plan) is { } plan && plan.IsWhole ? plan.WithSavingsByMonth() : null; }
        catch (JsonException) { return null; }
    }

    /// <summary>The two months that were planned with the one amount keep it.</summary>
    private Plan WithSavingsByMonth() => SavedEachMonth is not { } amount ? this : this with
    {
        SavedEachMonth = null,
        Saved = Saved ?? (amount > 0 ? new Dictionary<Month, decimal> { [Month] = amount, [Month.Add(1)] = amount } : null)
    };

    // A backup file can be edited by hand, so nothing may be missing or out of range.
    private bool IsWhole =>
        Bills is not null && Items is not null && Receipts is not null && Hidden is not null
        && Bills.All(b => b is { Id: not null, Name: not null, Paid: not null, Day: >= 1 and <= 31 })
        && Items.All(i => i is { Id: not null, Name: not null, Store: not null })
        && Receipts.All(r => r is { Id: not null, Store: not null, Lines: not null } && r.Lines.All(l => l?.Name is not null));
}

public sealed record Bill
{
    public string Id { get; init; } = NewId();
    public required string Name { get; init; }
    public required decimal Price { get; init; }

    /// <summary>Day of the month it has to be paid by.</summary>
    public required int Day { get; init; }

    /// <summary>The first month it is due, or the only one.</summary>
    public required Month From { get; init; }
    public bool Once { get; init; }

    /// <summary>The last month it is due, for a monthly bill deleted after it was paid.</summary>
    public Month? Until { get; init; }

    /// <summary>The months it was paid for, each with the month in which that happened.</summary>
    public IReadOnlyDictionary<Month, Month> Paid { get; init; } = new Dictionary<Month, Month>();

    /// <summary>What it was in months paid before <see cref="Price"/> changed. Null when it never did, as in older plans.</summary>
    public IReadOnlyDictionary<Month, decimal>? OldPrices { get; init; }

    public decimal PriceIn(Month month) => OldPrices is not null && OldPrices.TryGetValue(month, out var old) ? old : Price;

    internal static string NewId() => Guid.NewGuid().ToString("N");
}

/// <summary>Something to buy.</summary>
public sealed record Item
{
    public string Id { get; init; } = Bill.NewId();
    public required string Name { get; init; }
    public required decimal Price { get; init; }
    public string Store { get; init; } = "";
    public required Month When { get; init; }
    public bool Bought { get; init; }
}

public sealed record Receipt
{
    public string Id { get; init; } = Bill.NewId();
    public string Store { get; init; } = "";
    public required DateOnly Date { get; init; }
    public IReadOnlyList<Line> Lines { get; init; } = [];

    [JsonIgnore] public decimal Total => Lines.Sum(l => l.Price);
}

public sealed record Line(string Name, decimal Price, Category Cat);

/// <summary>Grocery categories, in the order they sit around the ring.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Category>))]
public enum Category
{
    [JsonStringEnumMemberName("dairy")] Dairy,
    [JsonStringEnumMemberName("meat")] Meat,
    [JsonStringEnumMemberName("veg")] Veg,
    [JsonStringEnumMemberName("bread")] Bread,
    [JsonStringEnumMemberName("snacks")] Snacks,
    [JsonStringEnumMemberName("ready")] Ready,
    [JsonStringEnumMemberName("out")] Out,
    [JsonStringEnumMemberName("home")] Home,
    [JsonStringEnumMemberName("other")] Other
}

/// <summary>What the backup file holds. The Gemini key is never part of it.</summary>
public sealed record Backup(string App, int Format, Plan Plan)
{
    public const string AppName = "Matmoura";

    public static string Write(Plan plan) => JsonSerializer.Serialize(new Backup(AppName, 1, plan), PlanJson.Default.Backup);

    /// <summary>Null when the file is not a backup of this app.</summary>
    public static Plan? Read(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, PlanJson.Default.Backup) is { App: AppName, Format: 1, Plan: { } plan }
                ? Plan.FromJson(plan.ToJson())
                : null;
        }
        catch (Exception e) when (e is JsonException or NullReferenceException) { return null; }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Plan))]
[JsonSerializable(typeof(Backup))]
internal sealed partial class PlanJson : JsonSerializerContext;
