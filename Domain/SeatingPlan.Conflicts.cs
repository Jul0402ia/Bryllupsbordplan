namespace Bryllupsbordplan.Domain;

public sealed partial class SeatingPlan
{
    private GuestConflict[] ParseConflicts(Guest guest, IReadOnlyList<GuestConflictInput> inputs)
    {
        var tables = SeatedTables();
        var seen = new HashSet<Guid>();
        var conflicts = new List<GuestConflict>();
        foreach (var input in inputs)
        {
            if (input.OtherGuestId == guest.Id)
                throw new PlanRuleException("En gæst kan ikke have en konflikt med sig selv.");
            if (!seen.Add(input.OtherGuestId))
                throw new PlanRuleException("Den samme konflikt kan kun registreres én gang.");
            if (input.MinimumBetween < 0)
                throw new PlanRuleException("Angiv 0 eller et positivt heltal for borde imellem.");

            var other = FindGuest(input.OtherGuestId);
            if (tables.TryGetValue(guest.Id, out Guid table) && tables.TryGetValue(other.Id, out Guid otherTable)
                && TooClose(table, otherTable, input.MinimumBetween, _links))
                throw new PlanRuleException($"Flyt {guest.Name} eller {other.Name}, før konflikten gemmes. "
                    + DistanceRule(input.MinimumBetween));

            conflicts.Add(new GuestConflict(guest.Id, other.Id, input.MinimumBetween));
        }
        return conflicts.ToArray();
    }

    private void SetGuestConflicts(Guid guestId, IReadOnlyList<GuestConflict> conflicts)
    {
        var retained = conflicts.Select(conflict => conflict.Key).ToHashSet();
        foreach (var existing in _conflicts.Values.Where(conflict => conflict.Involves(guestId)).ToArray())
        {
            if (!retained.Contains(existing.Key))
                _conflicts.Remove(existing.Key);
        }

        foreach (var conflict in conflicts)
        {
            if (_conflicts.TryGetValue(conflict.Key, out var existing))
                existing.MinimumBetween = conflict.MinimumBetween;
            else
                _conflicts.Add(conflict.Key, conflict);
        }
    }

    private Dictionary<Guest, List<string>> ConflictsAfterJoin(
        TableJoin request, TableLink? replacedLink, IReadOnlyCollection<Guest> coveredGuests)
    {
        var removals = new Dictionary<Guest, List<string>>();
        if (_conflicts.Count == 0)
            return removals;

        var movingTables = ConnectedTo(request.MovingTableId, skipped: replacedLink);
        var links = _links.Where(link => link != replacedLink)
            .Append(new TableLink(request.MovingTableId, request.TargetTableId)).ToArray();
        var seats = SeatedTables();
        foreach (var covered in coveredGuests)
            seats.Remove(covered.Id);

        foreach (var conflict in _conflicts.Values)
        {
            if (!seats.TryGetValue(conflict.FirstGuestId, out Guid firstTable)
                || !seats.TryGetValue(conflict.SecondGuestId, out Guid secondTable))
                continue;

            bool firstMoves = movingTables.Contains(firstTable);
            if (firstMoves == movingTables.Contains(secondTable)
                || !TooClose(firstTable, secondTable, conflict.MinimumBetween, links))
                continue;

            var movingGuest = FindGuest(firstMoves ? conflict.FirstGuestId : conflict.SecondGuestId);
            var stationaryGuest = FindGuest(conflict.Other(movingGuest.Id));
            if (!removals.TryGetValue(movingGuest, out var nearby))
                removals.Add(movingGuest, nearby = []);
            nearby.Add(stationaryGuest.Name);
        }
        return removals;
    }

    private Dictionary<Guid, Guid> SeatedTables()
    {
        var tableBySeat = _tables.SelectMany(table => table.Seats).ToDictionary(seat => seat.Id, seat => seat.TableId);
        return _guests.Where(guest => guest.SeatId.HasValue)
            .ToDictionary(guest => guest.Id, guest => tableBySeat[guest.SeatId!.Value]);
    }

    private static bool TooClose(Guid first, Guid second, int minimumBetween, IReadOnlyList<TableLink> links)
    {
        // A path with N connections has N - 1 intervening tables.
        HashSet<Guid> visited = [first];
        Queue<(Guid Table, int Distance)> queue = new();
        queue.Enqueue((first, 0));
        while (queue.TryDequeue(out var current))
        {
            if (current.Table == second)
                return true;
            if (current.Distance == minimumBetween)
                continue;

            foreach (var link in links.Where(link => link.Touches(current.Table)))
            {
                Guid neighbor = link.Other(current.Table);
                if (visited.Add(neighbor))
                    queue.Enqueue((neighbor, current.Distance + 1));
            }
        }
        return false;
    }

    private static string DistanceRule(int minimumBetween) => minimumBetween switch
    {
        0 => "Gæsterne må ikke sidde ved samme bord.",
        1 => "Der skal være mindst ét bord imellem gæsterne i samlingen.",
        _ => $"Der skal være mindst {minimumBetween} borde imellem gæsterne i samlingen."
    };
}
