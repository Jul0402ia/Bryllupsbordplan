namespace Bryllupsbordplan.Domain;

public sealed class PlanTable
{
    private readonly List<Seat> _seats = [];

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string NameKey { get; private set; } = "";
    public TableShape Shape { get; private set; }
    public string? Color { get; private set; }
    public int? LengthCm { get; private set; }
    public int? WidthCm { get; private set; }
    public int SeatSpacingCm { get; private set; } = RoomGeometry.MinimumSeatSpacingCm;
    public int Rotation { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public IReadOnlyList<Seat> Seats => _seats;
    public TableSize? Size => LengthCm is int length && WidthCm is int width ? new(length, width) : null;

    private PlanTable() { }

    internal PlanTable(string name, TableShape shape, int capacity, RoomPoint position, string? color, TableSize? size, int seatSpacingCm, RoomSize room)
    {
        Id = Guid.NewGuid();
        CreatedAt = DateTime.UtcNow;
        Shape = shape;
        Edit(name, color, size, seatSpacingCm);
        SetSeats(PlanSeats(capacity, new HashSet<Guid>()));
        SetPosition(RoomGeometry.Fit(position, RoomGeometry.Layout(Shape, _seats, size, Rotation, seatSpacingCm), room), Rotation);
    }

    internal void Edit(string name, string? color, TableSize? size, int seatSpacingCm)
    {
        Name = name;
        NameKey = PlanNames.Key(name);
        Color = color;
        LengthCm = size?.LengthCm;
        WidthCm = size?.WidthCm;
        SeatSpacingCm = seatSpacingCm;
    }

    internal IReadOnlyList<Seat> PlanSeats(int capacity, IReadOnlySet<Guid> removedSeats)
    {
        var seats = _seats.Where(seat => !removedSeats.Contains(seat.Id)).ToList();
        for (int number = 1; seats.Count < capacity; number++)
        {
            if (seats.All(seat => seat.Number != number))
                seats.Add(new Seat(Id, number));
        }
        return seats;
    }

    internal void SetSeats(IReadOnlyList<Seat> seats)
    {
        _seats.Clear();
        _seats.AddRange(seats);
    }

    internal void SetPosition(RoomPoint point, int rotation)
    {
        X = point.X;
        Y = point.Y;
        Rotation = rotation;
    }
}

public sealed class TableLink
{
    public Guid FirstTableId { get; private set; }
    public Guid SecondTableId { get; private set; }

    private TableLink() { }

    internal TableLink(Guid firstTableId, Guid secondTableId)
    {
        FirstTableId = firstTableId;
        SecondTableId = secondTableId;
    }

    internal bool Touches(Guid tableId) => FirstTableId == tableId || SecondTableId == tableId;

    internal Guid Other(Guid tableId) => FirstTableId == tableId ? SecondTableId : FirstTableId;
}

public sealed class Seat
{
    public Guid Id { get; private set; }
    public Guid TableId { get; private set; }
    public int Number { get; private set; }
    public double? EdgeAngle { get; private set; }

    internal void SetEdgeAngle(double? angle) => EdgeAngle = angle;

    private Seat() { }

    internal Seat(Guid tableId, int number)
    {
        Id = Guid.NewGuid();
        TableId = tableId;
        Number = number;
    }
}

public sealed class Guest
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string NameKey { get; private set; } = "";
    public Guid? SeatId { get; private set; }
    public GuestPortrait Portrait { get; private set; }
    public bool WearsGlasses { get; private set; }

    public GuestAppearance Appearance => new(Portrait, WearsGlasses);

    private Guest() { }

    internal Guest(string name, GuestAppearance appearance)
    {
        Id = Guid.NewGuid();
        Edit(name, appearance);
    }

    internal void Edit(string name, GuestAppearance appearance)
    {
        if (!Enum.IsDefined(appearance.Portrait))
            throw new PlanRuleException("Vælg en emoji fra listen.");

        Name = name;
        NameKey = PlanNames.Key(name);
        Portrait = appearance.Portrait;
        WearsGlasses = appearance.WearsGlasses;
    }

    internal void Assign(Guid? seatId) => SeatId = seatId;
}
