namespace Bryllupsbordplan.Domain;

internal static class DecorationPlacement
{
    internal static RoomPoint Find(DecorationKind kind, IEnumerable<RoomBounds> occupied, RoomSize room)
    {
        var size = RoomDecoration.DefaultSizeFor(kind);
        var desired = kind switch
        {
            DecorationKind.Buffet => new RoomPoint(room.Width - 230, 265),
            DecorationKind.Stage => new RoomPoint(room.Width / 2.0, 112),
            DecorationKind.Centerpiece => new RoomPoint(room.Width - 326, 126),
            DecorationKind.FlowerArch => new RoomPoint(room.Width / 2.0, room.Depth - 135),
            _ => new RoomPoint(92, 250)
        };

        var obstacles = occupied.ToArray();
        double halfWidth = size.Width / 2.0;
        double halfHeight = size.Height / 2.0;
        // A rectangle can change from blocked to clear only at an obstacle edge.
        var columns = obstacles.SelectMany(bounds => new[] { bounds.Left - halfWidth, bounds.Right + halfWidth })
            .Append(desired.X).Append(halfWidth).Append(room.Width - halfWidth)
            .Where(x => x >= halfWidth && x <= room.Width - halfWidth).Distinct();
        var rows = obstacles.SelectMany(bounds => new[] { bounds.Top - halfHeight, bounds.Bottom + halfHeight })
            .Append(desired.Y).Append(halfHeight).Append(room.Depth - halfHeight)
            .Where(y => y >= halfHeight && y <= room.Depth - halfHeight).Distinct();
        var candidates = from x in columns
                         from y in rows
                         select new RoomPoint(x, y);
        foreach (var point in candidates.OrderBy(point =>
            Math.Abs(point.X - desired.X) + Math.Abs(point.Y - desired.Y)))
        {
            var bounds = size.BoundsAt(point);
            if (!obstacles.Any(bounds.Overlaps))
                return point;
        }

        throw new PlanRuleException("Der er ikke et ledigt område til dekorationen. Flyt et møbel, og prøv igen.");
    }
}
