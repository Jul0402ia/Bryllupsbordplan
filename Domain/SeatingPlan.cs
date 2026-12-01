namespace Bryllupsbordplan.Domain;

public sealed class SeatingPlan(IEnumerable<PlanTable> tables, IEnumerable<Guest> guests)
{
    public const int MaxTables = 20;
    public const int MaxSeatsPerTable = 20;

    private readonly List<PlanTable> _tables = [.. tables];
    private readonly List<Guest> _guests = [.. guests];

    public IReadOnlyList<PlanTable> Tables => _tables;
    public IReadOnlyList<Guest> Guests => _guests;

    public void AddTable(string rawName, TableShape shape, int capacity)
    {
        if (_tables.Count >= MaxTables)
            throw new PlanRuleException("Der er plads til højst 20 borde i bordplanen.");

        if (!Enum.IsDefined(shape))
            throw new PlanRuleException("Vælg en bordform.");

        CheckCapacity(capacity);
        string name = UniqueTableName(rawName);
        _tables.Add(new PlanTable(name, shape, capacity, RoomGeometry.StartingPosition(_tables.Count)));
    }

    public void EditTable(Guid id, string rawName, int capacity, IReadOnlyCollection<Guid> selectedSeats)
    {
        PlanTable table = FindTable(id);
        string name = UniqueTableName(rawName, id);
        CheckCapacity(capacity);

        var occupied = _guests.Where(guest => guest.SeatId.HasValue)
            .Select(guest => guest.SeatId!.Value).ToHashSet();
        if (table.Seats.Count(seat => occupied.Contains(seat.Id)) > capacity)
            throw new PlanRuleException("Flyt nogle af gæsterne, før du sænker antallet af stole så meget.");

        var removedSeats = selectedSeats.ToHashSet();
        int requiredRemovals = Math.Max(0, table.Seats.Count - capacity);
        if (selectedSeats.Count != requiredRemovals || removedSeats.Count != requiredRemovals
            || !removedSeats.IsSubsetOf(table.Seats.Select(seat => seat.Id)))
            throw new PlanRuleException("Vælg det angivne antal ledige stole, der skal fjernes.");

        if (removedSeats.Overlaps(occupied))
            throw new PlanRuleException("En af de valgte stole er optaget. Flyt gæsten, før du fjerner stolen.");

        table.Rename(name);
        if (capacity != table.Seats.Count)
        {
            table.Resize(capacity, removedSeats);
            table.Move(new RoomPoint(table.X, table.Y));
        }
    }

    public void MoveTable(Guid id, RoomPoint position) => FindTable(id).Move(position);

    public void DeleteTable(Guid id)
    {
        PlanTable table = FindTable(id);
        var seatIds = table.Seats.Select(seat => seat.Id).ToHashSet();
        foreach (Guest guest in _guests.Where(guest => guest.SeatId is Guid seatId && seatIds.Contains(seatId)))
            guest.Assign(null);

        _tables.Remove(table);
    }

    public void AddGuest(string rawName, GuestAppearance appearance = default) =>
        _guests.Add(new Guest(UniqueGuestName(rawName), appearance));

    public void EditGuest(Guid id, string rawName, GuestAppearance appearance) =>
        FindGuest(id).Edit(UniqueGuestName(rawName, id), appearance);

    public void DeleteGuest(Guid id) => _guests.Remove(FindGuest(id));

    public void RemovePlacement(Guid guestId) => FindGuest(guestId).Assign(null);

    public void PlaceGuest(Guid guestId, Guid seatId)
    {
        Guest guest = FindGuest(guestId);
        if (!_tables.Any(table => table.Seats.Any(seat => seat.Id == seatId)))
            throw new PlanRuleException("Stolen findes ikke længere. Vælg en ledig stol.");

        if (_guests.Any(other => other.Id != guestId && other.SeatId == seatId))
            throw new PlanRuleException("Stolen er optaget. Vælg en ledig stol.");

        guest.Assign(seatId);
    }

    private PlanTable FindTable(Guid id) => _tables.Find(table => table.Id == id)
        ?? throw new PlanRuleException("Bordet findes ikke længere.");

    private Guest FindGuest(Guid id) => _guests.Find(guest => guest.Id == id)
        ?? throw new PlanRuleException("Gæsten findes ikke længere.");

    private string UniqueTableName(string input, Guid? id = null)
    {
        string name = PlanNames.Table(input);
        string key = PlanNames.Key(name);
        if (_tables.Any(table => table.Id != id && table.NameKey == key))
            throw new PlanRuleException("Der findes allerede et bord med det navn.");
        return name;
    }

    private string UniqueGuestName(string input, Guid? id = null)
    {
        string name = PlanNames.Guest(input);
        string key = PlanNames.Key(name);
        if (_guests.Any(guest => guest.Id != id && guest.NameKey == key))
            throw new PlanRuleException("Der findes allerede en gæst med det navn.");
        return name;
    }

    private static void CheckCapacity(int capacity)
    {
        if (capacity is < 1 or > MaxSeatsPerTable)
            throw new PlanRuleException("Antallet af stole skal være et helt tal mellem 1 og 20.");
    }
}
