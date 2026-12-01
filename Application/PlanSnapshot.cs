using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Application;

public sealed record SeatView(Guid Id, int Number, RoomPoint Position, GuestView? Guest, bool IsActive);

public sealed record TableView(
    Guid Id, string Name, TableShape Shape, RoomPoint Position, string? Color,
    FurnitureLayout Layout, IReadOnlyList<SeatView> Seats)
{
    public int Capacity => Seats.Count;
    public int UsableSeats => Seats.Count(seat => seat.IsActive);
    public int Occupied => Seats.Count(seat => seat.Guest is not null);
    public int Available => UsableSeats - Occupied;
}

public sealed record TableRowView(IReadOnlyList<TableView> Tables, RowBounds Bounds)
{
    public Guid Id => Tables[0].Id;
    public RoomPoint Position => Tables[0].Position;
    public bool CanJoin => Tables[0].Shape != TableShape.Round;
    public bool IsJoined => Tables.Count > 1;
    public string Name => string.Join(" + ", Tables.Select(table => table.Name));
}

public sealed record GuestView(
    Guid Id, string Name, Guid? SeatId, string? TableName, int? SeatNumber, GuestAppearance Appearance)
{
    public bool IsPlaced => SeatId.HasValue;
}

public sealed record PlanStatistics(int Guests, int Placed, int Tables, int Seats)
{
    public int Unplaced => Guests - Placed;
    public int Available => Seats - Placed;
}

public sealed record PlanSnapshot(
    IReadOnlyList<TableView> Tables, IReadOnlyList<GuestView> Guests, IReadOnlyList<TableRowView> Rows)
{
    public static PlanSnapshot Empty { get; } = new([], [], []);

    public PlanStatistics Statistics => new(
        Guests.Count, Guests.Count(guest => guest.IsPlaced), Tables.Count, Tables.Sum(table => table.UsableSeats));

    internal static PlanSnapshot From(SeatingPlan plan)
    {
        var seatLocations = plan.Tables.SelectMany(table => table.Seats
            .Select(seat => (seat.Id, table.Name, seat.Number)))
            .ToDictionary(seat => seat.Id);
        var guests = plan.Guests.Select(guest =>
        {
            if (guest.SeatId is Guid seatId && seatLocations.TryGetValue(seatId, out var seat))
                return new GuestView(guest.Id, guest.Name, seatId, seat.Name, seat.Number, guest.Appearance);
            return new GuestView(guest.Id, guest.Name, null, null, null, guest.Appearance);
        }).OrderBy(guest => guest.Name, StringComparer.Create(
            System.Globalization.CultureInfo.GetCultureInfo("da-DK"), ignoreCase: true)).ToArray();
        var occupants = guests.Where(guest => guest.SeatId.HasValue)
            .ToDictionary(guest => guest.SeatId!.Value);
        var rows = plan.Rows()
            .OrderBy(row => row.Tables.Min(part => part.Table.CreatedAt))
            .ThenBy(row => row.Tables[0].Table.Id)
            .Select(row =>
            {
                var tables = row.Tables.Select(part =>
                {
                    var table = part.Table;
                    var seats = part.Seats.Select((seat, index) => new SeatView(
                        seat.Id, seat.Number, part.Furniture.Chairs[index], occupants.GetValueOrDefault(seat.Id),
                        !row.ClosedSeats.Contains(seat.Id))).ToArray();
                    return new TableView(table.Id, table.Name, table.Shape, new RoomPoint(table.X, table.Y),
                        table.Color, part.Furniture, seats);
                }).ToArray();
                return new TableRowView(tables, row.Bounds);
            }).ToArray();
        var tablesById = rows.SelectMany(row => row.Tables).ToDictionary(table => table.Id);
        var ordered = plan.Tables.OrderBy(table => table.CreatedAt).ThenBy(table => table.Id)
            .Select(table => tablesById[table.Id]).ToArray();
        return new PlanSnapshot(ordered, guests, rows);
    }
}
