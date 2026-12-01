using System.Globalization;
using Bryllupsbordplan.Application;
using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Components.Planner;

internal static class TableVisuals
{
    internal static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    internal static string DefaultColor(TableShape shape) => shape switch
    {
        TableShape.Square => "#D7CDEB",
        TableShape.Rectangle => "#EFC9CD",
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

    internal static string FrameStyle(TableRowView row)
    {
        const int border = TableRowLayout.FrameWidth;
        double height = row.Tables.Max(table => table.Layout.Height) + border * 2;
        double width = row.Tables.Sum(table => table.Layout.Width) + border * 2;
        double x = border;
        List<string> top = [];
        List<string> bottom = [];

        for (int index = 0; index < row.Tables.Count; index++)
        {
            var surface = row.Tables[index].Layout;
            double left = index == 0 ? 0 : x +
                (row.Tables[index - 1].Layout.Height >= surface.Height ? border : -border);
            x += surface.Width;
            double right = index == row.Tables.Count - 1 ? width : x +
                (surface.Height >= row.Tables[index + 1].Layout.Height ? border : -border);
            double inset = (height - surface.Height) / 2 - border;
            top.Add($"{Number(left)}px {Number(inset)}px");
            top.Add($"{Number(right)}px {Number(inset)}px");
            bottom.Add($"{Number(left)}px {Number(height - inset)}px");
            bottom.Add($"{Number(right)}px {Number(height - inset)}px");
        }
        bottom.Reverse();

        double start = -row.Tables[0].Layout.Width / 2 - border;
        return $"left:{Number(start)}px;top:{Number(-height / 2)}px;width:{Number(width)}px;height:{Number(height)}px;" +
            $"clip-path:polygon({string.Join(",", top.Concat(bottom))})";
    }
}
