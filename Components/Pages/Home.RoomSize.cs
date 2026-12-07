using System.Globalization;
using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Components.Pages;

public partial class Home
{
    private string _draftRoomWidth = "";
    private string _draftRoomDepth = "";
    private string RoomSizeLabel => $"{FormatMetres(_plan.RoomSize.Width)} × {FormatMetres(_plan.RoomSize.Depth)} m";

    private void OpenRoomSize()
    {
        _draftRoomWidth = FormatMetres(_plan.RoomSize.Width);
        _draftRoomDepth = FormatMetres(_plan.RoomSize.Depth);
        _dialog = DialogKind.EditRoomSize;
    }

    private Task SaveRoomSizeAsync()
    {
        if (!TryReadMetres(_draftRoomWidth, out int width) || !TryReadMetres(_draftRoomDepth, out int depth))
        {
            _dialogError = "Angiv bredde og længde i meter med højst to decimaler, f.eks. 12,8.";
            return Task.CompletedTask;
        }

        return ApplyDialogAsync(() => Plans.ResizeRoomAsync(new RoomSize(width, depth)));
    }

    private static string FormatMetres(int centimetres) =>
        (centimetres / 100m).ToString("0.##", CultureInfo.GetCultureInfo("da-DK"));

    private static bool TryReadMetres(string text, out int centimetres)
    {
        centimetres = 0;
        if (!decimal.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out decimal metres) || metres > int.MaxValue / 100m)
            return false;

        decimal value = metres * 100;
        if (value != decimal.Truncate(value))
            return false;

        centimetres = (int)value;
        return true;
    }
}
