using Bryllupsbordplan.Application;
using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Components.Pages;

public partial class Home
{
    private Guid _joinLeft;
    private Guid _joinRight;
    private bool _checkingJoin;
    private int _joinRequest;
    private IReadOnlyList<AffectedGuest>? _joinPreview;

    private IReadOnlyList<TableRowView> JoinableRows => _plan.Rows.Where(row => row.CanJoin).ToArray();

    private async Task OpenJoinAsync()
    {
        var rows = JoinableRows;
        if (rows.Count < 2)
            return;

        _joinLeft = rows[0].Id;
        _joinRight = rows[1].Id;
        _dialog = DialogKind.JoinTables;
        await UpdateJoinPreviewAsync();
    }

    private async Task UpdateJoinPreviewAsync()
    {
        int request = ++_joinRequest;
        _checkingJoin = true;
        _joinPreview = null;
        _dialogError = null;
        try
        {
            var preview = await Plans.PreviewJoinAsync(_joinLeft, _joinRight);
            if (request == _joinRequest)
                _joinPreview = preview;
        }
        catch (PlanRuleException exception)
        {
            if (request == _joinRequest)
                _dialogError = exception.Message;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Could not preview table connection.");
            if (request == _joinRequest)
                _dialogError = "Samlingen kunne ikke kontrolleres. Prøv igen.";
        }
        finally
        {
            if (request == _joinRequest)
                _checkingJoin = false;
        }
    }

    private async Task ConfirmJoinAsync()
    {
        if (_joinPreview is null)
            return;

        var confirmedGuests = _joinPreview.Select(guest => guest.Id).ToArray();
        if (await ApplyAsync(() => Plans.JoinTablesAsync(_joinLeft, _joinRight, confirmedGuests), error => _dialogError = error))
        {
            CloseDialog();
        }
        else
        {
            string? error = _dialogError;
            await UpdateJoinPreviewAsync();
            if (_dialog == DialogKind.JoinTables)
                _dialogError ??= error;
        }
    }

    private Task SplitTablesAsync(Guid leftId, Guid rightId) =>
        ApplyAsync(() => Plans.SplitTablesAsync(leftId, rightId), ShowNotice);
}
