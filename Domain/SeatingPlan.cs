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

    public void AddTable(string rawName, TableShape shape, int capacity, string? color = null)
    {
        if (_tables.Count >= MaxTables)
            throw new PlanRuleException("Der er plads til højst 20 borde i bordplanen.");

        if (!Enum.IsDefined(shape))
            throw new PlanRuleException("Vælg en bordform.");

        CheckCapacity(capacity);
        string name = UniqueTableName(rawName);
        _tables.Add(new PlanTable(name, shape, capacity, RoomGeometry.StartingPosition(_tables.Count), CheckColor(color)));
    }

    public void EditTable(
        Guid id, string rawName, int capacity, IReadOnlyCollection<Guid> selectedSeats, string? color = null)
    {
        PlanTable table = FindTable(id);
        string name = UniqueTableName(rawName, id);
        color = CheckColor(color);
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

        if (capacity != table.Seats.Count)
        {
            var existing = RowContaining(id);
            var proposedSeats = table.PlanSeats(capacity, removedSeats);
            var resized = TableRowLayout.Create(existing.Tables.Select(part => part.Table), id, proposedSeats);
            var anchor = resized.Fit(existing.Anchor);

            if (resized.ClosedSeats.Overlaps(occupied))
                throw new PlanRuleException("Det nye antal stole flytter en optaget stol ind i en bordsamling. Flyt gæsten, og prøv igen.");

            table.SetSeats(proposedSeats);
            resized.MoveTo(anchor);
        }
        table.Edit(name, color);
    }

    public void MoveTable(Guid id, RoomPoint position)
    {
        var row = RowContaining(id);
        double offset = row.Tables.Single(part => part.Table.Id == id).Offset;
        row.MoveTo(row.Fit(new RoomPoint(position.X - offset, position.Y)));
    }

    internal IReadOnlyList<Guest> PreviewJoin(Guid leftId, Guid rightId) => PrepareJoin(leftId, rightId).Guests;

    public void JoinTables(Guid leftId, Guid rightId, IReadOnlyCollection<Guid> confirmedGuests)
    {
        var join = PrepareJoin(leftId, rightId);
        if (!join.Guests.Select(guest => guest.Id).ToHashSet().SetEquals(confirmedGuests))
            throw new PlanRuleException("Gæsternes placering har ændret sig. Se, hvem der bliver flyttet, og bekræft igen.");

        _links.Add(join.Link);
        foreach (var guest in join.Guests)
            guest.Assign(null);
        join.Row.MoveTo(join.Anchor);
    }

    public void SplitTables(Guid leftId, Guid rightId)
    {
        var link = _links.Find(link => link.LeftTableId == leftId && link.RightTableId == rightId)
            ?? throw new PlanRuleException("Bordene er allerede adskilt.");
        var tables = RowContaining(leftId).Tables.Select(part => part.Table).ToArray();
        int rightIndex = Array.FindIndex(tables, table => table.Id == rightId);
        var left = TableRowLayout.Create(tables.Take(rightIndex));
        var right = TableRowLayout.Create(tables.Skip(rightIndex));
        var (leftAnchor, rightAnchor) = TableRowLayout.SpaceApart(left, right);

        _links.Remove(link);
        left.MoveTo(leftAnchor);
        right.MoveTo(rightAnchor);
    }

    internal IEnumerable<TableRowLayout> Rows()
    {
        var successors = _links.ToDictionary(link => link.LeftTableId, link => link.RightTableId);
        var linkedOnLeft = _links.Select(link => link.RightTableId).ToHashSet();
        var byId = _tables.ToDictionary(table => table.Id);

        foreach (var first in _tables.Where(table => !linkedOnLeft.Contains(table.Id)))
        {
            List<PlanTable> row = [first];
            while (successors.TryGetValue(row[^1].Id, out Guid next))
                row.Add(byId[next]);

            yield return TableRowLayout.Create(row);
        }
    }

    private TableRowLayout RowContaining(Guid tableId)
    {
        FindTable(tableId);
        return Rows().First(row => row.Tables.Any(part => part.Table.Id == tableId));
    }

    private (TableLink Link, TableRowLayout Row, RoomPoint Anchor, Guest[] Guests) PrepareJoin(Guid leftId, Guid rightId)
    {
        var left = RowContaining(leftId);
        var right = RowContaining(rightId);
        if (left.Tables[0].Table.Id == right.Tables[0].Table.Id)
            throw new PlanRuleException("Vælg to forskellige borde eller rækker.");
        if (left.Tables[0].Table.Shape == TableShape.Round || right.Tables[0].Table.Shape == TableShape.Round)
            throw new PlanRuleException("Firkantede og rektangulære borde kan sættes i forlængelse.");

        var row = TableRowLayout.Create(left.Tables.Concat(right.Tables).Select(part => part.Table));
        var anchor = row.Fit(left.Anchor);
        var guests = _guests.Where(guest => guest.SeatId is Guid seatId && row.ClosedSeats.Contains(seatId)).ToArray();
        return (new TableLink(left.Tables[^1].Table.Id, right.Tables[0].Table.Id), row, anchor, guests);
    }

    public void DeleteTable(Guid id)
    {
        PlanTable table = FindTable(id);
        var seatIds = table.Seats.Select(seat => seat.Id).ToHashSet();
        foreach (Guest guest in _guests.Where(guest => guest.SeatId is Guid seatId && seatIds.Contains(seatId)))
            guest.Assign(null);

        _links.RemoveAll(link => link.LeftTableId == id || link.RightTableId == id);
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
        if (Rows().Any(row => row.ClosedSeats.Contains(seatId)))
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
