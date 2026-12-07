namespace Bryllupsbordplan.Domain;

public enum RoomFloor
{
    White = 0,
    Oak = 1,
    Parquet = 2,
    Marble = 3,
    Limestone = 4
}

public readonly record struct RoomSize(int Width, int Depth)
{
    public const int DefaultWidth = 1280;
    public const int DefaultDepth = 800;
    public const int MinimumSide = 100;
    public const int MaximumSide = 6000;

    public static RoomSize Default => new(DefaultWidth, DefaultDepth);

    internal void Validate()
    {
        if (Width is < MinimumSide or > MaximumSide || Depth is < MinimumSide or > MaximumSide)
            throw new PlanRuleException("Rummets bredde og længde skal begge være mellem 1 og 60 meter.");
    }

    internal bool Contains(RoomBounds bounds) =>
        bounds.Left >= -RoomBounds.EdgeTolerance && bounds.Top >= -RoomBounds.EdgeTolerance
        && bounds.Right <= Width + RoomBounds.EdgeTolerance && bounds.Bottom <= Depth + RoomBounds.EdgeTolerance;
}

public sealed class PlanRoom
{
    public const int DefaultId = 1;

    public int Id { get; private set; } = DefaultId;
    public RoomFloor Floor { get; private set; }
    public int WidthCm { get; private set; } = RoomSize.DefaultWidth;
    public int DepthCm { get; private set; } = RoomSize.DefaultDepth;
    public RoomSize Size => new(WidthCm, DepthCm);

    internal void Resize(RoomSize size)
    {
        WidthCm = size.Width;
        DepthCm = size.Depth;
    }

    internal void ChangeFloor(RoomFloor floor)
    {
        if (!Enum.IsDefined(floor))
            throw new PlanRuleException("Vælg en gulvtype fra listen.");

        Floor = floor;
    }
}
