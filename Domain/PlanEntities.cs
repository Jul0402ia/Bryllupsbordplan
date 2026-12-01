namespace Bryllupsbordplan.Domain;

public sealed class PlanTable
{
    private readonly List<Seat> _seats = [];

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string NameKey { get; private set; } = "";
    public TableShape Shape { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public IReadOnlyList<Seat> Seats => _seats;

    private PlanTable() { }

    internal PlanTable(string name, TableShape shape, int capacity, RoomPoint position)
    {
        Id = Guid.NewGuid();
        CreatedAt = DateTime.UtcNow;
        Shape = shape;
        Rename(name);
        Resize(capacity, new HashSet<Guid>());
        Move(position);
    }

    internal void Rename(string name)
    {
        Name = name;
        NameKey = PlanNames.Key(name);
    }

    internal void Resize(int capacity, HashSet<Guid> removedSeats)
    {
        _seats.RemoveAll(seat => removedSeats.Contains(seat.Id));
        for (int number = 1; _seats.Count < capacity; number++)
        {
            if (_seats.All(seat => seat.Number != number))
                _seats.Add(new Seat(Id, number));
        }
    }

    internal void Move(RoomPoint requested)
    {
        RoomPoint point = RoomGeometry.Fit(requested, RoomGeometry.Create(Shape, _seats.Count));
        X = point.X;
        Y = point.Y;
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
