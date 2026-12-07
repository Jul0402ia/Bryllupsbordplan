namespace Bryllupsbordplan.Domain;

public enum GuestNeedColor
{
    Brown = 0, Red = 1, Orange = 2, Yellow = 3, Green = 4, Turquoise = 5,
    Blue = 6, Purple = 7, Pink = 8, Gray = 9, Black = 10, White = 11
}

public sealed record GuestNeedInput(string Label, GuestNeedColor Color = GuestNeedColor.Brown, string? ExistingKey = null);

public sealed class GuestNeed
{
    private GuestNeed() { }

    internal GuestNeed(string label, GuestNeedColor color)
    {
        Key = Guid.NewGuid().ToString("N");
        Edit(label, color);
    }

    public string Key { get; private set; } = "";
    public string Label { get; private set; } = "";
    public GuestNeedColor Color { get; private set; }

    internal void Edit(string label, GuestNeedColor color)
    {
        if (!Enum.IsDefined(color))
            throw new PlanRuleException("Vælg en farve fra listen.");
        Label = label;
        Color = color;
    }
}

public sealed record GuestNeedAssignment(Guid GuestId, string NeedKey);
