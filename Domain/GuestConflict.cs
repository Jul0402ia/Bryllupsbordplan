namespace Bryllupsbordplan.Domain;

public sealed record GuestConflictInput(Guid OtherGuestId, int MinimumBetween);

public sealed class GuestConflict
{
    private GuestConflict() { }

    internal GuestConflict(Guid firstGuestId, Guid secondGuestId, int minimumBetween)
    {
        (FirstGuestId, SecondGuestId) = Pair(firstGuestId, secondGuestId);
        MinimumBetween = minimumBetween;
    }

    public Guid FirstGuestId { get; private set; }
    public Guid SecondGuestId { get; private set; }
    public int MinimumBetween { get; internal set; }

    internal (Guid First, Guid Second) Key => (FirstGuestId, SecondGuestId);

    internal static (Guid First, Guid Second) Pair(Guid a, Guid b) =>
        a.CompareTo(b) < 0 ? (a, b) : (b, a);

    internal bool Involves(Guid guestId) => FirstGuestId == guestId || SecondGuestId == guestId;
    internal Guid Other(Guid guestId) => FirstGuestId == guestId ? SecondGuestId : FirstGuestId;
}

public sealed record ConflictRemoval(string GuestName, IReadOnlyList<string> NearbyGuestNames);
