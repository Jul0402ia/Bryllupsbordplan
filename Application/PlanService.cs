using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Application;

public interface IPlanStore
{
    Task<SeatingPlan> ReadAsync();
    Task<SeatingPlan> UpdateAsync(Action<SeatingPlan> change);
}

public sealed class PlanService(IPlanStore store)
{
    public async Task<PlanSnapshot> LoadAsync() => PlanSnapshot.From(await store.ReadAsync());

    public Task<PlanSnapshot> AddTableAsync(string name, TableShape shape, int capacity, string? color = null) =>
        ChangeAsync(plan => plan.AddTable(name, shape, capacity, color));

    public Task<PlanSnapshot> EditTableAsync(
        Guid tableId, string name, int capacity, IReadOnlyCollection<Guid> removedSeats, string? color = null) =>
        ChangeAsync(plan => plan.EditTable(tableId, name, capacity, removedSeats, color));

    public Task<PlanSnapshot> MoveTableAsync(Guid tableId, double x, double y) =>
        ChangeAsync(plan => plan.MoveTable(tableId, new RoomPoint(x, y)));

    public async Task<IReadOnlyList<AffectedGuest>> PreviewJoinAsync(Guid leftId, Guid rightId)
    {
        var plan = await store.ReadAsync();
        return plan.PreviewJoin(leftId, rightId).Select(guest => new AffectedGuest(guest.Id, guest.Name)).ToArray();
    }

    public Task<PlanSnapshot> JoinTablesAsync(Guid leftId, Guid rightId, IReadOnlyCollection<Guid> confirmedGuests) =>
        ChangeAsync(plan => plan.JoinTables(leftId, rightId, confirmedGuests));

    public Task<PlanSnapshot> SplitTablesAsync(Guid leftId, Guid rightId) =>
        ChangeAsync(plan => plan.SplitTables(leftId, rightId));

    public Task<PlanSnapshot> DeleteTableAsync(Guid tableId) =>
        ChangeAsync(plan => plan.DeleteTable(tableId));

    public Task<PlanSnapshot> AddGuestAsync(string name, GuestAppearance appearance = default) =>
        ChangeAsync(plan => plan.AddGuest(name, appearance));

    public Task<PlanSnapshot> EditGuestAsync(Guid guestId, string name, GuestAppearance appearance) =>
        ChangeAsync(plan => plan.EditGuest(guestId, name, appearance));

    public Task<PlanSnapshot> DeleteGuestAsync(Guid guestId) =>
        ChangeAsync(plan => plan.DeleteGuest(guestId));

    public Task<PlanSnapshot> MoveGuestAsync(Guid guestId, Guid? seatId) =>
        ChangeAsync(plan =>
        {
            if (seatId is Guid target)
                plan.PlaceGuest(guestId, target);
            else
                plan.RemovePlacement(guestId);
        });

    private async Task<PlanSnapshot> ChangeAsync(Action<SeatingPlan> change) =>
        PlanSnapshot.From(await store.UpdateAsync(change));
}

public sealed record AffectedGuest(Guid Id, string Name);
