namespace Bryllupsbordplan.Domain;

internal sealed record ChairPath(int FirstStep, IReadOnlyList<RoomPoint> Positions);

public static partial class RoomGeometry
{
    internal const int MaxChairMoveSteps = 180;
    private const double ChairAngleStep = Math.Tau / 360;

    private static double[] RoundAngles(int seats) =>
        Enumerable.Range(0, seats).Select(index => Math.Tau * index / seats).ToArray();

    private static FurnitureLayout CurvedLayout(double width, double height, IReadOnlyList<double> angles)
    {
        var chairs = angles.Select(angle => CurvedChair(width, height, angle)).ToArray();
        if (width == height)
        {
            double extent = width / 2 + ChairOffset + ChairClearance;
            return new(width, height, extent, extent, chairs, angles);
        }

        double halfWidth = Math.Max(width / 2, chairs.Max(point => Math.Abs(point.X)) + ChairClearance);
        double halfHeight = Math.Max(height / 2, chairs.Max(point => Math.Abs(point.Y)) + ChairClearance);
        return new(width, height, halfWidth, halfHeight, chairs, angles);
    }

    private static RoomPoint CurvedChair(double width, double height, double angle)
    {
        double a = width / 2, b = height / 2;
        double x = Math.Sin(angle), y = -Math.Cos(angle);
        double normalX = x / a, normalY = y / b;
        double normalLength = Math.Sqrt(normalX * normalX + normalY * normalY);
        return new(a * x + ChairOffset * normalX / normalLength, b * y + ChairOffset * normalY / normalLength);
    }

    private static RoomPoint RotatePoint(RoomPoint point, int rotation) => rotation switch
    {
        1 => point.TurnRight(),
        2 => new(-point.X, -point.Y),
        3 => new(point.Y, -point.X),
        _ => point
    };

    internal static bool ChairsOverlap(FurnitureLayout layout) =>
        layout.Chairs.Select((point, index) => layout.Chairs.Skip(index + 1)
            .Any(other => ChairCollision(point, other))).Any(overlaps => overlaps);

    internal static double ChairAngleAt(double angle, int steps) => NormalizeAngle(angle + ChairAngleStep * steps);

    // Chair paths are relative to the table center and expressed in one-degree steps.
    // Preview and persistence use the same path, including stops at neighbors and walls.
    internal static ChairPath GetChairPath(FurnitureLayout layout, RoomPoint position, int rotation, int index, RoomSize room)
    {
        var angles = layout.ChairAngles!;
        double angle = angles[index];
        bool single = angles.Count == 1;
        double before = single ? Math.Tau : NormalizeAngle(angle - angles[(index + angles.Count - 1) % angles.Count]);
        double after = single ? Math.Tau : NormalizeAngle(angles[(index + 1) % angles.Count] - angle);
        double width = rotation % 2 == 0 ? layout.Width : layout.Height;
        double height = rotation % 2 == 0 ? layout.Height : layout.Width;
        var otherChairs = layout.Chairs.Where((_, i) => i != index).ToArray();

        List<RoomPoint> Walk(int direction, double limit)
        {
            var points = new List<RoomPoint>();
            for (int step = 1; step <= MaxChairMoveSteps && step * ChairAngleStep < limit; step++)
            {
                var chair = RotatePoint(CurvedChair(width, height, ChairAngleAt(angle, direction * step)), rotation);
                var center = position + chair;
                if (center.X < ChairClearance || center.X > room.Width - ChairClearance
                    || center.Y < ChairClearance || center.Y > room.Depth - ChairClearance
                    || otherChairs.Any(other => ChairCollision(chair, other)))
                    break;
                points.Add(chair);
            }
            return points;
        }

        var backward = Walk(-1, before);
        backward.Reverse();
        return new(-backward.Count, [.. backward, layout.Chairs[index], .. Walk(1, after)]);
    }

    private static bool ChairCollision(RoomPoint a, RoomPoint b)
    {
        var difference = a - b;
        return difference.X * difference.X + difference.Y * difference.Y < ChairSize * ChairSize;
    }

    private static double NormalizeAngle(double angle)
    {
        double normalized = angle % Math.Tau;
        return normalized < 0 ? normalized + Math.Tau : normalized;
    }
}
