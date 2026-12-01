namespace Bryllupsbordplan.Domain;

public enum DecorationKind
{
    Plant = 1,
    Buffet = 2,
    // Door and Window values remain reserved for previously saved plans.
    Door = 3,
    Window = 4,
    Stage = 5
}

public readonly record struct DecorationSize(int Width, int Height)
{
    public DecorationSize Orient(int rotation) => rotation % 2 == 0 ? this : new(Height, Width);

    internal RoomBounds BoundsAt(RoomPoint position) => RoomBounds.Around(position, Width / 2.0, Height / 2.0);

    internal RoomPoint Fit(RoomPoint position) => RoomGeometry.Fit(position, Width / 2.0, Height / 2.0);
}

public sealed class RoomDecoration
{
    public const int MinimumSideCm = 25;

    public Guid Id { get; private set; }
    public DecorationKind Kind { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public int Rotation { get; private set; }
    public int WidthCm { get; private set; }
    public int DepthCm { get; private set; }

    public static bool IsAvailable(DecorationKind kind) =>
        kind is DecorationKind.Plant or DecorationKind.Buffet or DecorationKind.Stage;

    internal DecorationSize Size => new(WidthCm, DepthCm);

    private RoomDecoration() { }

    internal RoomDecoration(DecorationKind kind, RoomPoint position)
    {
        Id = Guid.NewGuid();
        Kind = kind;
        var size = DefaultSizeFor(kind);
        WidthCm = size.Width;
        DepthCm = size.Height;
        MoveTo(position);
    }

    internal RoomBounds Bounds => Size.Orient(Rotation).BoundsAt(new(X, Y));

    internal void MoveTo(RoomPoint position)
    {
        var fitted = Size.Orient(Rotation).Fit(position);
        X = fitted.X;
        Y = fitted.Y;
    }

    internal void ResizeTo(DecorationSize requestedFootprint)
    {
        var bounds = Bounds;
        int width = FitSide(requestedFootprint.Width, RoomGeometry.Width - bounds.Left);
        int height = FitSide(requestedFootprint.Height, RoomGeometry.Height - bounds.Top);
        var size = new DecorationSize(width, height).Orient(Rotation);
        WidthCm = size.Width;
        DepthCm = size.Height;
        X = bounds.Left + width / 2.0;
        Y = bounds.Top + height / 2.0;
    }

    internal void Rotate()
    {
        int rotation = (Rotation + 1) % 4;
        var fitted = Size.Orient(rotation).Fit(new(X, Y));
        Rotation = rotation;
        X = fitted.X;
        Y = fitted.Y;
    }

    private static int FitSide(int requested, double available)
    {
        int maximum = Math.Max(MinimumSideCm, (int)Math.Floor(available));
        return Math.Clamp(requested, MinimumSideCm, maximum);
    }

    internal static DecorationSize DefaultSizeFor(DecorationKind kind) => kind switch
    {
        DecorationKind.Plant => new(88, 84),
        DecorationKind.Buffet => new(218, 106),
        DecorationKind.Stage => new(245, 138),
        _ => throw new PlanRuleException("Vælg en dekoration fra listen.")
    };
}
