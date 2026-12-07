namespace Bryllupsbordplan.Domain;

public enum DecorationKind
{
    Plant = 1,
    Buffet = 2,
    // Door and Window values remain reserved for previously saved plans.
    Door = 3,
    Window = 4,
    Stage = 5,
    Bouquet = 6,
    Centerpiece = 7,
    FlowerArch = 8
}

public readonly record struct DecorationSize(int Width, int Height)
{
    public DecorationSize Orient(int rotation) => rotation % 2 == 0 ? this : new(Height, Width);

    internal RoomBounds BoundsAt(RoomPoint position) => RoomBounds.Around(position, Width / 2.0, Height / 2.0);

    internal RoomPoint Fit(RoomPoint position, RoomSize room) => RoomGeometry.Fit(position, Width / 2.0, Height / 2.0, room);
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
        kind is DecorationKind.Plant or DecorationKind.Buffet or DecorationKind.Stage
            or DecorationKind.Bouquet or DecorationKind.Centerpiece or DecorationKind.FlowerArch;

    internal DecorationSize Size => new(WidthCm, DepthCm);

    private RoomDecoration() { }

    internal RoomDecoration(DecorationKind kind, RoomPoint position, RoomSize room)
    {
        Id = Guid.NewGuid();
        Kind = kind;
        var size = DefaultSizeFor(kind);
        WidthCm = size.Width;
        DepthCm = size.Height;
        MoveTo(position, room);
    }

    internal RoomBounds Bounds => Size.Orient(Rotation).BoundsAt(new(X, Y));

    internal void MoveTo(RoomPoint position, RoomSize room)
    {
        var fitted = Size.Orient(Rotation).Fit(position, room);
        X = fitted.X;
        Y = fitted.Y;
    }

    internal void ResizeTo(DecorationSize requestedFootprint, bool requireExactSize, RoomSize room)
    {
        var bounds = Bounds;
        int maxWidth = MaximumSide(room.Width - bounds.Left);
        int maxHeight = MaximumSide(room.Depth - bounds.Top);
        int width = Math.Clamp(requestedFootprint.Width, MinimumSideCm, maxWidth);
        int height = Math.Clamp(requestedFootprint.Height, MinimumSideCm, maxHeight);
        if (requireExactSize && (width != requestedFootprint.Width || height != requestedFootprint.Height))
            throw new PlanRuleException($"Angiv mindst {MinimumSideCm} cm pr. side. Fra denne placering er der plads til {maxWidth} cm i bredden og {maxHeight} cm i dybden.");

        var size = new DecorationSize(width, height).Orient(Rotation);
        WidthCm = size.Width;
        DepthCm = size.Height;
        X = bounds.Left + width / 2.0;
        Y = bounds.Top + height / 2.0;
    }

    internal void Rotate(RoomSize room)
    {
        int rotation = (Rotation + 1) % 4;
        var fitted = Size.Orient(rotation).Fit(new(X, Y), room);
        Rotation = rotation;
        X = fitted.X;
        Y = fitted.Y;
    }

    private static int MaximumSide(double available) => Math.Max(MinimumSideCm, (int)Math.Floor(available));

    internal static DecorationSize DefaultSizeFor(DecorationKind kind) => kind switch
    {
        DecorationKind.Plant => new(88, 84),
        DecorationKind.Buffet => new(218, 106),
        DecorationKind.Stage => new(245, 138),
        DecorationKind.Bouquet => new(88, 82),
        DecorationKind.Centerpiece => new(160, 46),
        DecorationKind.FlowerArch => new(178, 134),
        _ => throw new PlanRuleException("Vælg en dekoration fra listen.")
    };
}
