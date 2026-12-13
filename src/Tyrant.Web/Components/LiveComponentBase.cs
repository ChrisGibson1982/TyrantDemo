using Microsoft.AspNetCore.Components;
using Tyrant.Core.Engine;

namespace Tyrant.Web.Components;

/// <summary>Re-renders whenever any run changes, so pages stay live without refreshing.</summary>
public abstract class LiveComponentBase : ComponentBase, IDisposable
{
    private bool _disposed;

    [Inject] public RunCoordinator Coordinator { get; set; } = default!;

    protected override void OnInitialized()
    {
        Coordinator.Changed += OnCoordinatorChanged;
        OnLiveInitialized();
    }

    protected virtual void OnLiveInitialized() { }

    private void OnCoordinatorChanged()
    {
        if (_disposed) return;
        try
        {
            _ = InvokeAsync(() =>
            {
                if (!_disposed) StateHasChanged();
            });
        }
        catch (ObjectDisposedException)
        {
            // The circuit has gone; nothing to update.
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Coordinator.Changed -= OnCoordinatorChanged;
        GC.SuppressFinalize(this);
    }
}
