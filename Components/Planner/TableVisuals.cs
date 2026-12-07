using System.Globalization;
using Bryllupsbordplan.Application;
using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Components.Planner;

internal static class TableVisuals
{
    internal static IReadOnlyList<(string Hex, string Name)> Colors { get; } =
    [
        ("#C7DCBF", "Salviegrøn"), ("#D7CDEB", "Lavendel"), ("#EFC9CD", "Rosé"),
        ("#F4E9D1", "Elfenben"), ("#C9AE8B", "Sandbrun"), ("#AA714B", "Karamel"),
        ("#654536", "Valnød"), ("#6E364F", "Bordeaux")
    ];

    internal static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    internal static string DefaultColor(TableShape shape) => shape switch
    {
        TableShape.Square => "#D7CDEB",
        TableShape.Rectangle => "#EFC9CD",
        TableShape.Oval => "#F4E9D1",
        _ => "#C7DCBF"
    };

    internal static string ColorStyle(string? color)
    {
        if (color is null)
            return "";

        int rgb = Convert.ToInt32(color[1..], 16);
        double luminance = .2126 * Linear(rgb >> 16) + .7152 * Linear((rgb >> 8) & 255) + .0722 * Linear(rgb & 255);
        string ink = luminance > .179 ? "#000000" : "#FFFFFF";
        string glaze = luminance > .179 ? "#FFFFFF" : "#000000";
        return $"--table-bg:{color};--table-rim:color-mix(in srgb,{color} 68%,#233027);" +
            $"--ink-cloth:{ink};--table-inlay:color-mix(in srgb,{color} 72%,{glaze});";
    }

    private static double Linear(int value)
    {
        double channel = value / 255.0;
        return channel <= .04045 ? channel / 12.92 : Math.Pow((channel + .055) / 1.055, 2.4);
    }

    internal static string FrameStyle(TableGroupView group, TableView table)
    {
        const int border = TableGroup.FrameWidth;
        double left = table.Position.X - group.Position.X - table.Layout.Width / 2 - border;
        double top = table.Position.Y - group.Position.Y - table.Layout.Height / 2 - border;
        return $"left:{Number(left)}px;top:{Number(top)}px;width:{Number(table.Layout.Width + 2 * border)}px;" +
            $"height:{Number(table.Layout.Height + 2 * border)}px";
    }
}
