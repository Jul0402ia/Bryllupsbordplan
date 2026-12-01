using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Application;

public sealed record SeatView(Guid Id, int Number, RoomPoint Position, GuestView? Guest);

public sealed record TableView(
    Guid Id, string Name, TableShape Shape, RoomPoint Position,
    FurnitureLayout Layout, IReadOnlyList<SeatView> Seats)
{
    public int Capacity => Seats.Count;
    public int Occupied => Seats.Count(seat => seat.Guest is not null);
    public int Available => Capacity - Occupied;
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

public sealed record PlanSnapshot(IReadOnlyList<TableView> Tables, IReadOnlyList<GuestView> Guests)
{
    public static PlanSnapshot Empty { get; } = new([], []);

    public PlanStatistics Statistics => new(
        Guests.Count, Guests.Count(guest => guest.IsPlaced), Tables.Count, Tables.Sum(table => table.Capacity));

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
        var tables = plan.Tables.OrderBy(table => table.CreatedAt).ThenBy(table => table.Id).Select(table =>
        {
            var layout = RoomGeometry.Create(table.Shape, table.Seats.Count);
            var seats = table.Seats.OrderBy(seat => seat.Number).Select((seat, index) =>
                new SeatView(seat.Id, seat.Number, layout.Chairs[index], occupants.GetValueOrDefault(seat.Id))).ToArray();
            return new TableView(table.Id, table.Name, table.Shape, new RoomPoint(table.X, table.Y), layout, seats);
        }).ToArray();
        return new PlanSnapshot(tables, guests);
    }
}
