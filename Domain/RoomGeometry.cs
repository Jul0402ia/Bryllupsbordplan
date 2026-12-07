namespace Bryllupsbordplan.Domain;

public enum TableShape
{
    Round = 1,
    Square,
    Rectangle,
    Oval
}

public readonly record struct RoomPoint(double X, double Y)
{
    public static RoomPoint operator +(RoomPoint a, RoomPoint b) => new(a.X + b.X, a.Y + b.Y);
    public static RoomPoint operator -(RoomPoint a, RoomPoint b) => new(a.X - b.X, a.Y - b.Y);
    internal RoomPoint TurnRight() => new(-Y, X);
}

public readonly record struct TableSize(int LengthCm, int WidthCm);

public enum TableSide { Top, Right, Bottom, Left }

public sealed record FurnitureLayout(
    double Width, double Height, double HalfWidth, double HalfHeight, IReadOnlyList<RoomPoint> Chairs);

public static class RoomGeometry
{
    public const int Width = 1280;
    public const int Height = 800;
    public const int ChairSize = 38;
    public const int MinimumSeatSpacingCm = 80;
    private const int ChairOffset = 31;
    private const int EllipseSegments = 720;
    private const double EllipseStep = Math.Tau / EllipseSegments;

    internal static bool HasStraightEdges(TableShape shape) => shape is TableShape.Square or TableShape.Rectangle;
    internal static bool HasTwoDimensions(TableShape shape) => shape is TableShape.Rectangle or TableShape.Oval;
    private const int ChairClearance = ChairSize / 2 + 4;

    public static RoomPoint StartingPosition(int tableCount) =>
        new(148 + (tableCount % 5) * 246, 115 + (tableCount / 5) * 190);

    public static RoomPoint Fit(RoomPoint position, FurnitureLayout layout) =>
        Fit(position, layout.HalfWidth, layout.HalfHeight);

    internal static RoomPoint Fit(RoomPoint position, double halfWidth, double halfHeight)
    {
        if (!double.IsFinite(position.X) || !double.IsFinite(position.Y))
            throw new PlanRuleException("Placeringen skal være inden for lokalet.");

        if (halfWidth * 2 > Width || halfHeight * 2 > Height)
            throw new PlanRuleException("Møblet eller gruppen er for stor til lokalet.");

        return new(
            Math.Clamp(position.X, halfWidth, Width - halfWidth),
            Math.Clamp(position.Y, halfHeight, Height - halfHeight));
    }

    public static FurnitureLayout Create(TableShape shape, int capacity)
    {
        if (shape == TableShape.Oval)
            throw new PlanRuleException("Angiv længde og bredde for det ovale bord.");

        const int clearance = ChairClearance;
        const int offset = ChairOffset;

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
            }
        }

        double halfWidth = Math.Max(width / 2, positions.Max(point => Math.Abs(point.X)) + clearance);
        double halfHeight = Math.Max(height / 2, positions.Max(point => Math.Abs(point.Y)) + clearance);
        return new(width, height, halfWidth, halfHeight, positions);
    }

    public static int SeatCapacity(TableShape shape, TableSize size, int seatSpacingCm = MinimumSeatSpacingCm)
    {
        ValidateSize(shape, size);
        if (seatSpacingCm < MinimumSeatSpacingCm)
            throw new PlanRuleException($"Angiv mindst {MinimumSeatSpacingCm} cm bordkant pr. gæst.");

        int places = shape switch
        {
            TableShape.Round => (int)(Math.PI * size.LengthCm / seatSpacingCm),
            TableShape.Oval => (int)(EllipseArcLengths(size.LengthCm / 2.0, size.WidthCm / 2.0)[^1] / seatSpacingCm),
            _ => 2 * (size.LengthCm / seatSpacingCm + size.WidthCm / seatSpacingCm)
        };
        if (places == 0)
            throw new PlanRuleException($"Bordet skal have plads til mindst én stol med ca. {seatSpacingCm} cm bordkant.");
        return Math.Min(places, SeatingPlan.MaxSeatsPerTable);
    }

    internal static int MeasuredSeatCount(TableShape shape, TableSize size, int seatSpacingCm, int requested)
    {
        int maximum = SeatCapacity(shape, size, seatSpacingCm);
        if (shape != TableShape.Oval)
            return maximum;
        if (requested < 1 || requested > maximum)
            throw new PlanRuleException(maximum == 1
                ? "Det ovale bord har plads til én stol. Angiv 1 som stoleantal, eller gør bordet større."
                : $"Vælg mellem 1 og {maximum} stole til det ovale bord, eller gør bordet større.");
        return requested;
    }

    internal static FurnitureLayout Layout(
        TableShape shape, int seats, TableSize? size, int rotation, int seatSpacingCm)
    {
        var layout = size is { } measured ? MeasuredLayout(shape, measured, seats, seatSpacingCm) : Create(shape, seats);
        if (rotation == 0)
            return layout;

        var chairs = layout.Chairs.Select(point => rotation switch
        {
            1 => point.TurnRight(),
            2 => new RoomPoint(-point.X, -point.Y),
            _ => new RoomPoint(point.Y, -point.X)
        }).ToArray();
        return rotation == 2
            ? layout with { Chairs = chairs }
            : new(layout.Height, layout.Width, layout.HalfHeight, layout.HalfWidth, chairs);
    }

    private static void ValidateSize(TableShape shape, TableSize size)
    {
        if (size.LengthCm <= 0 || size.WidthCm <= 0 || size.LengthCm > Width || size.WidthCm > Width)
            throw new PlanRuleException("Angiv bordets mål i hele centimeter, så det kan være i lokalet.");
        if (!HasTwoDimensions(shape) && size.LengthCm != size.WidthCm)
            throw new PlanRuleException("Angiv ét mål for et rundt eller firkantet bord.");
    }

    private static FurnitureLayout MeasuredLayout(TableShape shape, TableSize size, int seats, int seatSpacingCm)
    {
        double width = size.LengthCm;
        double height = size.WidthCm;
        if (shape == TableShape.Oval)
            return OvalLayout(width, height, seats);
        if (shape == TableShape.Round)
        {
            double orbit = width / 2 + ChairOffset;
            var chairs = Enumerable.Range(0, seats).Select(index =>
            {
                double angle = index * (2 * Math.PI / seats) - Math.PI / 2;
                return new RoomPoint(orbit * Math.Cos(angle), orbit * Math.Sin(angle));
            }).ToArray();
            return new(width, height, orbit + ChairClearance, orbit + ChairClearance, chairs);
        }

        int[] limits = [size.LengthCm / seatSpacingCm, size.WidthCm / seatSpacingCm,
            size.LengthCm / seatSpacingCm, size.WidthCm / seatSpacingCm];
        int total = limits.Sum();
        int[] counts = limits.Select(limit => limit * seats / total).ToArray();
        foreach (int side in Enumerable.Range(0, 4)
            .OrderByDescending(side => limits[side] * seats % total).Take(seats - counts.Sum()))
            counts[side]++;

        List<RoomPoint> positions = [];
        for (int side = 0; side < counts.Length; side++)
        {
            for (int index = 0; index < counts[side]; index++)
            {
                double fraction = (index + .5) / counts[side] - .5;
                positions.Add(side switch
                {
                    0 => new(fraction * width, -height / 2 - ChairOffset),
                    1 => new(width / 2 + ChairOffset, fraction * height),
                    2 => new(-fraction * width, height / 2 + ChairOffset),
                    _ => new(-width / 2 - ChairOffset, -fraction * height)
                });
            }
        }

        double halfWidth = Math.Max(width / 2, positions.Max(point => Math.Abs(point.X)) + ChairClearance);
        double halfHeight = Math.Max(height / 2, positions.Max(point => Math.Abs(point.Y)) + ChairClearance);
        return new(width, height, halfWidth, halfHeight, positions);
    }

    private static double[] EllipseArcLengths(double a, double b)
    {
        var lengths = new double[EllipseSegments + 1];
        for (int i = 1; i < lengths.Length; i++)
        {
            double angle = (i - .5) * EllipseStep;
            double dx = a * Math.Cos(angle);
            double dy = b * Math.Sin(angle);
            lengths[i] = lengths[i - 1] + Math.Sqrt(dx * dx + dy * dy) * EllipseStep;
        }
        return lengths;
    }

    private static FurnitureLayout OvalLayout(double width, double height, int seats)
    {
        double a = width / 2;
        double b = height / 2;
        double[] lengths = EllipseArcLengths(a, b);
        var chairs = new RoomPoint[seats];
        for (int index = 0; index < seats; index++)
        {
            // Space chairs by distance along the edge, then offset them along its outward normal.
            double distance = lengths[^1] * index / seats;
            int segment = Array.BinarySearch(lengths, distance);
            double angle;
            if (segment >= 0)
                angle = segment * EllipseStep;
            else
            {
                int end = ~segment;
                double fraction = (distance - lengths[end - 1]) / (lengths[end] - lengths[end - 1]);
                angle = (end - 1 + fraction) * EllipseStep;
            }

            double x = Math.Sin(angle);
            double y = -Math.Cos(angle);
            double normalX = x / a;
            double normalY = y / b;
            double normalLength = Math.Sqrt(normalX * normalX + normalY * normalY);
            chairs[index] = new(a * x + ChairOffset * normalX / normalLength,
                b * y + ChairOffset * normalY / normalLength);
        }

        double halfWidth = Math.Max(a, chairs.Max(point => Math.Abs(point.X)) + ChairClearance);
        double halfHeight = Math.Max(b, chairs.Max(point => Math.Abs(point.Y)) + ChairClearance);
        return new(width, height, halfWidth, halfHeight, chairs);
    }
}
