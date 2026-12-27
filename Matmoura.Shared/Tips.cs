using System.Text.RegularExpressions;

namespace Matmoura.Shared;

/// <summary>What a suggestion's button opens when it does not change the plan itself.</summary>
public enum TipOpens { Nothing, Salary, Bill, Food }

/// <summary>A suggestion. Without a <see cref="Key"/> it cannot be put aside.</summary>
public sealed record Tip(string? Key, string Title, string Text, string? Button = null, string Done = "", Func<Plan, Plan>? Run = null, TipOpens Opens = TipOpens.Nothing);

/// <summary>
/// Suggestions for the plan and for groceries. A change is tried on the plan first, so it is only suggested when it works.
/// </summary>
public static partial class Tips
{
    public static Tip? ForPlan(Planner planner, Texts t)
    {
        var plan = planner.Plan;
        if (plan.Salary == 0) return new Tip(null, t.TipSalary, t.TipSalaryText, t.TipSalaryGo, Opens: TipOpens.Salary);

        var sums = planner.Sums();
        var (now, next) = (planner.At(0), planner.At(1));
        var open = plan.Items.Where(i => !i.Bought && (i.When == now || i.When == next)).OrderBy(i => i.Price).ToList();
        var tips = new List<Tip>();
        bool Works(Func<Plan, Plan> run) => new Planner(run(plan), planner.Today).Sums().All(s => s.Left >= 0);

        if (sums.Any(s => s.Left < 0))
        {
            var first = sums[0].Left < 0 ? 0 : 1;
            var missing = -sums.Min(s => s.Left);
            var (shortMonth, by) = (t.Name(planner.At(first)), t.Euro(-sums[first].Left));

            if (first == 0 && Find(open.Where(i => i.When == now), i => p => p.With(i with { When = next })) is var (moved, move))
                tips.Add(new("move" + moved.Id, t.TipMove(moved.Name, t.Name(next)), t.TipMoveText(shortMonth, by, t.Name(next)), t.TipMoveGo, t.Moved(moved.Name, t.Name(next)), move));

            // A cheaper one, as long as that is realistic: at most a fifth off.
            decimal Target(Item i) => Math.Floor(i.Price - missing);
            if (Find(open.Where(i => Target(i) >= i.Price * 0.8m), i => p => p.With(i with { Price = Target(i) })) is var (cheaper, price))
                tips.Add(new("price" + cheaper.Id, t.TipPrice(cheaper.Name, t.Euro(Target(cheaper))), t.TipPriceText(shortMonth, by), t.TipPriceGo, t.Priced(cheaper.Name), price));

            if (Find(open, i => p => p.Without(i)) is var (dropped, drop))
                tips.Add(new("drop" + dropped.Id, t.TipDrop(dropped.Name), t.TipDropText(shortMonth, by), t.TipDropGo, t.Dropped(dropped.Name), drop));

            if (SaveLess() is var (title, saveLess))
                tips.Add(new("saveless", title, t.TipSaveLessText(shortMonth, by), t.TipSaveLessGo, t.SavedLess, saveLess));

            if (tips.Count == 0) return new Tip(null, t.TipCut(t.Euro(missing)), t.TipCutText);
        }
        else
        {
            if (plan.StartUnknown) tips.Add(new("start", t.TipStart, t.TipStartText, t.TipStartGo, Opens: TipOpens.Salary));
            if (plan.Bills.Count == 0) tips.Add(new("bills", t.TipBills, t.TipBillsText, t.AddBill, Opens: TipOpens.Bill));
            if (FoodStart(plan, t) is { } food) tips.Add(food);

            if (open.LastOrDefault(i => i.When == next && i.Price <= sums[0].Left) is { } early)
                tips.Add(new("early" + early.Id, t.TipMove(early.Name, t.Name(now)), t.TipEarlyText(t.Euro(sums[0].Left), t.Name(now)), t.TipMoveGo, t.Moved(early.Name, t.Name(now)), p => p.With(early with { When = now })));

            // What is put aside this month is missing in the next one too, because less is left over.
            var save = Math.Floor(Math.Min(plan.Salary * 0.1m, Math.Min(sums[0].Left, sums[1].Left)) / 10) * 10;
            // Some keep their savings as a bill.
            if (save >= 10 && sums[0].Savings == 0 && !plan.Bills.Any(b => SavingsName().IsMatch(b.Name)))
                tips.Add(new("save", t.TipSave(t.Euro(save), t.Name(now)), t.TipSaveText, t.TipSaveGo, t.Saved, p => p.Save(now, save)));
        }
        return FirstShown(tips, plan);

        // Less in one month if that is enough, starting with the month that is short, or else none in both.
        (string, Func<Plan, Plan>)? SaveLess()
        {
            foreach (var m in sums[0].Left < 0 ? new[] { 0 } : [1, 0])
            {
                var (month, missing) = (planner.At(m), m == 0 ? Math.Max(-sums[0].Left, -sums[1].Left) : -sums[1].Left);
                var less = Math.Floor((sums[m].Savings - missing) / 10) * 10;
                if (sums[m].Savings > 0 && less >= 0) return (less == 0 ? t.TipSaveNone(t.Name(month)) : t.TipSaveLess(t.Euro(less), t.Name(month)), p => p.Save(month, less));
            }
            Func<Plan, Plan> none = p => p.Save(now, 0).Save(next, 0);
            return sums.Any(s => s.Savings > 0) && Works(none) ? (t.TipSaveNoneNow, none) : null;
        }

        (Item, Func<Plan, Plan>)? Find(IEnumerable<Item> items, Func<Item, Func<Plan, Plan>> change)
        {
            foreach (var item in items) if (Works(change(item))) return (item, change(item));
            return null;
        }
    }

    public static Tip? ForFood(Planner planner, Texts t)
    {
        var plan = planner.Plan;
        var tips = new List<Tip>();
        if (FoodStart(plan, t) is { } start) tips.Add(start);

        var receipts = planner.ReceiptsIn(0).ToList();
        var lines = receipts.SelectMany(r => r.Lines).ToList();
        // One or two receipts, or only late ones, say too little to plan less.
        var known = receipts.Count >= 3 && receipts.Min(r => r.Date).Day <= 10;
        var spent = lines.Sum(l => l.Price);
        if (plan.Food > 0 && spent > 0)
        {
            var day = planner.Today.Day;
            var month = t.Name(planner.At(0));
            var pace = Math.Round(spent / day * planner.At(0).Days / 5, MidpointRounding.AwayFromZero) * 5;
            if (day >= 5 && spent <= plan.Food && pace > plan.Food * 1.05m) tips.Add(new("pace", t.TipPace, t.TipPaceText(month, t.Euro(pace))));

            var snacks = lines.Where(l => l.Cat == Category.Snacks).Sum(l => l.Price);
            var half = Math.Floor(snacks / 2 / 5) * 5;
            var lower = plan.Food - half;
            if (known && half >= 5 && snacks / spent >= 0.15m && lower >= spent)
                tips.Add(new("snacks", t.TipSnacks(t.Euro(snacks, true)), t.TipSnacksText(t.Percent(snacks, spent), t.Euro(lower)), t.TipPlan(t.Euro(lower)), t.FoodNow(t.Euro(lower)), p => p with { Food = lower }));

            var enough = Math.Ceiling(pace * 1.05m / 10) * 10;
            if (known && day >= 15 && enough <= plan.Food * 0.9m)
                tips.Add(new("less", t.TipLess, t.TipLessText(month, t.Euro(pace), t.Euro(enough), t.Euro(plan.Food - enough)), t.TipPlan(t.Euro(enough)), t.FoodNow(t.Euro(enough)), p => p with { Food = enough }));
        }
        return FirstShown(tips, plan);
    }

    private static Tip? FoodStart(Plan plan, Texts t) => plan.Food == 0 ? new("food", t.TipFood, t.TipFoodText, t.TipFoodGo, Opens: TipOpens.Food) : null;

    private static Tip? FirstShown(List<Tip> tips, Plan plan) => tips.FirstOrDefault(tip => tip.Key is null || !plan.Hidden.Contains(tip.Key));

    [GeneratedRegex("sav|emergency|توفير|ادخار|طوارئ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SavingsName();
}
