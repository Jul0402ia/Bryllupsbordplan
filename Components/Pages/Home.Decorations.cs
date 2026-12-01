using Bryllupsbordplan.Domain;
using Microsoft.JSInterop;

namespace Bryllupsbordplan.Components.Pages;

public partial class Home
{
    private void OpenDecorationPicker() => _dialog = DialogKind.AddDecoration;

    private Task AddDecorationAsync(DecorationKind kind) => ApplyDialogAsync(() => Plans.AddDecorationAsync(kind));

    [JSInvokable]
    public Task MoveDecoration(Guid id, double x, double y) =>
        InvokeAsync(() => ApplyAsync(() => Plans.MoveDecorationAsync(id, new RoomPoint(x, y)), ShowNotice));

    [JSInvokable]
    public Task ResizeDecoration(Guid id, int width, int depth) =>
        InvokeAsync(() => ApplyAsync(() => Plans.ResizeDecorationAsync(id, new DecorationSize(width, depth)), ShowNotice));

    [JSInvokable]
    public Task RotateDecoration(Guid id) => InvokeAsync(() => RotateDecorationAsync(id));

    private Task RotateDecorationAsync(Guid id) => ApplyAsync(() => Plans.RotateDecorationAsync(id), ShowNotice);

    private Task DeleteDecorationAsync(Guid id) => ApplyAsync(() => Plans.DeleteDecorationAsync(id), ShowNotice);
}
