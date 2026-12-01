namespace Bryllupsbordplan.Domain;

public readonly record struct RowBounds(double Left, double Right, double Top, double Bottom);

internal sealed record RowTable(
    PlanTable Table, IReadOnlyList<Seat> Seats, FurnitureLayout Furniture, double Offset);

internal sealed class TableRowLayout
{
    internal const int FrameWidth = 5;

    private TableRowLayout(IReadOnlyList<RowTable> tables, RowBounds bounds, IReadOnlySet<Guid> closedSeats)
    {
        Tables = tables;
        Bounds = bounds;
        ClosedSeats = closedSeats;
    }

    internal IReadOnlyList<RowTable> Tables { get; }
    internal RowBounds Bounds { get; }
    internal IReadOnlySet<Guid> ClosedSeats { get; }
    internal RoomPoint Anchor => new(Tables[0].Table.X, Tables[0].Table.Y);

    internal static TableRowLayout Create(
        IEnumerable<PlanTable> tables, Guid? resizedTable = null, IReadOnlyList<Seat>? resizedSeats = null)
    {
        List<RowTable> parts = [];
        double right = 0;
        foreach (var table in tables)
        {
            var seats = (table.Id == resizedTable ? resizedSeats! : table.Seats)
                .OrderBy(seat => seat.Number).ToArray();
            var layout = RoomGeometry.Create(table.Shape, seats.Length);
            double offset = parts.Count == 0 ? 0 : right + layout.Width / 2;
            parts.Add(new RowTable(table, seats, layout, offset));
            right = offset + layout.Width / 2;
        }

        HashSet<Guid> closedSeats = [];
        for (int index = 1; index < parts.Count; index++)
        {
            CloseEnd(parts[index - 1], TableSide.Right, closedSeats);
            CloseEnd(parts[index], TableSide.Left, closedSeats);
        }

        int frame = parts.Count > 1 ? FrameWidth : 0;
        double HalfWidth(RowTable part) => Math.Max(part.Furniture.HalfWidth, part.Furniture.Width / 2 + frame);
        double height = parts.Max(part => Math.Max(part.Furniture.HalfHeight, part.Furniture.Height / 2 + frame));
        var bounds = new RowBounds(parts.Min(part => part.Offset - HalfWidth(part)),
            parts.Max(part => part.Offset + HalfWidth(part)), -height, height);
        return new TableRowLayout(parts, bounds, closedSeats);
    }

    private static void CloseEnd(RowTable part, TableSide end, HashSet<Guid> closedSeats)
    {
        var sides = part.Furniture.ChairSides!;
        for (int index = 0; index < part.Seats.Count; index++)
        {
            if (sides[index] == end)
                closedSeats.Add(part.Seats[index].Id);
        }
    }

    internal RoomPoint Fit(RoomPoint anchor)
    {
        if (!double.IsFinite(anchor.X) || !double.IsFinite(anchor.Y))
            throw new PlanRuleException("Placeringen skal være inden for lokalet.");
        if (Bounds.Right - Bounds.Left > RoomGeometry.Width || Bounds.Bottom - Bounds.Top > RoomGeometry.Height)
            throw new PlanRuleException("Bordrækken er for stor til lokalet.");

        return new RoomPoint(
            Math.Clamp(anchor.X, -Bounds.Left, RoomGeometry.Width - Bounds.Right),
            Math.Clamp(anchor.Y, -Bounds.Top, RoomGeometry.Height - Bounds.Bottom));
    }

    internal void MoveTo(RoomPoint anchor)
    {
        foreach (var part in Tables)
            part.Table.SetPosition(new RoomPoint(anchor.X + part.Offset, anchor.Y));
    }

    internal static (RoomPoint Left, RoomPoint Right) SpaceApart(TableRowLayout left, TableRowLayout right)
    {
        const int gap = 8;
        double offsetX = left.Bounds.Right - right.Bounds.Left + gap;
        double lastLeftX = RoomGeometry.Width - right.Bounds.Right - offsetX;
        if (-left.Bounds.Left <= lastLeftX)
        {
            double x = Math.Clamp(left.Anchor.X, -left.Bounds.Left, lastLeftX);
            return (left.Fit(new RoomPoint(x, left.Anchor.Y)), right.Fit(new RoomPoint(x + offsetX, left.Anchor.Y)));
        }

        // Two separate rows can move onto their own lines when there is no horizontal room.
        double offsetY = left.Bounds.Bottom - right.Bounds.Top + gap;
        double y = Math.Clamp(left.Anchor.Y, -left.Bounds.Top, RoomGeometry.Height - right.Bounds.Bottom - offsetY);
        return (left.Fit(new RoomPoint(left.Anchor.X, y)), right.Fit(new RoomPoint(right.Anchor.X, y + offsetY)));
    }
}
