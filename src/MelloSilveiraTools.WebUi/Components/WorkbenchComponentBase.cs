using MelloSilveiraTools.WebUi.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace MelloSilveiraTools.WebUi.Components;

/// <summary>
/// Shared base component for workbench tabs providing re-entrant busy tracking,
/// centralized error reporting, destructive-action confirmation, and disposal cancellation.
/// </summary>
public abstract class WorkbenchComponentBase : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _disposeCts = new();
    private int _busyDepth;

    /// <summary>Injected typed API client service.</summary>
    [Inject]
    protected ApiClientService ApiClient { get; set; } = default!;

    /// <summary>Injected JS runtime for lightweight browser confirmations.</summary>
    [Inject]
    protected IJSRuntime JsRuntime { get; set; } = default!;

    /// <summary>Callback raised whenever this tab emits a status or error notification.</summary>
    [Parameter]
    public EventCallback<(string Message, bool IsError)> OnStatus { get; set; }

    /// <summary>Gets whether one or more async operations are currently running in this component.</summary>
    protected bool IsBusy => _busyDepth > 0;

    /// <summary>Gets a cancellation token that cancels automatically when this component is disposed.</summary>
    protected CancellationToken ComponentToken => _disposeCts.Token;

    /// <summary>Emits a status or error banner message to the parent layout.</summary>
    protected Task NotifyAsync(string message, bool isError) =>
        OnStatus.InvokeAsync((message, isError));

    /// <summary>
    /// Executes an asynchronous action while maintaining a re-entrant busy counter and
    /// surfacing unexpected errors via <see cref="NotifyAsync"/>.
    /// </summary>
    protected async Task RunBusyAsync(Func<Task> action, string errorPrefix)
    {
        _busyDepth++;
        try
        {
            await action();
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            await NotifyAsync($"{errorPrefix}: {ex.Message}", isError: true);
        }
        finally
        {
            _busyDepth--;
        }
    }

    /// <summary>Prompts the user with a native confirmation dialog before executing a destructive operation.</summary>
    protected async Task<bool> ConfirmActionAsync(string message)
    {
        try
        {
            return await JsRuntime.InvokeAsync<bool>("confirm", ComponentToken, message);
        }
        catch (Exception ex) when (ex is JSException or OperationCanceledException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public virtual void Dispose()
    {
        _disposeCts.Cancel();
        _disposeCts.Dispose();
        GC.SuppressFinalize(this);
    }
}
