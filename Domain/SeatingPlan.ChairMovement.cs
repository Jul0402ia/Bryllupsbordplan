namespace Bryllupsbordplan.Domain;

public sealed partial class SeatingPlan
{
    public void MoveChair(Guid tableId, Guid seatId, int steps)
    {
        var part = GroupTable.Capture(FindTable(tableId));
        if (part.Furniture.ChairAngles is not { } angles)
            throw new PlanRuleException("Stole kan flyttes langs kanten af runde og ovale borde.");

        int index = part.Seats.ToList().FindIndex(seat => seat.Id == seatId);
        if (index < 0)
            throw new PlanRuleException("Stolen findes ikke længere.");

        var path = RoomGeometry.GetChairPath(part.Furniture, part.Position, part.Rotation, index, RoomSize);
        int allowed = Math.Clamp(steps, path.FirstStep, path.FirstStep + path.Positions.Count - 1);
        if (allowed != 0)
            part.Seats[index].SetEdgeAngle(RoomGeometry.ChairAngleAt(angles[index], allowed));
    }
}
