using Bryllupsbordplan.Application;
using Microsoft.JSInterop;

namespace Bryllupsbordplan.Components.Pages;

public partial class Home
{
    private Guid? _chairTableId;
    private TableView? ChairTable => _chairTableId is Guid id
        ? _plan.Tables.FirstOrDefault(table => table.Id == id) : null;

    private void BeginChairMovement(Guid tableId)
    {
        _selectedGuestId = null;
        _chairTableId = tableId;
    }

    private void EndChairMovement() => _chairTableId = null;

    [JSInvokable]
    public Task MoveChair(Guid tableId, Guid seatId, int steps) => InvokeAsync(async () =>
    {
        if (_chairTableId == tableId && _dialog == DialogKind.None)
            await ApplyAsync(() => Plans.MoveChairAsync(tableId, seatId, steps), ShowNotice);
    });
}
