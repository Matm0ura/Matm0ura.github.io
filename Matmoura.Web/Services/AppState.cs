using System.Text.Json;
using System.Text.Json.Serialization;
using Matmoura.Shared;
using Microsoft.JSInterop;

namespace Matmoura.Web.Services;

/// <summary>What the sheet at the bottom is open for.</summary>
public enum Editing { Item, Bill, Salary, Food, Savings }
/// <remarks>Not a record: opening the same thing again is a new sheet.</remarks>
public sealed class EditTarget(Editing kind, Item? item = null, DueBill? bill = null)
{
    public Editing Kind => kind;
    public Item? Item => item;
    public DueBill? Bill => bill;
}

/// <summary>The user's name and picture, for the menu.</summary>
public sealed record Profile(string Name = "", string Photo = "");

[JsonSerializable(typeof(Profile))]
internal sealed partial class ProfileJson : JsonSerializerContext;

/// <summary>
/// The plan and the settings, kept in the browser's storage on this device, plus what is open on the screen.
/// Pages redraw on <see cref="Changed"/>.
/// </summary>
public sealed class AppState(IJSInProcessRuntime js)
{
    private const string PlanKey = "matmoura.plan", OldPlanKey = "matmoura.plan.unreadable", ProfileKey = "matmoura.me";
    // The same names as in NxtTask and NxtWeek.
    private const string LanguageKey = "nxt.language", LookKey = "nxt.theme", GeminiKey = "nxt.ai.key", ModelKey = "nxt.ai.model";
    private static readonly TimeSpan ToastTime = TimeSpan.FromSeconds(7);

    private string? _saved;
    private int _toastNumber;

    public event Action? Changed;

    public Plan Plan { get; private set; } = new() { Month = new Month(2000, 1) };
    public Planner Planner { get; private set; } = null!;
    public Texts T { get; private set; } = new(false);
    public Profile Me { get; private set; } = new();
    public string Look { get; private set; } = "system";
    public string Key { get; private set; } = "";

    /// <summary>The Gemini model that reads receipts. Empty for the automatic choice.</summary>
    public string Model { get; private set; } = "";

    /// <summary>The month on the screen: 0 is this one, 1 is the next.</summary>
    public int Month { get; private set; }

    public string? Toast { get; private set; }
    public Action? ToastUndo { get; private set; }

    public EditTarget? Edit { get; private set; }

    /// <summary>The receipt sheet: open for a new one when <see cref="OpenReceipt"/> is null.</summary>
    public bool ReceiptOpen { get; private set; }
    public Receipt? OpenReceipt { get; private set; }

    public string MonthName(int month) => T.Name(Planner.At(month));

    /* Start, and coming back later */

    public void Load()
    {
        T = new Texts(js.Invoke<string>("matmoura.language") == "ar");
        js.InvokeVoid("matmoura.setLanguage", T.Code);
        Look = Read(LookKey) is "light" or "dark" ? Read(LookKey)! : "system";
        Key = Read(GeminiKey) ?? "";
        Model = Read(ModelKey) ?? "";
        Me = ReadProfile();
        _saved = Read(PlanKey);
        var plan = Plan.FromJson(_saved);
        Use(plan ?? new Plan { Month = Shared.Month.Of(Now) });
        if (plan is null && !string.IsNullOrEmpty(_saved))
        {
            // Never write over something that might still be rescued.
            Write(OldPlanKey, _saved);
            Say(T.Unreadable);
        }
        js.InvokeVoid("matmoura.watch", DotNetObjectReference.Create(this));
    }

    /// <summary>Another day may have begun, or the plan may have been changed in a second window.</summary>
    [JSInvokable]
    public void ComeBack()
    {
        var saved = Read(PlanKey);
        var other = saved != _saved ? Plan.FromJson(saved) : null;
        if (other is null && Planner.Today == Now) return;
        if (other is not null) _saved = saved;
        HideToast();
        Use(other ?? Plan);
        Changed?.Invoke();
    }

    private static DateOnly Now => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Shows the plan as of today, moved on to the new month if one has begun.</summary>
    private void Use(Plan plan)
    {
        var today = Now;
        var current = Planner.MoveTo(plan, Shared.Month.Of(today));
        if (current.Month != Plan.Month) Month = 0;
        Plan = current;
        Planner = new Planner(current, today);
        if (current != plan) Save();
    }

    /* Changing the plan */

    /// <summary>
    /// Changes the plan and saves it. With a message, the change can be undone from there. Undo only ever reverses the
    /// latest change, so any other change takes the message away.
    /// </summary>
    public void Change(Plan plan, string? message = null)
    {
        var before = Plan;
        HideToast();
        Use(plan);
        if (Save() && message is not null) Say(message, () => Change(before));
        Changed?.Invoke();
    }

    /// <summary>Counts a photo Gemini has read. Not a change to undo.</summary>
    public void CountPhoto()
    {
        Use(Plan with { Photos = Plan.Photos + 1 });
        Save();
    }

    private bool Save()
    {
        var json = Plan.ToJson();
        if (!Write(PlanKey, json)) return false;
        _saved = json;
        return true;
    }

    public void ShowMonth(int month)
    {
        Month = Math.Clamp(month, 0, 1);
        Changed?.Invoke();
    }

    /* Settings */

    public void SetLanguage(string code)
    {
        if (!Write(LanguageKey, code)) return;
        HideToast();
        T = new Texts(code == "ar");
        js.InvokeVoid("matmoura.setLanguage", T.Code);
        Changed?.Invoke();
    }

    public void SetLook(string look)
    {
        if (!Write(LookKey, look)) return;
        Look = look;
        js.InvokeVoid("matmoura.setTheme", look);
        Changed?.Invoke();
    }

    public void SetKey(string key)
    {
        if (!Write(GeminiKey, key)) return;
        Key = key;
        Say(key == "" ? T.KeyGone : T.KeySaved);
    }

    public void SetModel(string model)
    {
        if (!Write(ModelKey, model)) return;
        Model = model;
        Changed?.Invoke();
    }

    public void SetMe(Profile me)
    {
        if (!Write(ProfileKey, JsonSerializer.Serialize(me, ProfileJson.Default.Profile))) return;
        Me = me;
        Changed?.Invoke();
    }

    private Profile ReadProfile()
    {
        try { return JsonSerializer.Deserialize(Read(ProfileKey) ?? "{}", ProfileJson.Default.Profile) is { Name: not null, Photo: not null } me ? me : new(); }
        catch (JsonException) { return new(); }
    }

    /* The message at the bottom */

    public async void Say(string message, Action? undo = null)
    {
        var number = ++_toastNumber;
        (Toast, ToastUndo) = (message, undo);
        Changed?.Invoke();
        await Task.Delay(ToastTime);
        if (number != _toastNumber) return;
        HideToast();
        Changed?.Invoke();
    }

    public void HideToast()
    {
        _toastNumber++;
        (Toast, ToastUndo) = (null, null);
    }

    /* Sheets */

    public void OpenEdit(EditTarget target) => Show(() => Edit = target);
    public void CloseEdit() => Show(() => Edit = null);
    public void OpenReceipts(Receipt? receipt = null) => Show(() => (ReceiptOpen, OpenReceipt) = (true, receipt));
    public void CloseReceipts() => Show(() => (ReceiptOpen, OpenReceipt) = (false, null));

    private void Show(Action change)
    {
        change();
        Changed?.Invoke();
    }

    /* Storage */

    private string? Read(string key)
    {
        try { return js.Invoke<string?>("localStorage.getItem", key); }
        catch (JSException) { return null; } // blocked by the browser
    }

    private bool Write(string key, string value)
    {
        try
        {
            js.InvokeVoid("localStorage.setItem", key, value);
            return true;
        }
        catch (JSException)
        {
            Say(T.NotSaved);
            return false;
        }
    }
}
