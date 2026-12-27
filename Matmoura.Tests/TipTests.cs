using Matmoura.Shared;

namespace Matmoura.Tests;

public class TipTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);
    private static readonly Texts T = new(false);
    private static readonly Month Dec = new(2026, 12), Jan = new(2027, 1);

    private static Tip? For(Plan plan) => Tips.ForPlan(new Planner(plan, Today), T);

    [Fact]
    public void A_new_plan_is_filled_in_step_by_step()
    {
        var plan = new Plan { Month = Dec };
        Assert.Equal(TipOpens.Salary, For(plan)!.Opens);
        plan = plan with { Salary = 2000 };
        Assert.Equal(TipOpens.Bill, For(plan)!.Opens);
        plan = plan.With(new Bill { Name = "Rent", Price = 800, Day = 1, From = Dec });
        Assert.Equal(TipOpens.Food, For(plan)!.Opens);
        plan = plan with { Food = 200 };
        Assert.Equal("save", For(plan)!.Key);
        Assert.Null(For(plan with { Hidden = ["save"] }));
        var saving = For(plan)!.Run!(plan);
        Assert.Equal(200, saving.Savings);
        Assert.Null(For(saving));
        Assert.Null(For(plan.With(new Bill { Name = "Savings", Price = 50, Day = 31, From = Dec })));
    }

    [Theory]
    [InlineData(300, "Save €200 a month for now", 200)] // 100 is missing in December
    [InlineData(100, null, 0)]                          // without savings it fits exactly
    public void When_savings_are_too_high_less_is_suggested(int savings, string? title, int less)
    {
        var plan = new Plan { Month = Dec, Salary = 1200, Food = 200, Savings = savings, Bills = [new Bill { Name = "Rent", Price = 800, Day = 1, From = Dec }] };
        Assert.Equal(title, For(plan)?.Title);
        if (title is null) return;
        Assert.Equal(less, For(plan)!.Run!(plan).Savings);

        var tight = plan with { Salary = 1005 };
        Assert.Equal("Pause your savings for now", For(tight)!.Title);
        Assert.Equal(0, For(tight)!.Run!(tight).Savings);
        Assert.StartsWith("Cut ", For(plan with { Salary = 900 })!.Title);
    }

    [Fact]
    public void Something_planned_for_next_month_is_moved_up_when_there_is_money() =>
        Assert.Equal("Buy Running shoes in December", For(PlannerTests.Example())!.Title);

    [Theory]
    [InlineData(480, "move")]   // January has room for the chair
    [InlineData(1000, "price")] // nothing fits next month either, but 100 less is realistic
    [InlineData(1150, "drop")]
    public void When_money_is_missing_the_suggestion_solves_it(int chair, string kind)
    {
        var plan = new Plan
        {
            Month = Dec, Salary = 1500, Food = 200, Bills = [new Bill { Name = "Rent", Price = 900, Day = 1, From = Dec }],
            Items = [new Item { Name = "Chair", Price = chair, When = Dec }]
        };
        if (kind != "move") plan = plan with { Start = 900, Salary = 1100 };
        Assert.True(new Planner(plan, Today).Sums()[0].Left < 0);
        var tip = For(plan)!;
        Assert.StartsWith(kind, tip.Key);
        Assert.All(new Planner(tip.Run!(plan), Today).Sums(), s => Assert.True(s.Left >= 0));
    }

    [Fact]
    public void When_bills_cost_more_than_the_salary_it_says_how_much_to_cut()
    {
        var tip = For(new Plan { Month = Dec, Salary = 1000, Food = 100, Bills = [new Bill { Name = "Rent", Price = 1100, Day = 1, From = Dec }] })!;
        Assert.Equal("Cut €400 from your plan", tip.Title);
        Assert.Null(tip.Button);
    }

    [Fact]
    public void Every_suggested_change_leaves_enough_money()
    {
        // Many different plans: whatever is suggested must work, and must be gone once it is done.
        var random = new Random(7);
        for (var n = 0; n < 500; n++)
        {
            var plan = new Plan
            {
                Month = Dec, Salary = random.Next(5, 40) * 100, Food = random.Next(0, 5) * 100, Savings = random.Next(0, 4) * 75, Start = random.Next(-3, 4) * 50,
                Bills = Enumerable.Range(0, random.Next(0, 4)).Select(i => new Bill { Name = "Bill " + i, Price = random.Next(10, 900), Day = random.Next(1, 32), From = random.Next(2) == 0 ? Dec : Jan, Once = random.Next(2) == 0 }).ToList(),
                Items = Enumerable.Range(0, random.Next(0, 5)).Select(i => new Item { Name = "Item " + i, Price = random.Next(10, 1200), When = random.Next(2) == 0 ? Dec : Jan, Bought = random.Next(4) == 0 }).ToList()
            };
            if (For(plan) is not { Run: { } run } tip) continue;
            var after = run(plan);
            Assert.All(new Planner(after, Today).Sums(), s => Assert.True(s.Left >= 0, $"{tip.Title} in plan {n}"));
            Assert.NotEqual(tip.Key, For(after)?.Key);
        }
    }

    private static Tip? ForFood(decimal planned, DateOnly today, params (decimal Price, Category Cat)[] lines) => ForFood(planned, today, [2, 6, today.Day], lines);

    /// <summary>One receipt on each of the days, with everything on the first.</summary>
    private static Tip? ForFood(decimal planned, DateOnly today, int[] days, params (decimal Price, Category Cat)[] lines) =>
        Tips.ForFood(new Planner(new Plan
        {
            Month = Dec, Food = planned,
            Receipts = days.Select((day, i) => new Receipt { Date = Dec.Day(day), Lines = i > 0 ? [] : lines.Select(l => new Line("x", l.Price, l.Cat)).ToList() }).ToList()
        }, today), T);

    [Fact]
    public void Groceries_get_their_own_suggestions()
    {
        Assert.Equal("food", ForFood(0, Today)!.Key);
        Assert.Null(ForFood(250, Today));
        Assert.Equal("pace", ForFood(250, new(2026, 12, 10), (150, Category.Veg))!.Key);
        Assert.Equal("Plan €235", ForFood(250, Today, (170, Category.Veg), (37.80m, Category.Snacks))!.Button);
        Assert.Equal("Plan €130", ForFood(250, Today, (105, Category.Veg))!.Button);
        Assert.Null(ForFood(250, Today, (300, Category.Veg)));
    }

    [Fact]
    public void Few_receipts_are_not_enough_to_suggest_a_smaller_plan()
    {
        Assert.Null(ForFood(250, Today, [Today.Day], (14.46m, Category.Veg)));
        Assert.Null(ForFood(250, Today, [18, 20, Today.Day], (60, Category.Snacks)));
    }
}
