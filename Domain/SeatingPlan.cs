namespace Bryllupsbordplan.Domain;

public sealed class SeatingPlan(
    IEnumerable<PlanTable> tables, IEnumerable<Guest> guests, IEnumerable<TableLink>? links = null)
{
    public const int MaxTables = 20;
    public const int MaxSeatsPerTable = 20;

    private readonly List<PlanTable> _tables = [.. tables];
    private readonly List<Guest> _guests = [.. guests];
    private readonly List<TableLink> _links = [.. links ?? []];

    public IReadOnlyList<PlanTable> Tables => _tables;
    public IReadOnlyList<Guest> Guests => _guests;
    public IReadOnlyList<TableLink> Links => _links;

    public void AddTable(string rawName, TableShape shape, int capacity, string? color = null, TableSize? size = null)
    {
        if (_tables.Count >= MaxTables)
            throw new PlanRuleException("Der er plads til højst 20 borde i bordplanen.");

        if (!Enum.IsDefined(shape))
            throw new PlanRuleException("Vælg en bordform.");

        capacity = size is { } dimensions ? RoomGeometry.SeatCapacity(shape, dimensions) : capacity;
        CheckCapacity(capacity);
        string name = UniqueTableName(rawName);
        _tables.Add(new PlanTable(name, shape, capacity, RoomGeometry.StartingPosition(_tables.Count), CheckColor(color), size));
    }

    public void EditTable(
        Guid id, string rawName, int capacity, IReadOnlyCollection<Guid> selectedSeats, string? color = null, TableSize? size = null)
    {
        PlanTable table = FindTable(id);
        string name = UniqueTableName(rawName, id);
        color = CheckColor(color);
        size ??= table.Size;
        capacity = size is { } dimensions ? RoomGeometry.SeatCapacity(table.Shape, dimensions) : capacity;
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

        if (capacity != table.Seats.Count || size != table.Size)
        {
            var seats = table.PlanSeats(capacity, removedSeats);
            var resized = ResizeGroup(GroupContaining(id), GroupTable.Capture(table, seats, size));
            var position = resized.Fit(resized.Anchor);
            if (resized.CoveredSeats().Overlaps(occupied))
                throw new PlanRuleException("De nye mål vil dække en optaget stol. Flyt gæsten, og prøv igen.");

            table.SetSeats(seats);
            resized.MoveTo(position);
        }
        table.Edit(name, color, size);
    }

    private TableGroup ResizeGroup(TableGroup group, GroupTable resized)
    {
        Guid id = resized.Table.Id;
        var original = group.Tables.Single(part => part.Table.Id == id);
        var shifts = new Dictionary<Guid, RoomPoint>();
        foreach (var connection in _links.Where(link => link.Touches(id)))
        {
            Guid neighborId = connection.Other(id);
            var neighbor = group.Tables.Single(part => part.Table.Id == neighborId);
            var side = original.Surface.Contact(neighbor.Surface)
                ?? throw new PlanRuleException("Del samlingen, før du ændrer bordets mål.");
            var shift = resized.Surface.Align(neighbor.Surface, side);
            foreach (var member in ConnectedTo(neighborId, excluding: id))
                shifts.Add(member, shift);
        }

        var updated = new TableGroup(group.Tables.Select(part => part.Table.Id == id
            ? resized
            : part.Shift(shifts.GetValueOrDefault(part.Table.Id))));
        if (updated.SurfacesOverlap())
            throw new PlanRuleException("De nye mål får to borde til at overlappe. Del samlingen, og prøv igen.");
        return updated;
    }

    public void MoveTable(Guid id, RoomPoint position)
    {
        var group = GroupContaining(id);
        var selected = group.Tables.Single(part => part.Table.Id == id);
        group.MoveTo(group.Fit(group.Anchor + (position - selected.Position)));
    }

    public void RotateTable(Guid id)
    {
        var group = GroupContaining(id);
        var pivot = group.Tables.Single(part => part.Table.Id == id).Position;
        var rotated = new TableGroup(group.Tables.Select(part => part.TurnAround(pivot)));
        rotated.MoveTo(rotated.Fit(rotated.Anchor));
    }

    internal IReadOnlyList<Guest> PreviewJoin(TableJoin request) => PrepareJoin(request).Guests;

    public void JoinTables(TableJoin request, IReadOnlyCollection<Guid> confirmedGuests)
    {
        var join = PrepareJoin(request);
        if (!join.Guests.Select(guest => guest.Id).ToHashSet().SetEquals(confirmedGuests))
            throw new PlanRuleException("Gæsternes placering har ændret sig. Se, hvem der bliver flyttet, og bekræft igen.");

        _links.Add(new TableLink(request.MovingTableId, request.TargetTableId));
        foreach (var guest in join.Guests)
            guest.Assign(null);
        join.Group.MoveTo(join.Group.Anchor);
    }

    private (TableGroup Group, Guest[] Guests) PrepareJoin(TableJoin request)
    {
        var moving = GroupContaining(request.MovingTableId);
        var target = GroupContaining(request.TargetTableId);
        if (moving.Tables[0].Table.Id == target.Tables[0].Table.Id)
            throw new PlanRuleException("Vælg to forskellige borde eller grupper.");

        var movingPart = moving.Tables.Single(part => part.Table.Id == request.MovingTableId);
        var targetPart = target.Tables.Single(part => part.Table.Id == request.TargetTableId);
        if (movingPart.Table.Shape == TableShape.Round || targetPart.Table.Shape == TableShape.Round)
            throw new PlanRuleException("Firkantede og rektangulære borde kan sættes sammen.");

        var shift = request.Position - movingPart.Position;
        if (movingPart.Shift(shift).Surface.Contact(targetPart.Surface) is null)
            throw new PlanRuleException("Træk en lige bordkant hen til en anden bordkant.");

        var group = new TableGroup(target.Tables.Concat(moving.Tables.Select(part => part.Shift(shift))));
        if (group.SurfacesOverlap())
            throw new PlanRuleException("Der er et bord i vejen for samlingen.");
        if (!group.FitsAtAnchor())
            throw new PlanRuleException("Der er ikke plads til samlingen ved rummets kant.");

        var covered = group.CoveredSeats();
        var guests = _guests.Where(guest => guest.SeatId is Guid seatId && covered.Contains(seatId)).ToArray();
        return (group, guests);
    }

    public void SplitTables(Guid firstId, Guid secondId)
    {
        var link = _links.Find(link => link.Touches(firstId) && link.Other(firstId) == secondId)
            ?? throw new PlanRuleException("Bordene er allerede adskilt.");
        var first = CreateGroup(ConnectedTo(firstId, skipped: link));
        var second = CreateGroup(ConnectedTo(secondId, skipped: link));
        var side = first.Tables.Single(part => part.Table.Id == firstId).Surface
            .Contact(second.Tables.Single(part => part.Table.Id == secondId).Surface) ?? TableSide.Right;
        var (firstPosition, secondPosition) = TableGroup.Separate(first, second, side);

        _links.Remove(link);
        first.MoveTo(firstPosition);
        second.MoveTo(secondPosition);
    }

    internal IEnumerable<TableGroup> Groups()
    {
        HashSet<Guid> visited = [];
        foreach (var table in _tables)
        {
            if (visited.Contains(table.Id))
                continue;
            var members = ConnectedTo(table.Id);
            visited.UnionWith(members);
            yield return CreateGroup(members);
        }
    }

    private HashSet<Guid> ConnectedTo(Guid id, Guid? excluding = null, TableLink? skipped = null)
    {
        HashSet<Guid> members = [];
        Stack<Guid> next = new();
        next.Push(id);
        while (next.TryPop(out Guid tableId))
        {
            if (tableId == excluding || !members.Add(tableId))
                continue;
            foreach (var link in _links.Where(link => link != skipped && link.Touches(tableId)))
                next.Push(link.Other(tableId));
        }
        return members;
    }

    private TableGroup CreateGroup(IReadOnlySet<Guid> members) =>
        new(_tables.Where(table => members.Contains(table.Id)).OrderBy(table => table.CreatedAt)
            .ThenBy(table => table.Id).Select(GroupTable.Capture));

    private TableGroup GroupContaining(Guid id)
    {
        FindTable(id);
        return CreateGroup(ConnectedTo(id));
    }

    public void DeleteTable(Guid id)
    {
        PlanTable table = FindTable(id);
        var seatIds = table.Seats.Select(seat => seat.Id).ToHashSet();
        foreach (Guest guest in _guests.Where(guest => guest.SeatId is Guid seatId && seatIds.Contains(seatId)))
            guest.Assign(null);

        _links.RemoveAll(link => link.Touches(id));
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
        if (Groups().Any(group => group.CoveredSeats().Contains(seatId)))
            throw new PlanRuleException("Stolen er skjult ved en bordsamling. Vælg en ledig stol.");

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

    private static string? CheckColor(string? color)
    {
        if (string.IsNullOrEmpty(color))
            return null;
        if (color.Length != 7 || color[0] != '#' || color[1..].Any(character => !Uri.IsHexDigit(character)))
            throw new PlanRuleException("Vælg en gyldig bordfarve.");
        return color.ToUpperInvariant();
    }

    private static void CheckCapacity(int capacity)
    {
        if (capacity is < 1 or > MaxSeatsPerTable)
            throw new PlanRuleException("Antallet af stole skal være et helt tal mellem 1 og 20.");
    }
}

public readonly record struct TableJoin(Guid MovingTableId, Guid TargetTableId, RoomPoint Position);
