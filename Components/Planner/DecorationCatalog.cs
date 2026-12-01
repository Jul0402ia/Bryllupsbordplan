using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Components.Planner;

internal static class DecorationCatalog
{
    internal static string Name(DecorationKind kind) => kind switch
    {
        DecorationKind.Plant => "Plante",
        DecorationKind.Buffet => "Buffetbord",
        DecorationKind.Door => "Dør",
        DecorationKind.Window => "Vindue",
        DecorationKind.Stage => "Scene",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static string ImagePath(DecorationKind kind) => $"decorations/{kind.ToString().ToLowerInvariant()}.webp";
}
