namespace Bryllupsbordplan.Domain;

public enum DecorationKind
{
    Plant = 1,
    Buffet = 2,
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
    public Guid Id { get; private set; }
    public DecorationKind Kind { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public int Rotation { get; private set; }

    private RoomDecoration() { }

    internal RoomDecoration(DecorationKind kind, RoomPoint position)
    {
        Id = Guid.NewGuid();
        Kind = kind;
        MoveTo(position);
    }

    internal RoomBounds Bounds => SizeFor(Kind).Orient(Rotation).BoundsAt(new(X, Y));

    internal void MoveTo(RoomPoint position)
    {
        var fitted = SizeFor(Kind).Orient(Rotation).Fit(position);
        X = fitted.X;
        Y = fitted.Y;
    }

    internal void Rotate()
    {
        Rotation = (Rotation + 1) % 4;
        MoveTo(new(X, Y));
    }

    internal static DecorationSize SizeFor(DecorationKind kind) => kind switch
    {
        DecorationKind.Plant => new(88, 84),
        DecorationKind.Buffet => new(218, 106),
        DecorationKind.Door => new(105, 115),
        DecorationKind.Window => new(168, 34),
        DecorationKind.Stage => new(245, 138),
        _ => throw new PlanRuleException("Vælg en dekoration fra listen.")
    };
}
