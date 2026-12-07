namespace Bryllupsbordplan.Domain;

public sealed class GuestNeed
{
    private GuestNeed() { }

    internal GuestNeed(string label)
    {
        Label = label;
        Key = PlanNames.Key(label);
    }

    public string Key { get; private set; } = "";
    public string Label { get; private set; } = "";
}

public sealed record GuestNeedAssignment(Guid GuestId, string NeedKey);
