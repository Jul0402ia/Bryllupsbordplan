namespace Bryllupsbordplan.Domain;

public sealed class PlanTable
{
    private readonly List<Seat> _seats = [];

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string NameKey { get; private set; } = "";
    public TableShape Shape { get; private set; }
    public string? Color { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public IReadOnlyList<Seat> Seats => _seats;

    private PlanTable() { }

    internal PlanTable(string name, TableShape shape, int capacity, RoomPoint position, string? color)
    {
        Id = Guid.NewGuid();
        CreatedAt = DateTime.UtcNow;
        Shape = shape;
        Edit(name, color);
        SetSeats(PlanSeats(capacity, new HashSet<Guid>()));
        SetPosition(RoomGeometry.Fit(position, RoomGeometry.Create(Shape, capacity)));
    }

    internal void Edit(string name, string? color)
    {
        Name = name;
        NameKey = PlanNames.Key(name);
        Color = color;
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

    internal void SetPosition(RoomPoint point)
    {
        X = point.X;
        Y = point.Y;
    }
}

public sealed class TableLink
{
    public Guid LeftTableId { get; private set; }
    public Guid RightTableId { get; private set; }

    private TableLink() { }

    internal TableLink(Guid leftTableId, Guid rightTableId)
    {
        LeftTableId = leftTableId;
        RightTableId = rightTableId;
    }
}

public sealed class Seat
{
    public Guid Id { get; private set; }
    public Guid TableId { get; private set; }
    public int Number { get; private set; }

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
