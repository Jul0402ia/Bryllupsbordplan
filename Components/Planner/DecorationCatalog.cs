using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Components.Planner;

internal static class DecorationCatalog
{
    internal static (string Name, string ImagePath) For(DecorationKind kind) => kind switch
    {
        DecorationKind.Plant => ("Plante", "decorations/plant.webp"),
        DecorationKind.Buffet => ("Buffetbord", "decorations/buffet-overhead.webp"),
        DecorationKind.Stage => ("Scene", "decorations/stage.webp"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
