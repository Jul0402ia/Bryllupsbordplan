namespace Bryllupsbordplan.Domain;

internal static class DecorationPlacement
{
    internal static RoomPoint Find(DecorationKind kind, IEnumerable<RoomBounds> occupied)
    {
        var size = RoomDecoration.DefaultSizeFor(kind);
        var desired = kind switch
        {
            DecorationKind.Door => new RoomPoint(230, size.Height / 2.0 + 5),
            DecorationKind.Window => new RoomPoint(860, size.Height / 2.0 + 5),
            DecorationKind.Buffet => new RoomPoint(1050, 265),
            DecorationKind.Stage => new RoomPoint(RoomGeometry.Width / 2.0, 112),
            _ => new RoomPoint(92, 250)
        };

        var obstacles = occupied.ToArray();
        double halfWidth = size.Width / 2.0;
        double halfHeight = size.Height / 2.0;
        // A rectangle can change from blocked to clear only at an obstacle edge.
        var columns = obstacles.SelectMany(bounds => new[] { bounds.Left - halfWidth, bounds.Right + halfWidth })
            .Append(desired.X).Append(halfWidth).Append(RoomGeometry.Width - halfWidth)
            .Where(x => x >= halfWidth && x <= RoomGeometry.Width - halfWidth).Distinct();
        var rows = obstacles.SelectMany(bounds => new[] { bounds.Top - halfHeight, bounds.Bottom + halfHeight })
            .Append(desired.Y).Append(halfHeight).Append(RoomGeometry.Height - halfHeight)
            .Where(y => y >= halfHeight && y <= RoomGeometry.Height - halfHeight).Distinct();
        var candidates = from x in columns
                         from y in rows
                         select new RoomPoint(x, y);
        double wallWeight = kind is DecorationKind.Door or DecorationKind.Window ? 3 : 1;
        foreach (var point in candidates.OrderBy(point =>
            Math.Abs(point.X - desired.X) + wallWeight * Math.Abs(point.Y - desired.Y)))
        {
            var bounds = size.BoundsAt(point);
            if (!obstacles.Any(bounds.Overlaps))
                return point;
        }

        throw new PlanRuleException("Der er ikke et ledigt område til dekorationen. Flyt et møbel, og prøv igen.");
    }
}
