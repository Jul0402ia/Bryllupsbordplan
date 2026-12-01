namespace Bryllupsbordplan.Domain;

public enum RoomFloor
{
    White = 0,
    Oak = 1,
    Parquet = 2,
    Marble = 3,
    Limestone = 4
}

public sealed class PlanRoom
{
    public const int DefaultId = 1;

    public int Id { get; private set; } = DefaultId;
    public RoomFloor Floor { get; private set; }

    internal void ChangeFloor(RoomFloor floor)
    {
        if (!Enum.IsDefined(floor))
            throw new PlanRuleException("Vælg en gulvtype fra listen.");

        Floor = floor;
    }
}
