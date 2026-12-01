using Bryllupsbordplan.Domain;

namespace Bryllupsbordplan.Components.Planner;

internal enum PortraitGroup { All, Wedding, Older, Adults, Children, Teenagers }

internal sealed record PortraitOption(
    GuestPortrait Portrait, string Label, PortraitGroup Group, string Style, string Hair);

internal static class PortraitCatalog
{
    internal static IReadOnlyList<PortraitOption> Options { get; } =
    [
        new(GuestPortrait.Neutral, "Neutralt portræt", PortraitGroup.All, "neutral", "brown"),
        new(GuestPortrait.Bridesmaid, "Brudepige", PortraitGroup.Wedding, "bridesmaid", "brown"),
        new(GuestPortrait.Groom, "Brudgom", PortraitGroup.Wedding, "groom", "black"),
        new(GuestPortrait.BrideVeil, "Brud med slør", PortraitGroup.Wedding, "bride", "blond"),
        new(GuestPortrait.GroomBowTie, "Brudgom med butterfly", PortraitGroup.Wedding, "groom-bow", "brown"),
        new(GuestPortrait.BestPerson, "Forlover", PortraitGroup.Wedding, "best-person", "black"),
        new(GuestPortrait.FlowerGirl, "Blomsterpige", PortraitGroup.Wedding, "flower-girl", "orange"),
        new(GuestPortrait.RingBearer, "Ringbærer", PortraitGroup.Wedding, "ring-bearer", "brown"),
        new(GuestPortrait.OlderWoman, "Ældre dame", PortraitGroup.Older, "older-woman", "silver"),
        new(GuestPortrait.OlderMan, "Ældre mand", PortraitGroup.Older, "older-man", "silver"),
        new(GuestPortrait.WomanBlond, "Voksen dame, blondt hår", PortraitGroup.Adults, "woman", "blond"),
        new(GuestPortrait.WomanBrown, "Voksen dame, brunt hår", PortraitGroup.Adults, "woman", "brown"),
        new(GuestPortrait.WomanBlack, "Voksen dame, sort hår", PortraitGroup.Adults, "woman", "black"),
        new(GuestPortrait.WomanOrange, "Voksen dame, orange hår", PortraitGroup.Adults, "woman", "orange"),
        new(GuestPortrait.ManBlond, "Voksen mand, blondt hår", PortraitGroup.Adults, "man", "blond"),
        new(GuestPortrait.ManBrown, "Voksen mand, brunt hår", PortraitGroup.Adults, "man", "brown"),
        new(GuestPortrait.ManBlack, "Voksen mand, sort hår", PortraitGroup.Adults, "man", "black"),
        new(GuestPortrait.ManOrange, "Voksen mand, orange hår", PortraitGroup.Adults, "man", "orange"),
        new(GuestPortrait.ManBald, "Voksen mand, uden hår", PortraitGroup.Adults, "bald", "brown"),
        new(GuestPortrait.GirlBlond, "Lille pige, blondt hår", PortraitGroup.Children, "girl", "blond"),
        new(GuestPortrait.GirlBrown, "Lille pige, brunt hår", PortraitGroup.Children, "girl", "brown"),
        new(GuestPortrait.GirlBlack, "Lille pige, sort hår", PortraitGroup.Children, "girl", "black"),
        new(GuestPortrait.GirlOrange, "Lille pige, orange hår", PortraitGroup.Children, "girl", "orange"),
        new(GuestPortrait.BoyBlond, "Lille dreng, blondt hår", PortraitGroup.Children, "boy", "blond"),
        new(GuestPortrait.BoyBrown, "Lille dreng, brunt hår", PortraitGroup.Children, "boy", "brown"),
        new(GuestPortrait.BoyBlack, "Lille dreng, sort hår", PortraitGroup.Children, "boy", "black"),
        new(GuestPortrait.BoyOrange, "Lille dreng, orange hår", PortraitGroup.Children, "boy", "orange"),
        new(GuestPortrait.TeenGirlBlond, "Teenagepige, blondt hår", PortraitGroup.Teenagers, "teen-girl", "blond"),
        new(GuestPortrait.TeenGirlBrown, "Teenagepige, brunt hår", PortraitGroup.Teenagers, "teen-girl", "brown"),
        new(GuestPortrait.TeenGirlBlack, "Teenagepige, sort hår", PortraitGroup.Teenagers, "teen-girl", "black"),
        new(GuestPortrait.TeenGirlOrange, "Teenagepige, orange hår", PortraitGroup.Teenagers, "teen-girl", "orange"),
        new(GuestPortrait.TeenBoyBlond, "Teenagedreng, blondt hår", PortraitGroup.Teenagers, "teen-boy", "blond"),
        new(GuestPortrait.TeenBoyBrown, "Teenagedreng, brunt hår", PortraitGroup.Teenagers, "teen-boy", "brown"),
        new(GuestPortrait.TeenBoyBlack, "Teenagedreng, sort hår", PortraitGroup.Teenagers, "teen-boy", "black"),
        new(GuestPortrait.TeenBoyOrange, "Teenagedreng, orange hår", PortraitGroup.Teenagers, "teen-boy", "orange")
    ];

    private static readonly IReadOnlyDictionary<GuestPortrait, PortraitOption> ByPortrait =
        Options.ToDictionary(option => option.Portrait);

    internal static PortraitOption Get(GuestPortrait portrait) =>
        ByPortrait.TryGetValue(portrait, out var option) ? option : ByPortrait[GuestPortrait.Neutral];

    internal static string Describe(GuestAppearance appearance)
    {
        string label = Get(appearance.Portrait).Label;
        return appearance.WearsGlasses ? $"{label} · Briller" : label;
    }

    internal static string GroupName(PortraitGroup group) => group switch
    {
        PortraitGroup.Wedding => "Bryllup",
        PortraitGroup.Older => "Ældre",
        PortraitGroup.Adults => "Voksne",
        PortraitGroup.Children => "Børn",
        PortraitGroup.Teenagers => "Teenagere",
        _ => "Alle"
    };
}
