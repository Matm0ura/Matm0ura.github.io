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
    public void Each_month_has_its_own_savings()
    {
        var plan = Example().Save(Dec, 200).Save(Jan, 50);
        var (before, sums) = (new Planner(Example(), Today).Sums(), new Planner(plan, Today).Sums());
        Assert.Equal((200, before[0].Left - 200, before[0].Spent), (sums[0].Savings, sums[0].Left, sums[0].Spent));
        Assert.Equal((50, before[1].Left - 250, before[1].Spent), (sums[1].Savings, sums[1].Left, sums[1].Spent));

        // One month is changed or emptied without the other.
        Assert.Equal((200, 80), Both(plan.Save(Jan, 80)));
        Assert.Equal((0, 50), Both(plan.Save(Dec, 0)));
        Assert.Equal((200, 50), Both(plan));

        // In January its own amount counts, and February has none yet.
        var moved = Planner.MoveTo(plan, Jan);
        Assert.Equal(Planner.MoveTo(Example(), Jan).Start - 200, moved.Start);
        Assert.Equal((50, 0), (moved.SavedIn(Jan), moved.SavedIn(Feb)));

        static (decimal, decimal) Both(Plan plan) => (plan.SavedIn(Dec), plan.SavedIn(Jan));
    }

    [Fact]
    public void Savings_from_when_they_were_the_same_each_month_stay()
    {
        var old = Example().ToJson().Replace("\"salary\":", "\"savings\":200,\"salary\":");
        var backup = Backup.Write(Example()).Replace("\"salary\":", "\"savings\":200,\"salary\":");
        Assert.All([Plan.FromJson(old)!, Backup.Read(backup)!], plan =>
        {
            Assert.Equal((200, 200, 0), (plan.SavedIn(Dec), plan.SavedIn(Jan), plan.SavedIn(Feb)));
            Assert.DoesNotContain("savings", plan.ToJson());
            // Once changed they are not filled in again.
            var changed = Plan.FromJson(plan.Save(Dec, 0).Save(Jan, 70).ToJson())!;
            Assert.Equal((0, 70), (changed.SavedIn(Dec), changed.SavedIn(Jan)));
        });
        Assert.Null(Plan.FromJson(old.Replace("\"savings\":200", "\"savings\":0"))!.Saved);
    }

    [Fact]
    public void Savings_are_put_aside_and_are_not_spent()
    {
        var plan = Example().Save(Dec, 200).Save(Jan, 200);
        var sums = new Planner(plan, Today).Sums();
        Assert.Equal((200, 462 - 200, 1138 + 750 + 250), (sums[0].Savings, sums[0].Left, sums[0].Spent));
        Assert.Equal((462 - 200, 2600 + 462 - 1138 - 1020 - 250 - 400), (sums[1].Carry, sums[1].Left));

        // The new month starts without them.
        Assert.Equal(Planner.MoveTo(Example(), Jan).Start - 200, Planner.MoveTo(plan, Jan).Start);
        Assert.Equal(sums[1].Left, new Planner(Planner.MoveTo(plan, Jan), new(2027, 1, 2)).Sums()[0].Left);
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

    private static Planner With(params Bill[] bills) => new(new Plan { Month = Dec, Salary = 2600, Bills = bills }, Today);
    private static Planner Change(Planner planner, int month, decimal price, DateOnly date, bool once = false) =>
        new(planner.Change(planner.BillsIn(month)[0], "Rent", price, date, once), planner.Today);
    private static (decimal, decimal) Bills(Planner planner) => (planner.Sums()[0].Bills, planner.Sums()[1].Bills);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_new_price_does_not_change_what_was_paid(int month)
    {
        var planner = With(Monthly("Rent", 950, 1, null, Dec));
        var changed = Change(planner, month, 1000, month == 0 ? new(2026, 12, 1) : new(2027, 1, 1));
        Assert.Equal((950, 1000), Bills(changed));
        Assert.Equal(950, changed.PaidSoFar(0).Bills);
        Assert.Equal(2600 - 950, Planner.MoveTo(changed.Plan, Jan).Start);

        // Nor does a second one, and a tick taken away by mistake can be put back.
        changed = Change(changed, 1, 1100, new(2027, 1, 1));
        Assert.Equal((950, 1100), Bills(changed));
        changed = new(changed.Pay(changed.BillsIn(0)[0], false), Today);
        changed = new(changed.Pay(changed.BillsIn(0)[0], true), Today);
        Assert.Equal((950, 1100), Bills(changed));
    }

    [Fact]
    public void A_new_price_counts_for_bills_that_are_still_open()
    {
        Assert.Equal((1000, 1000), Bills(Change(With(Monthly("Rent", 950, 1)), 0, 1000, new(2026, 12, 1))));

        // January is paid ahead and December is not.
        Assert.Equal((1000, 950), Bills(Change(With(Monthly("Rent", 950, 1, null, Jan)), 0, 1000, new(2026, 12, 1))));

        // To correct what was paid, it is marked as not paid first.
        var planner = With(Monthly("Rent", 905, 1, null, Dec));
        Assert.Equal((950, 950), Bills(Change(new(planner.Pay(planner.BillsIn(0)[0], false), Today), 0, 950, new(2026, 12, 1))));
    }

    [Fact]
    public void A_later_date_does_not_take_back_what_was_paid()
    {
        var changed = Change(With(Monthly("Rent", 950, 1, null, Dec)), 0, 950, new(2027, 1, 3));
        Assert.Equal((950, 950), Bills(changed));
        Assert.True(changed.BillsIn(0).Single().IsPaid);
        Assert.Equal(new DateOnly(2027, 1, 3), changed.BillsIn(1).Single().Date);

        // An open bill does move on.
        Assert.Equal((0, 950), Bills(Change(With(Monthly("Rent", 950, 1)), 0, 950, new(2027, 1, 3))));

        // November was paid late, in December, and December is moved on.
        var late = Monthly("Rent", 950, 1, new(2026, 11)) with { Paid = new Dictionary<Month, Month> { [new(2026, 11)] = Dec } };
        Assert.Equal((950, 1000), Bills(Change(With(late), 0, 1000, new(2027, 1, 3))));
    }

    [Fact]
    public void Changing_how_often_a_bill_is_due_keeps_what_was_paid()
    {
        // The last rent, in January.
        var last = Change(With(Monthly("Rent", 950, 1, null, Dec)), 1, 500, new(2027, 1, 1), once: true);
        Assert.Equal((950, 500), Bills(last));
        Assert.Equal(2, last.Plan.Bills.Select(b => b.Id).Distinct().Count());
        var feb = new Planner(Planner.MoveTo(Planner.MoveTo(last.Plan, Jan), Feb), new(2027, 2, 1));
        Assert.DoesNotContain(feb.BillsIn(0), d => d.Month != Jan);

        // A single bill that comes every month from now on.
        var single = Monthly("Rent", 950, 1, null, Dec) with { Once = true };
        Assert.Equal((950, 1000), Bills(Change(With(single), 0, 1000, new(2026, 12, 1))));
        Assert.Equal((950, 1000), Bills(Change(With(single), 0, 1000, new(2027, 1, 1))));
    }

    [Fact]
    public void The_payment_of_a_single_bill_is_corrected_and_moves_with_it()
    {
        var single = Monthly("Tax", 100, 20, null, Dec) with { Once = true };
        Assert.Equal((120, 0), Bills(Change(With(single), 0, 120, new(2026, 12, 20), once: true)));

        var moved = Change(With(single), 0, 100, new(2027, 1, 5), once: true);
        Assert.Equal((0, 100), Bills(moved));
        Assert.True(moved.BillsIn(1).Single().IsPaid);
    }

    [Fact]
    public void A_bill_on_the_31st_stays_there_when_it_is_changed_in_a_shorter_month()
    {
        var planner = new Planner(new Plan { Month = Feb, Bills = [Monthly("Savings", 10, 31, Feb)] }, new(2027, 2, 10));
        var due = planner.BillsIn(0)[0];
        DateOnly NextAfter(DateOnly date) => new Planner(planner.Change(due, "Savings", 20, date, false), planner.Today).BillsIn(1)[0].Date;

        // The sheet shows 28 February. Only another date is a new day.
        Assert.Equal(new DateOnly(2027, 2, 28), planner.ChangesAt(due));
        Assert.Equal(new DateOnly(2027, 3, 31), NextAfter(planner.ChangesAt(due)));
        Assert.Equal(new DateOnly(2027, 3, 27), NextAfter(new(2027, 2, 27)));
        Assert.Equal(new DateOnly(2027, 3, 28), NextAfter(new(2027, 3, 28)));
    }

    [Fact]
    public void A_plan_survives_saving()
    {
        var plan = Planner.MoveTo(Example().With(Shopping(Today, 12.34m)), Jan) with { Hidden = ["save"], StartUnknown = true, Saved = new Dictionary<Month, decimal> { [Dec] = 150, [Jan] = 20.5m } };
        plan = plan with { Bills = [plan.Bills[0] with { Until = Jan, OldPrices = new Dictionary<Month, decimal> { [Dec] = 900.5m } }, .. plan.Bills.Skip(1)] };
        var read = Plan.FromJson(plan.ToJson());
        Assert.Equal(plan.ToJson(), read?.ToJson());
        Assert.Equal((900.5m, 950), (read!.Bills[0].PriceIn(Dec), read.Bills[0].PriceIn(Jan)));
        Assert.Equal(new Planner(plan, new(2027, 1, 3)).Sums(), new Planner(read!, new(2027, 1, 3)).Sums());
        Assert.Equal(plan.ToJson(), Backup.Read(Backup.Write(plan))?.ToJson());
    }

    [Fact]
    public void A_plan_saved_by_an_older_version_still_opens()
    {
        var plan = Plan.FromJson("""{"month":"2026-12","start":0,"startUnknown":false,"salary":2600,"food":0,"bills":[{"id":"a","name":"Rent","price":950,"day":1,"from":"2026-12","once":false,"paid":{"2026-12":"2026-12"}}],"items":[],"receipts":[],"hidden":[],"photos":0}""")!;
        Assert.Equal((950, 0), (plan.Bills[0].PriceIn(Dec), plan.SavedIn(Dec)));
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
