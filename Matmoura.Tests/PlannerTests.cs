using Matmoura.Shared;

namespace Matmoura.Tests;

public class PlannerTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);
    private static readonly Month Dec = new(2026, 12), Jan = new(2027, 1), Feb = new(2027, 2);

    private static Bill Monthly(string name, decimal price, int day, Month? from = null, params Month[] paid) =>
        new() { Name = name, Price = price, Day = day, From = from ?? Dec, Paid = paid.ToDictionary(m => m) };

    /// <summary>The numbers from the mockup.</summary>
    internal static Plan Example() => new()
    {
        Month = Dec, Salary = 2600, Food = 250,
        Bills = [Monthly("Rent", 950, 1, null, Dec), Monthly("Train ticket", 63, 1, null, Dec), Monthly("Phone", 20, 15, null, Dec), Monthly("Electricity", 70, 28), Monthly("Internet", 35, 30)],
        Items =
        [
            new() { Name = "Winter jacket", Price = 180, Store = "C&A", When = Dec, Bought = true }, new() { Name = "Desk chair", Price = 320, When = Dec },
            new() { Name = "Headphones", Price = 250, When = Dec }, new() { Name = "Laptop", Price = 900, When = Jan }, new() { Name = "Running shoes", Price = 120, When = Jan }
        ]
    };

    private static Receipt Shopping(DateOnly date, decimal price) => new() { Store = "REWE", Date = date, Lines = [new("Food", price, Category.Other)] };

    [Fact]
    public void What_is_left_carries_into_the_next_month()
    {
        var sums = new Planner(Example(), Today).Sums();
        Assert.Equal(462, sums[0].Left);
        Assert.Equal((1138, 750, 250), (sums[0].Bills, sums[0].Buy, sums[0].Food));
        Assert.Equal(462, sums[1].Carry);
        Assert.Equal(2600 + 462 - 1138 - 1020 - 250, sums[1].Left);
    }

    [Fact]
    public void Groceries_count_with_what_was_spent_once_it_is_more_than_planned()
    {
        var plan = Example().With(Shopping(Today, 100));
        Assert.Equal(250, new Planner(plan, Today).Sums()[0].Food);
        Assert.Equal(300, new Planner(plan.With(Shopping(Today, 200)), Today).Sums()[0].Food);
        Assert.Equal(0, new Planner(plan, Today).FoodSpent(1));
    }

    [Fact]
    public void One_time_bills_are_due_only_in_their_month()
    {
        var planner = new Planner(new Plan { Month = Dec, Bills = [Monthly("Tax", 10, 5, Jan) with { Once = true }, Monthly("Gym", 20, 5, Jan)] }, Today);
        Assert.Empty(planner.BillsIn(0));
        Assert.Equal(2, planner.BillsIn(1).Count);
        Assert.Equal(["Gym"], new Planner(planner.Plan with { Month = Feb }, new(2027, 2, 1)).BillsIn(0).Where(d => d.Month == Feb).Select(d => d.Bill.Name));
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(31, false)]
    [InlineData(27, true)]
    [InlineData(20, true)]
    public void Open_bills_are_soon_three_days_before_they_are_due(int day, bool soon)
    {
        var planner = new Planner(new Plan { Month = Dec, Bills = [Monthly("Bill", 10, day)] }, Today);
        var due = planner.BillsIn(0)[0];
        Assert.Equal(soon, planner.IsSoon(due));
        Assert.False(planner.IsSoon(new Planner(planner.Pay(due, true), Today).BillsIn(0)[0]));
    }

    [Fact]
    public void A_bill_on_the_31st_is_due_on_the_last_day_of_a_shorter_month() =>
        Assert.Equal(new DateOnly(2027, 2, 28), new Planner(new Plan { Month = Feb, Bills = [Monthly("Savings", 10, 31, Feb)] }, new(2027, 2, 10)).BillsIn(0)[0].Date);

    [Fact]
    public void The_new_month_starts_with_what_was_shown_as_left()
    {
        // Everything done in December: January starts with exactly the 462 the app promised.
        var plan = Example();
        var planner = new Planner(plan, Today);
        foreach (var due in planner.BillsIn(0)) plan = new Planner(plan, Today).Pay(new DueBill(plan.Bills.First(b => b.Id == due.Bill.Id), due.Month), true);
        plan = plan with { Items = plan.Items.Select(i => i with { Bought = i.When == Dec }).ToList() };

        var next = Planner.MoveTo(plan, Jan);
        Assert.Equal(462, next.Start);
        Assert.Equal(planner.Sums()[1].Left, new Planner(next, new(2027, 1, 1)).Sums()[0].Left);
    }

    [Fact]
    public void Open_bills_and_things_move_on_and_are_counted_once()
    {
        var before = new Planner(Example(), Today).Sums()[1].Left;
        var next = Planner.MoveTo(Example(), Jan);
        var planner = new Planner(next, new(2027, 1, 2));

        // Electricity, internet, the chair and the headphones were still open.
        Assert.Equal(462 + 70 + 35 + 320 + 250, next.Start);
        Assert.Equal(["Electricity", "Internet"], planner.BillsIn(0).Where(d => d.Month == Dec).Select(d => d.Bill.Name));
        Assert.Equal(4, planner.ItemsIn(0).Count);
        Assert.Equal(before, planner.Sums()[0].Left);
    }

    [Fact]
    public void Paying_a_late_bill_does_not_change_what_is_left()
    {
        var planner = new Planner(Planner.MoveTo(Example(), Jan), new(2027, 1, 2));
        var left = planner.Sums()[0].Left;
        var late = planner.BillsIn(0)[0];
        Assert.Equal(-5, planner.DaysTo(late));

        var paid = new Planner(planner.Pay(late, true), planner.Today);
        Assert.Equal(left, paid.Sums()[0].Left);
        Assert.Contains(paid.BillsIn(0), d => d.Month == Dec && d.IsPaid);

        // And in February it is over.
        var feb = new Planner(Planner.MoveTo(paid.Plan, Feb), new(2027, 2, 1));
        Assert.DoesNotContain(feb.BillsIn(0), d => d.Bill.Name == "Electricity" && d.Month == Dec);
        Assert.Contains(feb.BillsIn(0), d => d.Bill.Name == "Internet" && d.Month == Dec);
    }

    [Fact]
    public void After_a_skipped_month_nothing_is_guessed()
    {
        var planner = new Planner(Planner.MoveTo(Example(), Feb), new(2027, 2, 10));
        Assert.True(planner.Plan.StartUnknown);
        Assert.Equal(0, planner.Plan.Start);
        Assert.All(planner.BillsIn(0), d => Assert.Equal(Feb, d.Month));
        Assert.Equal(4, planner.ItemsIn(0).Count);
        Assert.Equal("start", Tips.ForPlan(new Planner(planner.Plan with { Items = [] }, planner.Today), new Texts(false))?.Key);
    }

    [Fact]
    public void Nothing_moves_within_the_month_or_when_the_clock_goes_back()
    {
        var plan = Example();
        Assert.Same(plan, Planner.MoveTo(plan, Dec));
        Assert.Same(plan, Planner.MoveTo(plan, new Month(2026, 11)));
    }

    [Fact]
    public void Deleting_a_monthly_bill_that_is_paid_keeps_this_months_cost()
    {
        var planner = new Planner(Example(), Today);
        var ended = planner.Delete(planner.Plan.Bills[0], out var endsLater);
        Assert.True(endsLater);
        var sums = new Planner(ended, Today).Sums();
        Assert.Equal((1138, 1138 - 950), (sums[0].Bills, sums[1].Bills));

        // Deleting it a second time removes it.
        Assert.Equal(4, new Planner(ended, Today).Delete(ended.Bills[0], out endsLater).Bills.Count);
        Assert.False(endsLater);
        Assert.Equal(4, planner.Delete(planner.Plan.Bills[3], out endsLater).Bills.Count);
        Assert.False(endsLater);
    }

    [Fact]
    public void A_plan_survives_saving()
    {
        var plan = Planner.MoveTo(Example().With(Shopping(Today, 12.34m)), Jan) with { Hidden = ["save"], StartUnknown = true };
        plan = plan with { Bills = [plan.Bills[0] with { Until = Jan }, .. plan.Bills.Skip(1)] };
        var read = Plan.FromJson(plan.ToJson());
        Assert.Equal(plan.ToJson(), read?.ToJson());
        Assert.Equal(new Planner(plan, new(2027, 1, 3)).Sums(), new Planner(read!, new(2027, 1, 3)).Sums());
        Assert.Equal(plan.ToJson(), Backup.Read(Backup.Write(plan))?.ToJson());
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("""{"month":"2026-13"}""")]
    [InlineData("""{"month":"2026-12","bills":null}""")]
    [InlineData("""{"month":"2026-12","bills":[{"name":"x","price":1,"day":99,"from":"2026-12"}]}""")]
    [InlineData("""{"app":"Other","format":1,"plan":{"month":"2026-12"}}""")]
    public void Broken_files_are_refused(string text)
    {
        Assert.Null(Plan.FromJson(text));
        Assert.Null(Backup.Read(text));
    }
}
