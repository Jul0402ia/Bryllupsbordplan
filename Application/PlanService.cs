using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Application;

public interface IPlanStore
{
    Task<SeatingPlan> ReadAsync(Guid planId);
    Task<SeatingPlan> UpdateAsync(Guid planId, Action<SeatingPlan> change);
}

public sealed class PlanService(IPlanStore store)
{
    private Guid? _selectedPlan;
    private Guid SelectedPlan => _selectedPlan ?? throw new InvalidOperationException("Vælg en bordplan først.");

    public async Task<PlanSnapshot> OpenAsync(Guid planId)
    {
        var snapshot = PlanSnapshot.From(await store.ReadAsync(planId));
        _selectedPlan = planId;
        return snapshot;
    }

    public Task<PlanSnapshot> AddDecorationAsync(DecorationKind kind) =>
        ChangeAsync(plan => plan.AddDecoration(kind));

    public Task<PlanSnapshot> MoveDecorationAsync(Guid id, RoomPoint position) =>
        ChangeAsync(plan => plan.MoveDecoration(id, position));

    public Task<PlanSnapshot> ResizeDecorationAsync(Guid id, DecorationSize footprint, bool requireExactSize = false) =>
        ChangeAsync(plan => plan.ResizeDecoration(id, footprint, requireExactSize));

    public Task<PlanSnapshot> RotateDecorationAsync(Guid id) => ChangeAsync(plan => plan.RotateDecoration(id));

    public Task<PlanSnapshot> DeleteDecorationAsync(Guid id) => ChangeAsync(plan => plan.DeleteDecoration(id));

    public Task<PlanSnapshot> ResizeRoomAsync(RoomSize size) =>
        ChangeAsync(plan => plan.ResizeRoom(size));

    public Task<PlanSnapshot> ChangeRoomFloorAsync(RoomFloor floor) =>
        ChangeAsync(plan => plan.ChangeRoomFloor(floor));

    public Task<PlanSnapshot> AddTableAsync(string name, TableShape shape, TableSize size, string? color,
        int seatSpacingCm = RoomGeometry.MinimumSeatSpacingCm, int capacity = 0) =>
        ChangeAsync(plan => plan.AddTable(name, shape, capacity, color, size, seatSpacingCm));

    public Task<PlanSnapshot> EditTableAsync(
        Guid tableId, string name, int capacity, IReadOnlyCollection<Guid> removedSeats, string? color = null,
        TableSize? size = null, int? seatSpacingCm = null) =>
        ChangeAsync(plan => plan.EditTable(tableId, name, capacity, removedSeats, color, size, seatSpacingCm));

    public Task<PlanSnapshot> MoveTableAsync(Guid tableId, double x, double y) =>
        ChangeAsync(plan => plan.MoveTable(tableId, new RoomPoint(x, y)));

    public Task<PlanSnapshot> MoveChairAsync(Guid tableId, Guid seatId, int steps) =>
        ChangeAsync(plan => plan.MoveChair(tableId, seatId, steps));

    public Task<PlanSnapshot> RotateTableAsync(Guid tableId) =>
        ChangeAsync(plan => plan.RotateTable(tableId));

    public async Task<IReadOnlyList<AffectedGuest>> PreviewJoinAsync(TableJoin request)
    {
        var plan = await store.ReadAsync(SelectedPlan);
        return plan.PreviewJoin(request).Select(guest => new AffectedGuest(guest.Id, guest.Name)).ToArray();
    }

    public async Task<JoinResult> JoinTablesAsync(TableJoin request, IReadOnlyCollection<Guid> confirmedGuests)
    {
        IReadOnlyList<ConflictRemoval> removals = [];
        var snapshot = await ChangeAsync(plan => removals = plan.JoinTables(request, confirmedGuests));
        return new JoinResult(snapshot, removals);
    }

    public Task<PlanSnapshot> SplitTablesAsync(Guid leftId, Guid rightId) =>
        ChangeAsync(plan => plan.SplitTables(leftId, rightId));

    public Task<PlanSnapshot> DeleteTableAsync(Guid tableId) =>
        ChangeAsync(plan => plan.DeleteTable(tableId));

    public Task<PlanSnapshot> AddGuestAsync(string name, GuestAppearance appearance = default, IReadOnlyList<GuestNeedInput>? needs = null,
        IReadOnlyList<GuestConflictInput>? conflicts = null) =>
        ChangeAsync(plan => plan.AddGuest(name, appearance, needs, conflicts));

    public Task<PlanSnapshot> EditGuestAsync(Guid guestId, string name, GuestAppearance appearance, IReadOnlyList<GuestNeedInput>? needs = null,
        IReadOnlyList<GuestConflictInput>? conflicts = null) =>
        ChangeAsync(plan => plan.EditGuest(guestId, name, appearance, needs, conflicts));

    public Task<PlanSnapshot> AddGuestNeedAsync(string label, GuestNeedColor color) =>
        ChangeAsync(plan => plan.AddGuestNeed(label, color));

    public Task<PlanSnapshot> EditGuestNeedAsync(string key, string label, GuestNeedColor color) =>
        ChangeAsync(plan => plan.EditGuestNeed(key, label, color));

    public Task<PlanSnapshot> DeleteGuestNeedAsync(string key) =>
        ChangeAsync(plan => plan.DeleteGuestNeed(key));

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
        PlanSnapshot.From(await store.UpdateAsync(SelectedPlan, change));
}

public sealed record AffectedGuest(Guid Id, string Name);

public sealed record JoinResult(PlanSnapshot Snapshot, IReadOnlyList<ConflictRemoval> ConflictRemovals);
