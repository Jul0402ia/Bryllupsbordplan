using Bryllupsbordplan.Application;
using Bryllupsbordplan.Domain;
using Microsoft.JSInterop;

namespace Bryllupsbordplan.Components.Pages;

public partial class Home
{
    private TableJoin? _pendingJoin;
    private IReadOnlyList<AffectedGuest>? _joinPreview;

    [JSInvokable]
    public Task AttachTable(Guid movingId, Guid targetId, double x, double y, Guid? replacingNeighborId) => InvokeAsync(async () =>
    {
        if (Disabled || _dialog != DialogKind.None)
            return;

        var request = new TableJoin(movingId, targetId, new RoomPoint(x, y), replacingNeighborId);
        var affected = await PreviewJoinAsync(request, ShowNotice);
        if (Disabled || _dialog != DialogKind.None)
            return;

        if (affected is { Count: 0 })
        {
            await ApplyAsync(() => Plans.JoinTablesAsync(request, []), ShowNotice);
        }
        else if (affected is not null)
        {
            _pendingJoin = request;
            _joinPreview = affected;
            _dialogError = null;
            _dialog = DialogKind.JoinTables;
        }

        StateHasChanged();
    });

    private async Task<IReadOnlyList<AffectedGuest>?> PreviewJoinAsync(TableJoin request, Action<string> showError)
    {
        try
        {
            return await Plans.PreviewJoinAsync(request);
        }
        catch (PlanRuleException exception)
        {
            showError(exception.Message);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Could not preview table connection.");
            showError("Samlingen kunne ikke kontrolleres. Prøv igen.");
        }
        return null;
    }

    private async Task ConfirmJoinAsync()
    {
        if (_pendingJoin is not { } request || _joinPreview is null)
            return;

        var confirmedGuests = _joinPreview.Select(guest => guest.Id).ToArray();
        if (await ApplyAsync(() => Plans.JoinTablesAsync(request, confirmedGuests), error => _dialogError = error))
        {
            CloseDialog();
        }
        else
        {
            var refreshed = await PreviewJoinAsync(request, error =>
            {
                if (_pendingJoin == request)
                    _dialogError = error;
            });
            if (_pendingJoin == request)
                _joinPreview = refreshed;
        }
    }

    [JSInvokable]
    public Task RotateTable(Guid tableId) => InvokeAsync(() => RotateTableAsync(tableId));

    private Task RotateTableAsync(Guid tableId) => ApplyAsync(() => Plans.RotateTableAsync(tableId), ShowNotice);

    private Task SplitTablesAsync(TableConnectionView connection) =>
        ApplyAsync(() => Plans.SplitTablesAsync(connection.First.Id, connection.Second.Id), ShowNotice);
}
