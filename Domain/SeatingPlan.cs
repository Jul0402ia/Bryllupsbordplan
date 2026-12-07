namespace Bryllupsbordplan.Domain;

public sealed partial class SeatingPlan(
    IEnumerable<PlanTable> tables, IEnumerable<Guest> guests, IEnumerable<TableLink>? links = null,
    PlanRoom? room = null, IEnumerable<RoomDecoration>? decorations = null,
    IEnumerable<GuestNeed>? needs = null, IEnumerable<GuestNeedAssignment>? needAssignments = null, IEnumerable<GuestConflict>? conflicts = null)
{
    public const int MaxTables = 20;
    public const int MaxSeatsPerTable = 20;

    private readonly List<PlanTable> _tables = [.. tables];
    private readonly List<Guest> _guests = [.. guests];
    private readonly List<TableLink> _links = [.. links ?? []];
    private readonly PlanRoom _room = room ?? new();
    private readonly List<RoomDecoration> _decorations = [.. decorations ?? []];

    private readonly Dictionary<string, GuestNeed> _needs = (needs ?? []).ToDictionary(need => need.Key);
    private readonly HashSet<GuestNeedAssignment> _needAssignments = [.. needAssignments ?? []];

    private readonly Dictionary<(Guid First, Guid Second), GuestConflict> _conflicts =
        (conflicts ?? []).ToDictionary(conflict => conflict.Key);

    public IReadOnlyCollection<GuestConflict> Conflicts => _conflicts.Values;
    public IReadOnlyCollection<GuestNeed> Needs => _needs.Values;
    public IReadOnlyCollection<GuestNeedAssignment> NeedAssignments => _needAssignments;

    public IReadOnlyList<PlanTable> Tables => _tables;
    public IReadOnlyList<Guest> Guests => _guests;
    public IReadOnlyList<TableLink> Links => _links;
    public RoomFloor Floor => _room.Floor;
    public RoomSize RoomSize => _room.Size;
    public IReadOnlyList<RoomDecoration> Decorations => _decorations;
    internal IEnumerable<RoomDecoration> ActiveDecorations =>
        _decorations.Where(decoration => RoomDecoration.IsAvailable(decoration.Kind));

    public void ChangeRoomFloor(RoomFloor floor) => _room.ChangeFloor(floor);

    public void ResizeRoom(RoomSize size)
    {
        size.Validate();
        if (Groups().Any(group => !group.FitsAtAnchor(size)))
            throw new PlanRuleException("Flyt borde og stole ind i det ønskede område, før du gør rummet mindre.");
        if (ActiveDecorations.Any(decoration => !size.Contains(decoration.Bounds)))
            throw new PlanRuleException("Flyt dekorationerne ind i det ønskede område, før du gør rummet mindre.");

        _room.Resize(size);
    }

    public void AddDecoration(DecorationKind kind)
    {
        if (!RoomDecoration.IsAvailable(kind))
            throw new PlanRuleException("Vælg en dekoration fra listen.");

        var furniture = Groups().SelectMany(group => group.Tables).Select(part =>
            RoomBounds.Around(part.Position, part.Furniture.HalfWidth, part.Furniture.HalfHeight));
        var occupied = furniture.Concat(ActiveDecorations.Select(decoration => decoration.Bounds));
        _decorations.Add(new RoomDecoration(kind, DecorationPlacement.Find(kind, occupied, RoomSize), RoomSize));
    }

    public void MoveDecoration(Guid id, RoomPoint position) => FindDecoration(id).MoveTo(position, RoomSize);

    public void ResizeDecoration(Guid id, DecorationSize footprint, bool requireExactSize = false) =>
        FindDecoration(id).ResizeTo(footprint, requireExactSize, RoomSize);

    public void RotateDecoration(Guid id) => FindDecoration(id).Rotate(RoomSize);

    public void DeleteDecoration(Guid id) => _decorations.Remove(FindDecoration(id));

    private RoomDecoration FindDecoration(Guid id) =>
        ActiveDecorations.FirstOrDefault(decoration => decoration.Id == id)
        ?? throw new PlanRuleException("Dekorationen findes ikke længere.");

    public void AddTable(string rawName, TableShape shape, int capacity, string? color = null, TableSize? size = null,
        int seatSpacingCm = RoomGeometry.MinimumSeatSpacingCm)
    {
        if (_tables.Count >= MaxTables)
            throw new PlanRuleException("Der er plads til højst 20 borde i bordplanen.");

        if (!Enum.IsDefined(shape))
            throw new PlanRuleException("Vælg en bordform.");

        if (shape == TableShape.Oval && size is null)
            throw new PlanRuleException("Angiv længde og bredde for det ovale bord.");

        int spacing = size is null ? RoomGeometry.MinimumSeatSpacingCm : seatSpacingCm;
        capacity = size is { } dimensions ? RoomGeometry.MeasuredSeatCount(shape, dimensions, spacing, capacity) : capacity;
        CheckCapacity(capacity);
        string name = UniqueTableName(rawName);
        _tables.Add(new PlanTable(name, shape, capacity, RoomGeometry.StartingPosition(_tables.Count, RoomSize),
            CheckColor(color), size, spacing, RoomSize));
    }

    public void EditTable(
        Guid id, string rawName, int capacity, IReadOnlyCollection<Guid> selectedSeats, string? color = null,
        TableSize? size = null, int? seatSpacingCm = null)
    {
        PlanTable table = FindTable(id);
        string name = UniqueTableName(rawName, id);
        color = CheckColor(color);
        size ??= table.Size;
        int spacing = size is null ? RoomGeometry.MinimumSeatSpacingCm : seatSpacingCm ?? table.SeatSpacingCm;
        capacity = size is { } dimensions ? RoomGeometry.MeasuredSeatCount(table.Shape, dimensions, spacing, capacity) : capacity;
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

        if (capacity != table.Seats.Count || size != table.Size || spacing != table.SeatSpacingCm)
        {
            var seats = table.PlanSeats(capacity, removedSeats);
            bool keepAngles = capacity == table.Seats.Count;
            var part = GroupTable.Capture(table, seats, size, spacing, keepAngles);
            if (keepAngles && seats.Any(seat => seat.EdgeAngle.HasValue) && RoomGeometry.ChairsOverlap(part.Furniture))
            {
                keepAngles = false;
                part = GroupTable.Capture(table, seats, size, spacing, useSavedAngles: false);
            }
            var resized = ResizeGroup(GroupContaining(id), part);
            var position = resized.Fit(resized.Anchor, RoomSize);
            if (spacing != table.SeatSpacingCm && size == table.Size && resized.Tables.Count > 1
                && position != resized.Anchor)
                throw new PlanRuleException("Flyt bordgruppen væk fra væggen, før du ændrer pladsbehovet.");
            if (resized.CoveredSeats().Overlaps(occupied))
                throw new PlanRuleException("Ændringen vil dække en optaget stol. Flyt gæsten, og prøv igen.");

            if (!keepAngles)
            {
                foreach (var seat in seats)
                    seat.SetEdgeAngle(null);
            }
            table.SetSeats(seats);
            resized.MoveTo(position);
        }
        table.Edit(name, color, size, spacing);
    }

    private TableGroup ResizeGroup(TableGroup group, GroupTable resized)
    {
        Guid id = resized.Table.Id;
        var original = group.Tables.Single(part => part.Table.Id == id);
        if (resized.Surface == original.Surface)
            return new TableGroup(group.Tables.Select(part => part.Table.Id == id ? resized : part));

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
        group.MoveTo(group.Fit(group.Anchor + (position - selected.Position), RoomSize));
    }

    public void RotateTable(Guid id)
    {
        var group = GroupContaining(id);
        var pivot = group.Tables.Single(part => part.Table.Id == id).Position;
        var rotated = new TableGroup(group.Tables.Select(part => part.TurnAround(pivot)));
        rotated.MoveTo(rotated.Fit(rotated.Anchor, RoomSize));
    }

    internal IReadOnlyList<Guest> PreviewJoin(TableJoin request) => PrepareJoin(request).Guests;

    public IReadOnlyList<ConflictRemoval> JoinTables(TableJoin request, IReadOnlyCollection<Guid> confirmedGuests)
    {
        var join = PrepareJoin(request);
        if (!join.Guests.Select(guest => guest.Id).ToHashSet().SetEquals(confirmedGuests))
            throw new PlanRuleException("Gæsternes placering har ændret sig. Se, hvem der bliver flyttet, og bekræft igen.");

        var conflictGuests = ConflictsAfterJoin(request, join.ReplacedLink, join.Guests);
        if (join.ReplacedLink?.Other(request.MovingTableId) != request.TargetTableId)
        {
            if (join.ReplacedLink is { } replaced)
                _links.Remove(replaced);
            _links.Add(new TableLink(request.MovingTableId, request.TargetTableId));
        }
        foreach (var guest in join.Guests)
            guest.Assign(null);
        foreach (var guest in conflictGuests.Keys)
            guest.Assign(null);
        join.Group.MoveTo(join.Group.Anchor);
        return conflictGuests.Select(pair => new ConflictRemoval(pair.Key.Name, pair.Value)).ToArray();
    }

    private (TableGroup Group, Guest[] Guests, TableLink? ReplacedLink) PrepareJoin(TableJoin request)
    {
        var replacedLink = request.ReplacingNeighborId is Guid neighborId
            ? FindLink(request.MovingTableId, neighborId) : null;
        var moving = GroupContaining(request.MovingTableId, replacedLink);
        var target = GroupContaining(request.TargetTableId, replacedLink);
        if (moving.Tables[0].Table.Id == target.Tables[0].Table.Id)
            throw new PlanRuleException("Vælg to forskellige borde eller grupper.");

        var movingPart = moving.Tables.Single(part => part.Table.Id == request.MovingTableId);
        var targetPart = target.Tables.Single(part => part.Table.Id == request.TargetTableId);
        if (!RoomGeometry.HasStraightEdges(movingPart.Table.Shape) || !RoomGeometry.HasStraightEdges(targetPart.Table.Shape))
            throw new PlanRuleException("Firkantede og rektangulære borde kan sættes sammen.");

        var shift = request.Position - movingPart.Position;
        if (movingPart.Shift(shift).Surface.Contact(targetPart.Surface) is null)
            throw new PlanRuleException("Træk en lige bordkant hen til en anden bordkant.");

        var moved = moving.Tables.Select(part => part.Shift(shift)).ToArray();
        var group = new TableGroup(target.Tables.Concat(moved));
        var formerNeighbors = replacedLink is null
            ? null : GroupContaining(replacedLink.Other(request.MovingTableId), replacedLink);
        bool overlapsFormerNeighbor = formerNeighbors is not null &&
            moved.Any(part => formerNeighbors.Tables.Any(neighbor => part.Surface.Overlaps(neighbor.Surface)));
        if (group.SurfacesOverlap() || overlapsFormerNeighbor)
            throw new PlanRuleException("Der er et bord i vejen for samlingen.");
        if (!group.FitsAtAnchor(RoomSize))
            throw new PlanRuleException("Der er ikke plads til samlingen ved rummets kant.");

        var covered = group.CoveredSeats();
        var guests = _guests.Where(guest => guest.SeatId is Guid seatId && covered.Contains(seatId)).ToArray();
        return (group, guests, replacedLink);
    }

    private TableLink FindLink(Guid firstId, Guid secondId) =>
        _links.Find(link => link.Touches(firstId) && link.Other(firstId) == secondId)
        ?? throw new PlanRuleException("Samlingen findes ikke længere.");

    public void SplitTables(Guid firstId, Guid secondId)
    {
        var link = FindLink(firstId, secondId);
        var first = CreateGroup(ConnectedTo(firstId, skipped: link));
        var second = CreateGroup(ConnectedTo(secondId, skipped: link));
        var side = first.Tables.Single(part => part.Table.Id == firstId).Surface
            .Contact(second.Tables.Single(part => part.Table.Id == secondId).Surface) ?? TableSide.Right;
        var (firstPosition, secondPosition) = TableGroup.Separate(first, second, side, RoomSize);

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

    private TableGroup GroupContaining(Guid id, TableLink? skipped = null)
    {
        FindTable(id);
        return CreateGroup(ConnectedTo(id, skipped: skipped));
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

    public void AddGuest(string rawName, GuestAppearance appearance = default, IReadOnlyList<GuestNeedInput>? needs = null, IReadOnlyList<GuestConflictInput>? conflicts = null)
    {
        var guest = new Guest(UniqueGuestName(rawName), appearance);
        var parsedConflicts = ParseConflicts(guest, conflicts ?? []);
        SetGuestNeeds(guest.Id, ParseNeeds(needs ?? []));
        SetGuestConflicts(guest.Id, parsedConflicts);
        _guests.Add(guest);
    }

    public void EditGuest(Guid id, string rawName, GuestAppearance appearance, IReadOnlyList<GuestNeedInput>? needs = null, IReadOnlyList<GuestConflictInput>? conflicts = null)
    {
        var guest = FindGuest(id);
        var name = UniqueGuestName(rawName, id);
        var parsedNeeds = needs is null ? null : ParseNeeds(needs);
        var parsedConflicts = conflicts is null ? null : ParseConflicts(guest, conflicts);
        guest.Edit(name, appearance);
        if (parsedConflicts is not null)
            SetGuestConflicts(id, parsedConflicts);
        if (parsedNeeds is not null)
            SetGuestNeeds(id, parsedNeeds);
    }

    public void DeleteGuest(Guid id)
    {
        _guests.Remove(FindGuest(id));
        _needAssignments.RemoveWhere(assignment => assignment.GuestId == id);
        foreach (var conflict in _conflicts.Values.Where(conflict => conflict.Involves(id)).ToArray())
            _conflicts.Remove(conflict.Key);
    }

    public void AddGuestNeed(string rawLabel, GuestNeedColor color)
    {
        var need = new GuestNeed(UniqueNeedLabel(rawLabel), color);
        _needs.Add(need.Key, need);
    }

    public void EditGuestNeed(string key, string rawLabel, GuestNeedColor color) =>
        FindNeed(key).Edit(UniqueNeedLabel(rawLabel, key), color);

    public void DeleteGuestNeed(string key)
    {
        FindNeed(key);
        _needAssignments.RemoveWhere(assignment => assignment.NeedKey == key);
        _needs.Remove(key);
    }

    private GuestNeed FindNeed(string key) => _needs.TryGetValue(key, out var need)
        ? need
        : throw new PlanRuleException("Det særlige behov findes ikke længere.");

    private string UniqueNeedLabel(string rawLabel, string? editingKey = null)
    {
        string label = PlanNames.Need(rawLabel);
        string labelKey = PlanNames.Key(label);
        if (_needs.Values.Any(need => need.Key != editingKey && PlanNames.Key(need.Label) == labelKey))
            throw new PlanRuleException("Der findes allerede et særligt behov med det navn.");
        return label;
    }

    private GuestNeed[] ParseNeeds(IReadOnlyList<GuestNeedInput> inputs)
    {
        var byLabel = _needs.Values.ToDictionary(need => PlanNames.Key(need.Label));
        return inputs.Select(input =>
        {
            if (input.ExistingKey is { } key)
                return FindNeed(key);

            string label = PlanNames.Need(input.Label);
            string labelKey = PlanNames.Key(label);
            if (!byLabel.TryGetValue(labelKey, out var need))
            {
                need = new GuestNeed(label, input.Color);
                byLabel.Add(labelKey, need);
            }
            return need;
        }).ToArray();
    }

    private void SetGuestNeeds(Guid guestId, IReadOnlyList<GuestNeed> needs)
    {
        _needAssignments.RemoveWhere(assignment => assignment.GuestId == guestId);
        foreach (var need in needs)
        {
            _needs.TryAdd(need.Key, need);
            _needAssignments.Add(new GuestNeedAssignment(guestId, need.Key));
        }
    }

    public void RemovePlacement(Guid guestId) => FindGuest(guestId).Assign(null);

    public void PlaceGuest(Guid guestId, Guid seatId)
    {
        Guest guest = FindGuest(guestId);
        var table = _tables.Find(table => table.Seats.Any(seat => seat.Id == seatId));
        if (table is null)
            throw new PlanRuleException("Stolen findes ikke længere. Vælg en ledig stol.");
        if (Groups().Any(group => group.CoveredSeats().Contains(seatId)))
            throw new PlanRuleException("Stolen er skjult ved en bordsamling. Vælg en ledig stol.");

        if (_guests.Any(other => other.Id != guestId && other.SeatId == seatId))
            throw new PlanRuleException("Stolen er optaget. Vælg en ledig stol.");

        var seatedTables = SeatedTables();
        foreach (var conflict in _conflicts.Values.Where(conflict => conflict.Involves(guestId)))
        {
            var otherId = conflict.Other(guestId);
            if (seatedTables.TryGetValue(otherId, out Guid otherTable)
                && TooClose(table.Id, otherTable, conflict.MinimumBetween, _links))
                throw new PlanRuleException(
                    $"Placeringen er for tæt på {FindGuest(otherId).Name}. {DistanceRule(conflict.MinimumBetween)}");
        }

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

public readonly record struct TableJoin(
    Guid MovingTableId, Guid TargetTableId, RoomPoint Position, Guid? ReplacingNeighborId = null);
