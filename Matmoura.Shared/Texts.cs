using System.Globalization;

namespace Matmoura.Shared;

/// <summary>Every text of the app, English and Arabic side by side.</summary>
public sealed class Texts(bool arabic)
{
    private static readonly string[] ArabicMonths =
        ["كانون الثاني", "شباط", "آذار", "نيسان", "أيار", "حزيران", "تموز", "آب", "أيلول", "تشرين الأول", "تشرين الثاني", "كانون الأول"];

    public bool IsArabic => arabic;
    public string Code => arabic ? "ar" : "en";

    private string L(string en, string ar) => arabic ? ar : en;

    // Arabic runs right to left: names and amounts are kept apart (U+2068 … U+2069) from the text around them.
    private string F(string en, FormattableString ar) =>
        arabic ? string.Format(CultureInfo.InvariantCulture, ar.Format, ar.GetArguments().Select(a => a is string s ? Apart(s) : a).ToArray()) : en;

    private string Apart(string text) => arabic ? $"\u2068{text}\u2069" : text;

    /* Amounts, dates and counts */
    public string Euro(decimal amount, bool cents = false) => Apart(Money.Euro(amount, cents));
    public string Percent(decimal part, decimal sum)
    {
        var percent = sum == 0 ? 0 : part / sum * 100;
        return Apart(percent is > 0 and < 1 ? "<1%" : $"{Math.Round(percent, MidpointRounding.AwayFromZero)}%");
    }

    public string Name(Month month) => arabic ? ArabicMonths[month.Number - 1] : CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month.Number);
    public string Date(DateOnly date) => $"{date.Day} {Name(Month.Of(date))}";
    private static string EnDays(int n) => n == 1 ? "1 day" : $"{n} days";
    private static string ArDays(int n) => ArCount(n, "يوماً واحداً", "يومين", "أيام", "يوماً");
    private static string ArCount(int n, string one, string two, string few, string many) =>
        n == 1 ? one : n == 2 ? two : n % 100 is >= 3 and <= 10 ? $"{n} {few}" : $"{n} {many}";

    /* Everywhere */
    public string App => L("Matmoura", "مطمورة");
    public string Plan => L("Plan", "الخطة");
    public string Bills => L("Bills", "الفواتير");
    public string Food => L("Groceries", "البقالة");
    public string Graphs => L("Graphs", "الرسوم");
    public string ToBuy => L("To buy", "للشراء");
    public string MonthLabel => L("Month", "الشهر");
    public string Pages => L("Pages", "الصفحات");
    public string Close => L("Close", "إغلاق");
    public string Back => L("Back", "رجوع");
    public string Undo => L("Undo", "تراجع");
    public string Save => L("Save", "حفظ");
    public string Remove => L("Delete", "حذف");
    public string Cancel => L("Cancel", "إلغاء");
    public string Change => L("Change", "تغيير");
    public string NotNow => L("Not now", "ليس الآن");
    public string Tip => L("Suggestion", "اقتراح");
    public string NotSaved => L("This could not be saved on your phone. Free up some space and try again.", "تعذّر الحفظ على هاتفك. وفّر بعض المساحة وحاول مرة أخرى.");
    public string Unreadable => L("Your saved plan could not be read, so this is a new one. The old data is kept on this phone.", "تعذّرت قراءة خطتك المحفوظة، لذلك هذه خطة جديدة. البيانات القديمة ما زالت على هذا الهاتف.");

    /* Plan */
    public string LeftIn(string month) => F($"Left in {month}", $"المتبقي في {month}");
    public string MissingIn(string month) => F($"Missing in {month}", $"الناقص في {month}");
    public string Of => L("of", "من");
    public string SalaryOf(string x) => F($"{x} salary", $"راتب {x}");
    public string Plus(string x, string month) => F($", plus {x} from {month}", $"، زائد {x} من {month}");
    public string Minus(string x, string month) => F($", minus {x} from {month}", $"، ناقص {x} من {month}");
    public string AddSavings => L("Add savings", "إضافة التوفير");
    public string SavingsWhy(string month) => F($"Choose how much to put aside in {month}", $"حدد كم تريد أن توفّر في {month}");
    public string SavingsIn(string month) => F($"Savings in {month}", $"التوفير في {month}");
    public string InMonth(string x, string month) => F($"{x} in {month}", $"{x} في {month}");
    public string SavingsNote(string month) => F($"Only for {month}, and taken off what is left. Leave it empty if you don't want to save.", $"لشهر {month} فقط، ويُخصم من المتبقي. اتركه فارغاً إذا كنت لا تريد التوفير.");
    public string SavingsShare(string x) => F($"The whole bar is your salary, {x}.", $"الشريط الكامل هو راتبك، {x}.");
    public string Things => L("Things to buy", "المشتريات");
    public string Nothing(string month) => F($"Nothing planned for {month} yet.", $"لا شيء مخطط في {month} بعد.");
    public string Open => L("Not bought yet", "باقٍ للشراء");
    public string Bought => L("Bought", "تم شراؤه");
    public string NoStore => L("No store yet", "بدون متجر");
    public string IsPaid(string name) => F($"{name} is paid", $"{name}: مدفوعة");
    public string IsBought(string name) => F($"{name} is bought", $"{name}: تم الشراء");
    public string ChangeRow(string name, string x, string sub) => F($"Change {name}, {x}, {sub}", $"تعديل {name}، {x}، {sub}");
    public string AddItem => L("Add item", "إضافة غرض");
    public string AddBill => L("Add bill", "إضافة فاتورة");
    public string AddReceipt => L("Add receipt", "إضافة إيصال");

    /* Bills */
    public string ToPay(string month) => F($"Bills to pay in {month}", $"فواتير باقية في {month}");
    public string PaidOf(string a, string b) => F($"{a} of {b} paid", $"دُفع {a} من {b}");
    public string NoBills => L("No bills yet. Add rent, phone or anything else you have to pay.", "لا توجد فواتير بعد. أضف الإيجار أو الهاتف أو أي شيء عليك دفعه.");
    public string Soon => L("Due soon", "موعدها قريب");
    public string Later => L("Later", "لاحقاً");
    public string Paid => L("Paid", "مدفوعة");
    public string WasDue(string date) => F($"Paid, was due {date}", $"مدفوعة، كان موعدها {date}");
    public string Late(int days, string date) => F($"{EnDays(days)} late, was due {date}", $"متأخرة {ArDays(days)}، كان موعدها {date}");
    public string DueToday => L("Due today", "موعدها اليوم");
    public string DueTomorrow(string date) => F($"Due tomorrow, {date}", $"موعدها غداً، {date}");
    public string DueIn(int days, string date) => F($"Due in {EnDays(days)}, {date}", $"موعدها بعد {ArDays(days)}، {date}");
    public string DueOn(string date) => F($"Due {date}", $"موعدها {date}");
    public string DotOne => L(", bills due soon", "، فواتير موعدها قريب");
    public string DotAll(int n) => F($", {n} due soon", $"، فواتير موعدها قريب: {n}");
    public string DueText(DueBill due, Planner planner)
    {
        var days = planner.DaysTo(due);
        var date = Date(due.Date);
        return due.IsPaid ? WasDue(date)
            : days < 0 ? Late(-days, date)
            : days == 0 ? DueToday
            : days == 1 ? DueTomorrow(date)
            : days <= Planner.SoonDays ? DueIn(days, date)
            : DueOn(date);
    }

    /* Groceries */
    public string FoodIn(string month) => F($"Planned for groceries in {month}", $"مخطط البقالة في {month}");
    public string Weekly(string x) => F($"About {x} a week.", $"حوالي {x} في الأسبوع.");
    public string FoodLater(string month) => F($"You can add receipts when {month} starts.", $"يمكنك إضافة الإيصالات عندما يبدأ {month}.");
    public string FoodOver => L("Over your grocery plan", "تجاوزت خطة البقالة");
    public string FoodLeft => L("Left for groceries", "المتبقي للبقالة");
    public string SpentOf(string x) => F($"{x} spent of", $"صُرف {x} من");
    public string Planned(string x) => F($"{x} planned", $"{x} مخططة");
    public string LastWeek(string x) => F($"That is about {x} a week.", $"أي حوالي {x} في الأسبوع.");
    public string LastDays(int n) => F($"It has to last {n} more days.", $"يجب أن يكفي {ArDays(n)}.");
    public string LastNight => L("It has to last until tonight.", "يجب أن يكفي حتى الليلة.");
    public string NoReceipts => L("No receipts yet. Take a photo of your next receipt to see what the money goes on.", "لا توجد إيصالات بعد. صوّر إيصالك القادم لترى على ماذا تصرف.");
    public string Spent => L("spent", "المصروف");
    public string ByKind => L("Groceries by category", "البقالة حسب النوع");
    public string SpentOn => L("What you spent it on", "على ماذا صرفت");
    public string Receipts => L("Receipts", "الإيصالات");
    public string NoShop => L("Unknown store", "متجر غير معروف");
    public string Products(int n) => arabic ? ArCount(n, "منتج واحد", "منتجان", "منتجات", "منتجاً") : n == 1 ? "1 product" : $"{n} products";
    public string ReceiptSub(DateOnly date, int products) => $"{Date(date)}{L(",", "،")} {Products(products)}";
    public string Name(Category category) => category switch
    {
        Category.Dairy => L("Milk and eggs", "حليب وبيض"),
        Category.Meat => L("Meat and fish", "لحوم وأسماك"),
        Category.Veg => L("Fruit and vegetables", "خضار وفواكه"),
        Category.Bread => L("Bread, pasta, rice", "خبز ومعكرونة وأرز"),
        Category.Snacks => L("Snacks and drinks", "تسالي ومشروبات"),
        Category.Ready => L("Frozen and ready meals", "مجمدات ووجبات جاهزة"),
        Category.Out => L("Eating out", "الأكل خارج المنزل"),
        Category.Home => L("Household and hygiene", "المنزل والنظافة"),
        _ => L("Other", "غير ذلك")
    };

    /* Graphs */
    public string Expenses(string month) => F($"Expenses in {month}", $"مصاريف {month}");
    public string Gone(string a, string b) => F($"{a} already paid, {b} still to come", $"دُفع {a} وبقي {b}");
    public string NotGone => L("Nothing paid yet", "لم يُدفع شيء بعد");
    public string Left => L("Left", "المتبقي");
    public string LeftSmall => L("left", "المتبقي");
    public string MissSmall => L("missing", "الناقص");
    public string LeftBig(string x) => F($"{x} left", $"يبقى {x}");
    public string MissBig(string x) => F($"{x} missing", $"ينقص {x}");
    public string Goes(string month) => F($"Where your money goes in {month}", $"أين يذهب مالك في {month}");
    public string AddBoth => L("Add your salary and your expenses to see them here.", "أضف راتبك ومصاريفك لتراها هنا.");
    public string Both(string a, string b) => F($"{a} and {b}", $"{a} و{b}");
    public string CarryNote(string next, string x, string now) => F($"{next} starts with the {x} left from {now}.", $"يبدأ {next} بمبلغ {x} المتبقي من {now}.");
    public string Biggest(string month) => F($"Biggest expenses in {month}", $"أكبر المصاريف في {month}");
    public string Smaller(int n) => arabic ? ArCount(n, "مصروف أصغر", "مصروفان أصغر", "مصاريف أصغر", "مصروفاً أصغر") : $"{n} smaller ones";

    /* The sheet for bills, things to buy, the salary and the grocery plan */
    public string FieldName => L("Name", "الاسم");
    public string NameErr => L("Enter a name.", "أدخل اسماً.");
    public string PriceErr => L("Enter an amount above 0.", "أدخل مبلغاً أكبر من 0.");
    public string AmountErr => L("Enter an amount.", "أدخل مبلغاً.");
    public string Where => L("Where to buy it", "من أين ستشتريه");
    public string WhereHint => L("Store or website", "متجر أو موقع");
    public string Due => L("Due date", "آخر موعد للدفع");
    public string YourSalary => L("Your salary", "راتبك");
    public string ChangeIt(string name) => F($"Change {name}", $"تعديل {name}");
    public string NewBill => L("Add a bill", "إضافة فاتورة");
    public string NewItem => L("Add something to buy", "إضافة شيء للشراء");
    public string AfterTax => L("Each month, after tax", "كل شهر، بعد الضريبة");
    public string StartLabel(string month) => F($"Left from {month}", $"المتبقي من {month}");
    public string StartNote => L("What you still had when this month began. Leave it empty if you don't know.", "المبلغ الذي بقي معك عندما بدأ هذا الشهر. اتركه فارغاً إذا كنت لا تعرفه.");
    public string EachMonth => L("Planned each month", "المخطط كل شهر");
    public string Amount => L("Amount", "المبلغ");
    public string Price => L("Price", "السعر");
    public string Often => L("How often", "التكرار");
    public string BuyIn => L("Buy it in", "الشراء في");
    public string Always => L("Every month", "كل شهر");
    public string Once => L("Only once", "مرة واحدة");
    public string DueErr(string a, string b) => F($"Choose a date in {a} or {b}.", $"اختر تاريخاً في {a} أو {b}.");
    public string AddedPaid(string name) => F($"Added {name} as already paid", $"تمت إضافة {name} كفاتورة مدفوعة");
    public string Added(string name) => F($"Added {name}", $"تمت إضافة {name}");
    public string Deleted(string name) => F($"Deleted {name}", $"تم حذف {name}");
    public string Ends(string name, string month) => F($"{name} is paid for {month} and stops after that", $"{name} مدفوعة في {month} وتتوقف بعده");
    public string PaidStays(string x, string month) => F(
        $"{x} is already paid for {month} and stays that way. A new amount counts for the bills after it. To correct {month}, mark it as not paid first.",
        $"دُفع {x} عن {month} ويبقى كما هو. يُحسب المبلغ الجديد للفواتير التالية. لتصحيح {month}، ألغِ علامة الدفع أولاً.");
    public string[] BillNames => arabic
        ? ["الإيجار", "الهاتف", "الإنترنت", "الكهرباء", "التأمين", "النادي الرياضي"]
        : ["Rent", "Phone", "Internet", "Electricity", "Insurance", "Gym"];

    /* Suggestions */
    public string TipSalary => L("Add your salary", "أضف راتبك");
    public string TipSalaryText => L("Then you can see what is left each month.", "عندها ترى كم يبقى لك كل شهر.");
    public string TipSalaryGo => L("Add salary", "إضافة الراتب");
    public string TipBills => L("Add your bills", "أضف فواتيرك");
    public string TipBillsText => L("Rent, phone, insurance: whatever you pay every month.", "الإيجار والهاتف والتأمين: كل ما تدفعه كل شهر.");
    public string TipFood => L("Plan your groceries", "خطط للبقالة");
    public string TipFoodText => L("Choose how much you want to spend on them each month.", "حدد كم تريد أن تصرف عليها كل شهر.");
    public string TipFoodGo => L("Set the amount", "تحديد المبلغ");
    public string TipStart => L("How much do you have left?", "كم بقي معك؟");
    public string TipStartText => L("You haven't opened the plan for a while, so money from before is not counted.", "لم تفتح الخطة منذ فترة، لذلك لا يُحسب المال المتبقي من قبل.");
    public string TipStartGo => L("Add it", "إضافته");
    private string Short(string month, string x) => F($"{month} is {x} short.", $"ينقصك {x} في {month}.");
    public string TipMove(string name, string month) => F($"Buy {name} in {month}", $"اشترِ {name} في {month}");
    public string TipMoveText(string shortMonth, string x, string month) => F($"{Short(shortMonth, x)} In {month} there is enough for it.", $"{Short(shortMonth, x)} في {month} يوجد ما يكفي.");
    public string TipMoveGo => L("Move it", "نقل");
    public string Moved(string name, string month) => F($"Moved {name} to {month}", $"تم نقل {name} إلى {month}");
    public string TipPrice(string name, string x) => F($"Look for {name} at {x}", $"ابحث عن {name} بسعر {x}");
    public string TipPriceText(string month, string x) => F($"{Short(month, x)} At this price everything fits.", $"{Short(month, x)} بهذا السعر يكفي المال لكل شيء.");
    public string TipPriceGo => L("Use this price", "استخدام هذا السعر");
    public string Priced(string name) => F($"Changed the price of {name}", $"تم تغيير سعر {name}");
    public string TipDrop(string name) => F($"Leave out {name} for now", $"أجّل {name} الآن");
    public string TipDropText(string month, string x) => F($"{Short(month, x)} Without it, everything else fits.", $"{Short(month, x)} بعد التأجيل يكفي المال للباقي.");
    public string TipDropGo => L("Remove it", "إزالة");
    public string Dropped(string name) => F($"Removed {name}", $"تمت إزالة {name}");
    public string TipCut(string x) => F($"Cut {x} from your plan", $"خفّض خطتك بمقدار {x}");
    public string TipCutText => L("Your plan costs more than you earn. Lower a bill or leave out a few things.", "خطتك أكبر من دخلك. خفّض فاتورة أو أجّل بعض الأشياء.");
    public string TipEarlyText(string x, string month) => F($"{x} is still free in {month}, so you don't have to wait.", $"ما زال لديك {x} في {month}، فلا داعي للانتظار.");
    public string TipSave(string x, string month) => F($"Put {x} aside in {month}", $"وفّر {x} في {month}");
    public string TipSaveText => L("Everything on your list still fits.", "يبقى المال كافياً لكل ما في قائمتك.");
    public string TipSaveGo => L("Add savings", "إضافة التوفير");
    public string Saved => L("Added savings to your plan", "تمت إضافة التوفير إلى خطتك");
    public string TipSaveLess(string x, string month) => F($"Save only {x} in {month}", $"وفّر {x} فقط في {month}");
    public string TipSaveNone(string month) => F($"Save nothing in {month}", $"لا توفّر في {month}");
    public string TipSaveNoneNow => L("Pause your savings for now", "أوقف التوفير مؤقتاً");
    public string TipSaveLessText(string month, string x) => F($"{Short(month, x)} With less put aside, everything fits.", $"{Short(month, x)} إذا وفّرت أقل يكفي المال لكل شيء.");
    public string TipSaveLessGo => L("Save less", "توفير أقل");
    public string SavedLess => L("Changed your savings", "تم تغيير التوفير");
    public string Savings => L("Savings", "التوفير");
    public string TipPace => L("Slow down a little", "خفّف قليلاً");
    public string TipPaceText(string month, string x) => F($"If you go on like this, {month} ends at about {x}. Plan your meals for the week and buy only what is on the list.", $"إذا استمررت هكذا، ينتهي {month} بحوالي {x}. خطط وجباتك للأسبوع واشترِ ما في القائمة فقط.");
    public string TipSnacks(string x) => F($"Snacks and drinks cost {x}", $"التسالي والمشروبات كلّفت {x}");
    public string TipSnacksText(string percent, string x) => F($"That is {percent} of your groceries. With half as many, {x} a month would be enough.", $"هذا {percent} من بقالتك. بنصف الكمية يكفيك {x} في الشهر.");
    public string TipLess => L("You may need less for groceries", "قد تحتاج أقل للبقالة");
    public string TipLessText(string month, string x, string enough, string free) => F($"At this pace {month} ends at about {x}. With {enough} planned, {free} more is free each month.", $"بهذا المعدل ينتهي {month} بحوالي {x}. إذا خططت {enough} يبقى لك {free} أكثر كل شهر.");
    public string TipPlan(string x) => F($"Plan {x}", $"اعتماد {x}");
    public string FoodNow(string x) => F($"Groceries are now {x} a month", $"البقالة الآن {x} في الشهر");

    /* Receipts */
    public string Scan => L("Add a receipt", "إضافة إيصال");
    public string Shoot => L("Take a photo", "التقاط صورة");
    public string Choose => L("Choose a photo or screenshot", "اختيار صورة أو لقطة شاشة");
    public string Type => L("Type it in", "كتابته يدوياً");
    public string ScanNote => L("Gemini reads the photo and sorts the products. The app keeps only the list, not the photo.", "يقرأ Gemini الصورة ويرتّب المنتجات. يحفظ التطبيق القائمة فقط، لا الصورة.");
    public string Reading => L("Reading your receipt", "جارٍ قراءة الإيصال");
    public string YourReceipt => L("Your receipt", "إيصالك");
    public string Minute => L("This can take up to a minute.", "قد يستغرق هذا دقيقة.");
    public string CheckIt => L("Check the receipt", "راجع الإيصال");
    public string ReceiptTitle => L("Receipt", "إيصال");
    public string Store => L("Store", "المتجر");
    public string DateLabel => L("Date", "التاريخ");
    public string AddLine => L("Add a line", "إضافة سطر");
    public string Total => L("Total", "المجموع");
    public string ToFood => L("Add to groceries", "إضافة إلى البقالة");
    public string DropReceipt => L("Delete receipt", "حذف الإيصال");
    public string DroppedReceipt => L("Deleted the receipt", "تم حذف الإيصال");
    public string SavedReceipt => L("Saved the receipt", "تم حفظ الإيصال");
    public string AddedFrom(string x, string store) => F($"Added {x} from {store}", $"تمت إضافة {x} من {store}");
    public string Product => L("Product", "المنتج");
    public string RemoveLine(string name) => F($"Remove {name}", $"إزالة {name}");
    public string LineWord => L("line", "السطر");
    public string Kind => L("Category", "النوع");
    public string NeedLine => L("Add at least one product with a price.", "أضف منتجاً واحداً على الأقل مع سعره.");
    public string Match => L("Matches the total on the receipt.", "يطابق المجموع على الإيصال.");
    public string Off(string total, string by, bool more) => arabic
        ? F("", $"المجموع على الإيصال {total}، أي {(more ? "أكثر" : "أقل")} بمقدار {by}. راجع السطور.")
        : $"The receipt says {total}, that is {by} {(more ? "more" : "less")}. Check the lines.";
    public string OldDate(string date, string month) => F($"The receipt is from {date}. It is saved with today's date so it counts for {month}.", $"تاريخ الإيصال {date}. سيُحفظ بتاريخ اليوم ليُحسب في {month}.");
    public string NoDate => L("No date found, so today is used.", "لم نجد تاريخاً، لذلك استخدمنا تاريخ اليوم.");
    public string NoName => L("No name", "بدون اسم");
    public string Problem(ReceiptProblem problem) => problem switch
    {
        ReceiptProblem.NoKey => L("Add your Gemini key in Settings first. Then photos can be read.", "أضف مفتاح Gemini في الإعدادات أولاً، ثم يمكن قراءة الصور."),
        ReceiptProblem.BadKey => L("Your Gemini key does not work. Check it in Settings.", "مفتاح Gemini لا يعمل. تحقق منه في الإعدادات."),
        ReceiptProblem.NoModel => L("Your key cannot use this Gemini model. Choose another one in Settings.", "لا يمكن لمفتاحك استخدام نموذج Gemini هذا. اختر نموذجاً آخر في الإعدادات."),
        ReceiptProblem.Quota => L("You have reached the limit for this Gemini model. Wait a little, choose another model in Settings, or type the receipt in.", "وصلت إلى حد الاستخدام لنموذج Gemini هذا. انتظر قليلاً، أو اختر نموذجاً آخر في الإعدادات، أو اكتب الإيصال يدوياً."),
        ReceiptProblem.Offline => L("Gemini cannot be reached. Check your internet connection, or type the receipt in.", "تعذّر الوصول إلى Gemini. تحقق من الإنترنت، أو اكتب الإيصال يدوياً."),
        ReceiptProblem.BadImage => L("This file cannot be read. Use a JPG or PNG photo.", "لا يمكن قراءة هذا الملف. استخدم صورة JPG أو PNG."),
        ReceiptProblem.Empty => L("No products found. Take the photo closer and with more light, or type the receipt in.", "لم نجد أي منتجات. صوّر من مسافة أقرب وبضوء أقوى، أو اكتب الإيصال يدوياً."),
        _ => L("That did not work. Try again, or type the receipt in.", "لم ينجح ذلك. حاول مرة أخرى، أو اكتب الإيصال يدوياً.")
    };
    public string ToSettings => L("Open Settings", "فتح الإعدادات");

    /* Gemini key */
    public string KeyLabel => L("Gemini API key", "مفتاح Gemini API");
    public string KeyPaste => L("Paste your key", "الصق المفتاح هنا");
    public string KeyGet => L("Get a free key", "احصل على مفتاح مجاني");
    public string KeyWhy => L("Gemini reads your receipt photos with your own key. The key is saved on this device only.", "يقرأ Gemini صور إيصالاتك بمفتاحك الخاص. يُحفظ المفتاح على هذا الجهاز فقط.");
    public string KeySaved => L("Key saved", "تم حفظ المفتاح");
    public string KeyGone => L("Key removed", "تمت إزالة المفتاح");
    public string KeyRefused => L("Google does not accept this key.", "لا تقبل Google هذا المفتاح.");
    public string KeyBad => L("This does not look like a Gemini key.", "هذا لا يبدو كمفتاح Gemini.");
    public string ModelLabel => L("Gemini model", "نموذج Gemini");
    public string ModelAuto => L("Automatic", "اختيار تلقائي");
    public string ModelNote => L("Automatic uses Google's current Flash model. Some other models only work with a paid Google plan.", "الاختيار التلقائي يستخدم نموذج Flash الحالي من Google. بعض النماذج الأخرى تعمل فقط مع اشتراك مدفوع لدى Google.");
    public string ModelGone => L("Your key cannot use this model any more. Choose another one.", "لم يعد بإمكان مفتاحك استخدام هذا النموذج. اختر نموذجاً آخر.");
    public string ModelsLoading => L("Loading the models", "جارٍ تحميل النماذج");
    public string ModelNeedsKey => L("Add your key first. Then you can choose a model.", "أضف مفتاحك أولاً، ثم يمكنك اختيار نموذج.");
    public string ModelsOffline => L("The models could not be loaded. Check your internet connection and open Settings again.", "تعذّر تحميل النماذج. تحقق من الإنترنت وافتح الإعدادات مرة أخرى.");
    public string Usage => L("Gemini usage", "استخدام Gemini");
    public string PhotosUsed(int n) => n == 0 ? L("No photos this month", "لا صور هذا الشهر")
        : arabic ? ArCount(n, "صورة واحدة", "صورتان", "صور", "صورة") + " هذا الشهر" : n == 1 ? "1 photo this month" : $"{n} photos this month";
    public string KeyNote => L("Read with your own key. Google sets the limit.", "تُقرأ بمفتاحك الخاص. تحدد Google الحد المسموح.");
    public string NoKeyYet => L("No key yet", "لا يوجد مفتاح بعد");
    public string AddKey => L("Add a key", "إضافة مفتاح");

    /* Top bar */
    public string Menu => L("Menu", "القائمة");
    public string MiniLabel(string month, string x) => F($"What is left in {month}: {x}", $"المتبقي في {month}: {x}");
    public string XOfY(string a, string b) => F($"{a} of {b}", $"{a} من {b}");
    public string BillsPaid => L("Bills paid", "فواتير مدفوعة");
    public string ThingsBought => L("Things bought", "مشتريات تمت");
    public string FoodSpent => L("Groceries spent", "مصروف البقالة");
    public string SeeGraphs => L("See all graphs", "عرض كل الرسوم");

    /* My info, settings, about */
    public string Me => L("My info", "معلوماتي");
    public string Settings => L("Settings", "الإعدادات");
    public string About => L("About", "حول التطبيق");
    public string YourName => L("Your name", "اسمك");
    public string Photo => L("Change photo", "تغيير الصورة");
    public string AddPhoto => L("Add photo", "إضافة صورة");
    public string RemovePhoto => L("Remove photo", "إزالة الصورة");
    public string SalaryWord => L("Salary", "الراتب");
    public string AMonth(string x) => F($"{x} a month", $"{x} في الشهر");
    public string NotSet => L("Not added yet", "لم تتم إضافته بعد");
    public string Safe => L("Keep your plan safe", "احفظ خطتك");
    public string SafeText => L("Your plan is only on this phone. Save a copy now and then, so you still have it if you lose the phone.", "خطتك على هذا الهاتف فقط. احفظ نسخة من وقت إلى آخر، لتبقى معك إذا ضاع الهاتف.");
    public string Copy => L("Save a copy", "حفظ نسخة");
    public string Restore => L("Open a saved copy", "فتح نسخة محفوظة");
    public string Restored => L("Opened the saved copy", "تم فتح النسخة المحفوظة");
    public string NotACopy => L("This file is not a copy of your plan.", "هذا الملف ليس نسخة من خطتك.");
    public string Language => L("Language", "اللغة");
    public string Look => L("Appearance", "المظهر");
    public string Auto => L("Auto", "تلقائي");
    public string Light => L("Light", "فاتح");
    public string Dark => L("Dark", "داكن");
    public string AboutText => L("A matmoura is a Syrian money box. This one plans your spending for this month and the next.", "خطط راتبك وفواتيرك ومشترياتك لهذا الشهر والشهر القادم.");
    public string Version(string number) => F($"Version {number}", $"الإصدار {number}");
    public string Developer => L("Developer", "المطوّر");
    public string DevName => L("Rami Alkhateeb", "رامي الخطيب");
    public string DevText => L("A senior software engineer with 8 years building enterprise systems across Syria, the UAE and Germany.", "مهندس برمجيات أول، ثماني سنوات في بناء أنظمة المؤسسات بين سوريا والإمارات وألمانيا.");
    public string Website => L("Website", "الموقع");
    public string NoPage => L("This page does not exist.", "هذه الصفحة غير موجودة.");
}
