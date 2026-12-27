using Matmoura.Shared;
using Matmoura.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Matmoura.Web.Components;

/// <summary>A page or part of one that shows the plan and redraws when it changes.</summary>
public abstract class AppComponent : ComponentBase, IDisposable
{
    [Inject] protected AppState State { get; set; } = null!;
    [Inject] protected NavigationManager Nav { get; set; } = null!;
    [Inject] protected IJSInProcessRuntime Js { get; set; } = null!;

    protected Texts T => State.T;
    protected Planner Planner => State.Planner;

    protected override void OnInitialized() => State.Changed += Redraw;
    private void Redraw() => InvokeAsync(StateHasChanged);

    public virtual void Dispose()
    {
        State.Changed -= Redraw;
        GC.SuppressFinalize(this);
    }
}
