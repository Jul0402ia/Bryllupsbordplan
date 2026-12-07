using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Application;

public sealed record SeatView(Guid Id, int Number, RoomPoint Position, GuestView? Guest, bool IsActive);

public sealed record TableView(
    Guid Id, string Name, TableShape Shape, RoomPoint Position, string? Color, TableSize? Size, int SeatSpacingCm, int Rotation,
    FurnitureLayout Layout, IReadOnlyList<SeatView> Seats)
{
    public IReadOnlyList<NeedCount> Needs => Seats
        .SelectMany(seat => seat.Guest?.Needs ?? [])
        .GroupBy(need => need)
        .OrderBy(group => group.Key.Label, PlanSnapshot.NeedOrder)
        .Select(group => new NeedCount(group.Key.Label, group.Key.Color, group.Count()))
        .ToArray();

    public int Capacity => Seats.Count;
    public int UsableSeats => Seats.Count(seat => seat.IsActive);
    public int Occupied => Seats.Count(seat => seat.Guest is not null);
    public int Available => UsableSeats - Occupied;
}

public sealed record NeedCount(string Label, GuestNeedColor Color, int Count);

public sealed record GuestNeedView(string Key, string Label, GuestNeedColor Color);

public sealed record TableConnectionView(TableView First, TableView Second)
{
    public bool Touches(Guid id) => First.Id == id || Second.Id == id;
    public TableView Other(Guid id) => First.Id == id ? Second : First;
}

public sealed record TableGroupView(
    IReadOnlyList<TableView> Tables, RoomBounds Bounds, IReadOnlyList<TableConnectionView> Connections)
{
    public Guid Id => Tables[0].Id;
    public RoomPoint Position => Tables[0].Position;
    public bool IsJoined => Tables.Count > 1;
}

public sealed record GuestConflictView(Guid GuestId, string GuestName, int MinimumBetween);

public sealed record GuestView(
    Guid Id, string Name, Guid? SeatId, string? TableName, int? SeatNumber, GuestAppearance Appearance,
    IReadOnlyList<GuestNeedView> Needs, IReadOnlyList<GuestConflictView> Conflicts)
{
    public bool IsPlaced => SeatId.HasValue;
    public string NeedsText => string.Join(", ", Needs.Select(need => need.Label));
}

public sealed record PlanStatistics(int Guests, int Placed, int Tables, int Seats)
{
    public int Unplaced => Guests - Placed;
    public int Available => Seats - Placed;
}

public sealed record DecorationView(Guid Id, DecorationKind Kind, RoomPoint Position, int Rotation, DecorationSize Size);

public sealed record PlanSnapshot(
    IReadOnlyList<TableView> Tables, IReadOnlyList<GuestView> Guests, IReadOnlyList<TableGroupView> Groups,
    RoomFloor Floor, RoomSize RoomSize, IReadOnlyList<DecorationView> Decorations, IReadOnlyList<GuestNeedView> GuestNeeds)
{
    internal static StringComparer NeedOrder { get; } = StringComparer.Create(
        System.Globalization.CultureInfo.GetCultureInfo("da-DK"), ignoreCase: true);

    public static PlanSnapshot Empty { get; } = new([], [], [], RoomFloor.White, Domain.RoomSize.Default, [], []);

    public PlanStatistics Statistics => new(
        Guests.Count, Guests.Count(guest => guest.IsPlaced), Tables.Count, Tables.Sum(table => table.UsableSeats));

    internal static PlanSnapshot From(SeatingPlan plan)
    {
        var seatLocations = plan.Tables.SelectMany(table => table.Seats
            .Select(seat => (seat.Id, table.Name, seat.Number)))
            .ToDictionary(seat => seat.Id);
        var needsByKey = plan.Needs.ToDictionary(need => need.Key, need => new GuestNeedView(need.Key, need.Label, need.Color));
        var needsByGuest = plan.NeedAssignments.ToLookup(assignment => assignment.GuestId);
        var namesByGuest = plan.Guests.ToDictionary(guest => guest.Id, guest => guest.Name);
        var conflictsByGuest = plan.Conflicts.SelectMany(conflict => new[]
        {
            (GuestId: conflict.FirstGuestId, OtherId: conflict.SecondGuestId, conflict.MinimumBetween),
            (GuestId: conflict.SecondGuestId, OtherId: conflict.FirstGuestId, conflict.MinimumBetween)
        }).ToLookup(conflict => conflict.GuestId);
        var guests = plan.Guests.Select(guest =>
        {
            var needs = needsByGuest[guest.Id].Select(assignment => needsByKey[assignment.NeedKey])
                .OrderBy(need => need.Label, NeedOrder).ToArray();
            var conflicts = conflictsByGuest[guest.Id]
                .Select(conflict => new GuestConflictView(conflict.OtherId, namesByGuest[conflict.OtherId], conflict.MinimumBetween))
                .OrderBy(conflict => conflict.GuestName, NeedOrder).ToArray();
            if (guest.SeatId is Guid seatId && seatLocations.TryGetValue(seatId, out var seat))
                return new GuestView(guest.Id, guest.Name, seatId, seat.Name, seat.Number, guest.Appearance, needs, conflicts);
            return new GuestView(guest.Id, guest.Name, null, null, null, guest.Appearance, needs, conflicts);
        }).OrderBy(guest => guest.Name, StringComparer.Create(
            System.Globalization.CultureInfo.GetCultureInfo("da-DK"), ignoreCase: true)).ToArray();
        var occupants = guests.Where(guest => guest.SeatId.HasValue)
            .ToDictionary(guest => guest.SeatId!.Value);
        var groups = plan.Groups()
            .OrderBy(row => row.Tables.Min(part => part.Table.CreatedAt))
            .ThenBy(row => row.Tables[0].Table.Id)
            .Select(group =>
            {
                var covered = group.CoveredSeats();
                var tables = group.Tables.Select(part =>
                {
                    var table = part.Table;
                    var seats = part.Seats.Select((seat, index) => new SeatView(
                        seat.Id, seat.Number, part.Furniture.Chairs[index], occupants.GetValueOrDefault(seat.Id),
                        !covered.Contains(seat.Id))).ToArray();
                    return new TableView(table.Id, table.Name, table.Shape, part.Position,
                        table.Color, part.Size, part.SeatSpacingCm, part.Rotation, part.Furniture, seats);
                }).ToArray();
                var byId = tables.ToDictionary(table => table.Id);
                var connections = plan.Links.Where(link => byId.ContainsKey(link.FirstTableId))
                    .Select(link => new TableConnectionView(byId[link.FirstTableId], byId[link.SecondTableId])).ToArray();
                return new TableGroupView(tables, group.Bounds, connections);
            }).ToArray();
        var tablesById = groups.SelectMany(group => group.Tables).ToDictionary(table => table.Id);
        var ordered = plan.Tables.OrderBy(table => table.CreatedAt).ThenBy(table => table.Id)
            .Select(table => tablesById[table.Id]).ToArray();
        var decorations = plan.ActiveDecorations.OrderBy(decoration => decoration.Id).Select(decoration => new DecorationView(
            decoration.Id, decoration.Kind, new(decoration.X, decoration.Y), decoration.Rotation,
            decoration.Size)).ToArray();
        return new PlanSnapshot(ordered, guests, groups, plan.Floor, plan.RoomSize, decorations,
            needsByKey.Values.OrderBy(need => need.Label, NeedOrder).ToArray());
    }
}
