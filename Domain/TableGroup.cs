namespace Bryllupsbordplan.Domain;

public readonly record struct RoomBounds(double Left, double Right, double Top, double Bottom)
{
    internal const double EdgeTolerance = .02;
    public const int MinimumContact = 1;

    internal static RoomBounds Around(RoomPoint center, double halfWidth, double halfHeight) =>
        new(center.X - halfWidth, center.X + halfWidth, center.Y - halfHeight, center.Y + halfHeight);

    internal double OverlapX(RoomBounds other) => Math.Min(Right, other.Right) - Math.Max(Left, other.Left);
    internal double OverlapY(RoomBounds other) => Math.Min(Bottom, other.Bottom) - Math.Max(Top, other.Top);
    internal bool Overlaps(RoomBounds other) => OverlapX(other) > EdgeTolerance && OverlapY(other) > EdgeTolerance;

    internal TableSide? Contact(RoomBounds other)
    {
        if (OverlapY(other) >= MinimumContact - EdgeTolerance)
        {
            if (Math.Abs(Right - other.Left) <= EdgeTolerance)
                return TableSide.Right;
            if (Math.Abs(Left - other.Right) <= EdgeTolerance)
                return TableSide.Left;
        }
        if (OverlapX(other) >= MinimumContact - EdgeTolerance)
        {
            if (Math.Abs(Bottom - other.Top) <= EdgeTolerance)
                return TableSide.Bottom;
            if (Math.Abs(Top - other.Bottom) <= EdgeTolerance)
                return TableSide.Top;
        }
        return null;
    }

    internal RoomPoint Align(RoomBounds neighbor, TableSide side) => side switch
    {
        TableSide.Right => new(Right - neighbor.Left, ContactShift(Top, Bottom, neighbor.Top, neighbor.Bottom)),
        TableSide.Left => new(Left - neighbor.Right, ContactShift(Top, Bottom, neighbor.Top, neighbor.Bottom)),
        TableSide.Bottom => new(ContactShift(Left, Right, neighbor.Left, neighbor.Right), Bottom - neighbor.Top),
        _ => new(ContactShift(Left, Right, neighbor.Left, neighbor.Right), Top - neighbor.Bottom)
    };

    private static double ContactShift(double start, double end, double neighborStart, double neighborEnd) =>
        Math.Clamp(0, start + MinimumContact - neighborEnd, end - MinimumContact - neighborStart);
}

internal sealed record GroupTable(
    PlanTable Table, IReadOnlyList<Seat> Seats, TableSize? Size, int SeatSpacingCm, FurnitureLayout Furniture, RoomPoint Position, int Rotation)
{
    internal RoomBounds Surface => RoomBounds.Around(Position, Furniture.Width / 2, Furniture.Height / 2);

    internal static GroupTable Capture(PlanTable table) => Capture(table, table.Seats, table.Size, table.SeatSpacingCm);

    internal static GroupTable Capture(PlanTable table, IReadOnlyList<Seat> seats, TableSize? size, int seatSpacingCm,
        bool useSavedAngles = true)
    {
        var ordered = seats.OrderBy(seat => seat.Number).ToArray();
        return new(table, ordered, size, seatSpacingCm,
            RoomGeometry.Layout(table.Shape, ordered, size, table.Rotation, seatSpacingCm, useSavedAngles),
            new(table.X, table.Y), table.Rotation);
    }

    internal GroupTable Shift(RoomPoint delta) => this with { Position = Position + delta };

    internal GroupTable TurnAround(RoomPoint pivot)
    {
        int turn = (Rotation + 1) % 4;
        return this with
        {
            Position = pivot + (Position - pivot).TurnRight(),
            Rotation = turn,
            Furniture = RoomGeometry.Layout(Table.Shape, Seats, Size, turn, SeatSpacingCm)
        };
    }

    internal RoomBounds SeatFootprint(int index)
    {
        var offset = Furniture.Chairs[index];
        const double halfChair = RoomGeometry.ChairSize / 2.0;
        double tangent = Size is null ? halfChair : SeatSpacingCm / 2.0;
        bool atEnd = AtEnd(index);
        return RoomBounds.Around(Position + offset, atEnd ? halfChair : tangent, atEnd ? tangent : halfChair);
    }

    internal double SeatEdgeLength(int index) => AtEnd(index) ? Furniture.Height : Furniture.Width;

    private bool AtEnd(int index) => Math.Abs(Furniture.Chairs[index].X) > Furniture.Width / 2;
}

internal sealed class TableGroup
{
    internal const int FrameWidth = 5;

    internal TableGroup(IEnumerable<GroupTable> tables)
    {
        Tables = tables.ToArray();
        int frame = Tables.Count > 1 ? FrameWidth : 0;
        var boxes = Tables.Select(part => RoomBounds.Around(part.Position - Anchor,
            Math.Max(part.Furniture.HalfWidth, part.Furniture.Width / 2 + frame),
            Math.Max(part.Furniture.HalfHeight, part.Furniture.Height / 2 + frame))).ToArray();
        Bounds = new(boxes.Min(box => box.Left), boxes.Max(box => box.Right),
            boxes.Min(box => box.Top), boxes.Max(box => box.Bottom));
    }

    internal IReadOnlyList<GroupTable> Tables { get; }
    internal RoomBounds Bounds { get; }
    internal RoomPoint Anchor => Tables[0].Position;

    internal HashSet<Guid> CoveredSeats()
    {
        HashSet<Guid> covered = [];
        if (Tables.Count == 1)
            return covered;

        var surfaces = Tables.ToDictionary(part => part.Table.Id, part => part.Surface);
        foreach (var part in Tables)
        {
            for (int index = 0; index < part.Seats.Count; index++)
            {
                var chair = part.SeatFootprint(index);
                if (surfaces.Any(pair => pair.Key != part.Table.Id && chair.Overlaps(pair.Value)))
                    covered.Add(part.Seats[index].Id);
            }
        }

        if (Tables.Any(part => part.Size is not null))
        {
            // At a corner, keep the seats along the longer edge first. Legacy layouts keep
            // their original per-table spacing when the database is upgraded.
            var candidates = Tables.SelectMany(part => part.Seats.Select((seat, index) =>
                (Part: part, Seat: seat, Center: part.Position + part.Furniture.Chairs[index], Edge: part.SeatEdgeLength(index))))
                .OrderByDescending(chair => chair.Edge)
                .ThenBy(chair => chair.Part.Table.CreatedAt)
                .ThenBy(chair => chair.Part.Table.Id)
                .ThenBy(chair => chair.Seat.Number).ToArray();

            // Use the planned chairs for comparison so splitting a group can only free seats.
            for (int index = 0; index < candidates.Length; index++)
            {
                var chair = candidates[index];
                if (candidates.Take(index).Any(other => other.Part != chair.Part &&
                    (other.Part.Size is not null || chair.Part.Size is not null) &&
                    ChairsOverlap(other.Center, chair.Center)))
                {
                    covered.Add(chair.Seat.Id);
                }
            }
        }
        return covered;
    }

    private static bool ChairsOverlap(RoomPoint first, RoomPoint second)
    {
        var distance = first - second;
        const double diameter = RoomGeometry.ChairSize - RoomBounds.EdgeTolerance;
        return distance.X * distance.X + distance.Y * distance.Y < diameter * diameter;
    }

    internal RoomPoint Fit(RoomPoint anchor, RoomSize room)
    {
        if (!double.IsFinite(anchor.X) || !double.IsFinite(anchor.Y))
            throw new PlanRuleException("Placeringen skal være inden for lokalet.");
        if (Bounds.Right - Bounds.Left > room.Width || Bounds.Bottom - Bounds.Top > room.Depth)
            throw new PlanRuleException("Bordet eller gruppen er for stor til lokalet.");

        return new(
            Math.Clamp(anchor.X, -Bounds.Left, room.Width - Bounds.Right),
            Math.Clamp(anchor.Y, -Bounds.Top, room.Depth - Bounds.Bottom));
    }

    internal bool FitsAtAnchor(RoomSize room) =>
        room.Contains(new RoomBounds(Anchor.X + Bounds.Left, Anchor.X + Bounds.Right,
            Anchor.Y + Bounds.Top, Anchor.Y + Bounds.Bottom));

    internal void MoveTo(RoomPoint anchor)
    {
        var delta = anchor - Anchor;
        foreach (var part in Tables)
            part.Table.SetPosition(part.Position + delta, part.Rotation);
    }

    internal bool SurfacesOverlap() => Tables.SelectMany((part, index) =>
        Tables.Skip(index + 1).Select(neighbor => part.Surface.Overlaps(neighbor.Surface))).Any(overlap => overlap);

    internal static (RoomPoint First, RoomPoint Second) Separate(TableGroup first, TableGroup second, TableSide side, RoomSize room)
    {
        bool horizontal = side is TableSide.Left or TableSide.Right;
        bool secondIsAfter = side is TableSide.Right or TableSide.Bottom;
        if (TrySeparate(first, second, horizontal, secondIsAfter, room) is { } primary)
            return primary;

        bool otherAfter = horizontal ? first.Anchor.Y <= second.Anchor.Y : first.Anchor.X <= second.Anchor.X;
        if (TrySeparate(first, second, !horizontal, otherAfter, room) is { } alternative)
            return alternative;

        // A tightly packed plan can still be split and moved independently.
        double shift = secondIsAfter ? 108 : -108;
        var delta = horizontal ? new RoomPoint(shift, 0) : new RoomPoint(0, shift);
        var target = second.Fit(second.Anchor + delta, room);
        return target != second.Anchor
            ? (first.Anchor, target)
            : (first.Fit(first.Anchor - delta, room), second.Anchor);
    }

    private static (RoomPoint First, RoomPoint Second)? TrySeparate(
        TableGroup first, TableGroup second, bool horizontal, bool secondIsAfter, RoomSize room)
    {
        var before = secondIsAfter ? first : second;
        var after = secondIsAfter ? second : first;
        double offset = horizontal ? before.Bounds.Right - after.Bounds.Left + 8
            : before.Bounds.Bottom - after.Bounds.Top + 8;
        double min = horizontal ? -before.Bounds.Left : -before.Bounds.Top;
        double max = horizontal ? room.Width - after.Bounds.Right - offset
            : room.Depth - after.Bounds.Bottom - offset;
        if (min > max)
            return null;

        var beforeAnchor = before.Anchor;
        var afterAnchor = after.Anchor;
        double coordinate = Math.Clamp(horizontal ? beforeAnchor.X : beforeAnchor.Y, min, max);
        var a = before.Fit(horizontal ? beforeAnchor with { X = coordinate } : beforeAnchor with { Y = coordinate }, room);
        var b = after.Fit(horizontal ? afterAnchor with { X = coordinate + offset } : afterAnchor with { Y = coordinate + offset }, room);
        return secondIsAfter ? (a, b) : (b, a);
    }
}
