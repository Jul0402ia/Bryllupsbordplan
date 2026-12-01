using System.Globalization;
using Bryllupsbordplan.Application;
using Bryllupsbordplan.Domain;
using Microsoft.JSInterop;

namespace Bryllupsbordplan.Components.Pages;

public partial class Home
{
    private Guid? _sizedDecorationId;
    private string _draftDecorationWidth = "";
    private string _draftDecorationDepth = "";

    private void OpenDecorationPicker() => _dialog = DialogKind.AddDecoration;

    private Task AddDecorationAsync(DecorationKind kind) => ApplyDialogAsync(() => Plans.AddDecorationAsync(kind));

    private void OpenDecorationSize(DecorationView decoration)
    {
        var footprint = decoration.Size.Orient(decoration.Rotation);
        _sizedDecorationId = decoration.Id;
        _draftDecorationWidth = footprint.Width.ToString(CultureInfo.InvariantCulture);
        _draftDecorationDepth = footprint.Height.ToString(CultureInfo.InvariantCulture);
        _dialog = DialogKind.EditDecorationSize;
    }

    private Task SaveDecorationSizeAsync()
    {
        if (_sizedDecorationId is not Guid id)
            return Task.CompletedTask;

        if (!int.TryParse(_draftDecorationWidth, NumberStyles.None, CultureInfo.InvariantCulture, out int width)
            || !int.TryParse(_draftDecorationDepth, NumberStyles.None, CultureInfo.InvariantCulture, out int depth)
            || width < RoomDecoration.MinimumSideCm || depth < RoomDecoration.MinimumSideCm)
        {
            _dialogError = $"Angiv begge mål i hele centimeter, mindst {RoomDecoration.MinimumSideCm} cm pr. side.";
            return Task.CompletedTask;
        }

        return ApplyDialogAsync(() => Plans.ResizeDecorationAsync(id, new DecorationSize(width, depth), requireExactSize: true));
    }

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
