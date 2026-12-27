namespace Matmoura.Shared;

/// <summary>What one month comes to.</summary>
public sealed record MonthSum(decimal Carry, decimal Bills, decimal Buy, decimal Food, decimal Left)
{
    public decimal Spent => Bills + Buy + Food;
}

/// <summary>A bill in one of its months.</summary>
public sealed record DueBill(Bill Bill, Month Month)
{
    public DateOnly Date => Month.Day(Bill.Day);
    public bool IsPaid => Bill.Paid.ContainsKey(Month);
}

/// <summary>
/// The sums behind the pages. The app plans two months: 0 is this one, 1 is the next.
/// What is left this month carries into the next one.
/// </summary>
public sealed class Planner(Plan plan, DateOnly today)
{
    /// <summary>Days before the due date when a bill counts as due soon.</summary>
    public const int SoonDays = 3;

    public Plan Plan => plan;
    public DateOnly Today => today;
    public Month At(int month) => Month.Of(today).Add(month);

    /// <summary>The month's own bills, plus bills from earlier months that are still open or were only paid this month.</summary>
    public IReadOnlyList<DueBill> BillsIn(int month)
    {
        var at = At(month);
        return Due(plan, at, late: month == 0).OrderBy(d => d.Date).ToList();
    }

    public IReadOnlyList<Item> ItemsIn(int month) => plan.Items.Where(i => i.When == At(month)).ToList();
    public IReadOnlyList<Receipt> ReceiptsIn(int month) => plan.Receipts.Where(r => Month.Of(r.Date) == At(month)).ToList();
    public decimal FoodSpent(int month) => ReceiptsIn(month).Sum(r => r.Total);

    public MonthSum[] Sums()
    {
        var sums = new MonthSum[2];
        var carry = plan.Month == At(0) ? plan.Start : 0;
        for (var m = 0; m < sums.Length; m++)
        {
            var bills = BillsIn(m).Sum(d => d.Bill.Price);
            var buy = ItemsIn(m).Sum(i => i.Price);
            // Groceries count with what was planned, or with what was spent once that is more.
            var food = Math.Max(plan.Food, FoodSpent(m));
            sums[m] = new MonthSum(carry, bills, buy, food, plan.Salary + carry - bills - buy - food);
            carry = sums[m].Left;
        }
        return sums;
    }

    public (decimal Bills, decimal Buy, decimal Food) PaidSoFar(int month) => (
        BillsIn(month).Where(d => d.IsPaid).Sum(d => d.Bill.Price),
        ItemsIn(month).Where(i => i.Bought).Sum(i => i.Price),
        FoodSpent(month));

    public int DaysTo(DueBill due) => due.Date.DayNumber - today.DayNumber;
    public bool IsSoon(DueBill due) => !due.IsPaid && DaysTo(due) <= SoonDays;

    /* Changes. Each one returns the new plan. */

    public Plan Pay(DueBill due, bool paid)
    {
        var months = new Dictionary<Month, Month>(due.Bill.Paid);
        if (paid) months[due.Month] = At(0); else months.Remove(due.Month);
        return plan.With(due.Bill with { Paid = months });
    }

    /// <summary>
    /// A monthly bill that is already paid this month stays there, because that money is gone, and is not due again
    /// after it. Any other bill is removed.
    /// </summary>
    public Plan Delete(Bill bill, out bool endsLater)
    {
        var now = At(0);
        endsLater = !bill.Once && bill.Until is null && bill.Paid.ContainsKey(now);
        return endsLater
            ? plan.With(bill with { Until = now })
            : plan with { Bills = plan.Bills.Where(b => b.Id != bill.Id).ToList() };
    }

    /// <summary>
    /// Brings a plan from an earlier month up to date. What was left moves on with it, and so does everything still
    /// open: unpaid bills and things not bought yet are then paid for in the new month.
    /// </summary>
    public static Plan MoveTo(Plan plan, Month now)
    {
        var months = now.Since(plan.Month);
        if (months <= 0) return plan;

        var next = plan with
        {
            Month = now,
            Hidden = [],
            Photos = 0,
            Items = plan.Items.Select(i => !i.Bought && i.When < now ? i with { When = now } : i).ToList()
        };
        if (months == 1)
        {
            var paid = Due(plan, plan.Month, late: true).Where(d => d.IsPaid).Sum(d => d.Bill.Price);
            var bought = plan.Items.Where(i => i.Bought && i.When == plan.Month).Sum(i => i.Price);
            var food = Math.Max(plan.Food, plan.Receipts.Where(r => Month.Of(r.Date) == plan.Month).Sum(r => r.Total));
            return next with { Start = plan.Start + plan.Salary - paid - bought - food };
        }

        // The app was not opened for a whole month or longer. Bills from then are taken as paid, and what is left is a
        // guess nobody should plan with, so it starts at zero and the app asks.
        return next with
        {
            Start = 0,
            StartUnknown = true,
            Bills = plan.Bills.Select(b => b with { Paid = b.Paid.Concat(Months(b, now.Add(-1)).Where(m => !b.Paid.ContainsKey(m)).Select(m => KeyValuePair.Create(m, m))).ToDictionary() }).ToList()
        };
    }

    private static IEnumerable<DueBill> Due(Plan plan, Month at, bool late) =>
        from bill in plan.Bills
        from month in Months(bill, at)
        where month == at || late && (!bill.Paid.TryGetValue(month, out var paidIn) || paidIn == at)
        select new DueBill(bill, month);

    /// <summary>The months up to <paramref name="last"/> in which the bill is due.</summary>
    private static IEnumerable<Month> Months(Bill bill, Month last)
    {
        if (bill.Once) last = bill.From <= last ? bill.From : bill.From.Add(-1);
        else if (bill.Until is { } until && until < last) last = until;
        for (var month = bill.From; month <= last; month = month.Add(1)) yield return month;
    }
}

public static class PlanChanges
{
    /// <summary>Puts the bill in, in place of the one with the same id if there is one.</summary>
    public static Plan With(this Plan plan, Bill bill) => plan with { Bills = Put(plan.Bills, bill, b => b.Id == bill.Id) };
    public static Plan With(this Plan plan, Item item) => plan with { Items = Put(plan.Items, item, i => i.Id == item.Id) };
    public static Plan With(this Plan plan, Receipt receipt) => plan with { Receipts = Put(plan.Receipts, receipt, r => r.Id == receipt.Id) };
    public static Plan Without(this Plan plan, Item item) => plan with { Items = plan.Items.Where(i => i.Id != item.Id).ToList() };
    public static Plan Without(this Plan plan, Receipt receipt) => plan with { Receipts = plan.Receipts.Where(r => r.Id != receipt.Id).ToList() };

    private static List<T> Put<T>(IReadOnlyList<T> list, T entry, Func<T, bool> same) =>
        list.Any(same) ? list.Select(x => same(x) ? entry : x).ToList() : [.. list, entry];
}
