namespace Bryllupsbordplan.Domain;

public enum TableShape
{
    Round = 1,
    Square,
    Rectangle
}

public readonly record struct RoomPoint(double X, double Y);

public enum TableSide { Top, Right, Bottom, Left }

public sealed record FurnitureLayout(
    double Width, double Height, double HalfWidth, double HalfHeight,
    IReadOnlyList<RoomPoint> Chairs, IReadOnlyList<TableSide>? ChairSides = null);

public static class RoomGeometry
{
    public const int Width = 1280;
    public const int Height = 800;
    public const int ChairSize = 38;

    public static RoomPoint StartingPosition(int tableCount) =>
        new(148 + (tableCount % 5) * 246, 115 + (tableCount / 5) * 190);

    public static RoomPoint Fit(RoomPoint position, FurnitureLayout layout)
    {
        if (!double.IsFinite(position.X) || !double.IsFinite(position.Y))
            throw new PlanRuleException("Bordet skal placeres inden for lokalet.");

        return new(
            Math.Clamp(position.X, layout.HalfWidth, Width - layout.HalfWidth),
            Math.Clamp(position.Y, layout.HalfHeight, Height - layout.HalfHeight));
    }

    public static FurnitureLayout Create(TableShape shape, int capacity)
    {
        const int clearance = ChairSize / 2 + 4;
        const int offset = 31;

        if (shape == TableShape.Round)
        {
            double radius = Math.Max(53, 56 + (capacity - 8) * 4.5);
            double orbit = radius + offset;
            var chairs = Enumerable.Range(0, capacity).Select(index =>
            {
                double angle = index * (2 * Math.PI / capacity) - Math.PI / 2;
                return new RoomPoint(orbit * Math.Cos(angle), orbit * Math.Sin(angle));
            }).ToArray();
            return new(radius * 2, radius * 2, orbit + clearance, orbit + clearance, chairs);
        }

        // Clockwise indices: top, right, bottom, left. Alternate opposing sides when adding seats.
        int[] order = shape == TableShape.Square ? [0, 2, 1, 3] : [0, 2, 0, 2, 1, 3];
        int[] counts = new int[4];
        for (int index = 0; index < capacity; index++)
            counts[order[index % order.Length]]++;

        double width = Math.Max(118, (Math.Max(counts[0], counts[2]) + 1) * 42);
        double height = Math.Max(82, (Math.Max(counts[1], counts[3]) + 1) * 42);
        if (shape == TableShape.Square)
            width = height = Math.Max(width, height);

        List<RoomPoint> positions = [];
        List<TableSide> sides = [];
        for (int side = 0; side < counts.Length; side++)
        {
            for (int index = 1; index <= counts[side]; index++)
            {
                double fraction = (double)index / (counts[side] + 1) - 0.5;
                positions.Add(side switch
                {
                    0 => new(fraction * width, -height / 2 - offset),
                    1 => new(width / 2 + offset, fraction * height),
                    2 => new(-fraction * width, height / 2 + offset),
                    _ => new(-width / 2 - offset, -fraction * height)
                });
                sides.Add((TableSide)side);
            }
        }

        double halfWidth = Math.Max(width / 2, positions.Max(point => Math.Abs(point.X)) + clearance);
        double halfHeight = Math.Max(height / 2, positions.Max(point => Math.Abs(point.Y)) + clearance);
        return new(width, height, halfWidth, halfHeight, positions, sides);
    }
}
