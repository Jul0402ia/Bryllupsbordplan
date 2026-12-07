using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Components.Planner;

internal static class GuestNeedPalette
{
    internal static (string Name, string Hex) Get(GuestNeedColor color) => color switch
    {
        GuestNeedColor.Red => ("Rød", "#c62828"),
        GuestNeedColor.Orange => ("Orange", "#e36a14"),
        GuestNeedColor.Yellow => ("Gul", "#e7bb10"),
        GuestNeedColor.Green => ("Grøn", "#238247"),
        GuestNeedColor.Turquoise => ("Turkis", "#008c96"),
        GuestNeedColor.Blue => ("Blå", "#2457c5"),
        GuestNeedColor.Purple => ("Lilla", "#7738b4"),
        GuestNeedColor.Pink => ("Pink", "#ce4a89"),
        GuestNeedColor.Gray => ("Grå", "#69737c"),
        GuestNeedColor.Black => ("Sort", "#1a1b1e"),
        GuestNeedColor.White => ("Hvid", "#ffffff"),
        _ => ("Brun", "#754322")
    };

    internal static string Style(GuestNeedColor color) => $"--need-color:{Get(color).Hex}";
}
