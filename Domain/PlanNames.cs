using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Bryllupsbordplan.Domain;

public sealed class PlanRuleException(string message) : Exception(message);

internal static partial class PlanNames
{
    internal static string SavedPlan(string input) =>
        Clean(input, 100, "Skriv et navn på 1–100 tegn til bordplanen.");

    internal static string Table(string input) =>
        Clean(input, 50, "Skriv et bordnavn på 1–50 tegn.");

    internal static string Guest(string input)
    {
        string name = Clean(input, 100, "Skriv et gæstenavn på 1–100 tegn.");
        bool hasLetter = false;

        foreach (Rune rune in name.EnumerateRunes())
        {
            if (Rune.IsLetter(rune))
            {
                hasLetter = true;
                continue;
            }

            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
                or UnicodeCategory.EnclosingMark
                || rune.Value is ' ' or '\'' or '’' or '-' or '‐' or '‑')
                continue;

            throw new PlanRuleException("Brug bogstaver, mellemrum, bindestreger eller apostroffer i gæstens navn.");
        }

        if (!hasLetter)
            throw new PlanRuleException("Gæstens navn skal indeholde mindst ét bogstav.");

        return name;
    }

    internal static string Need(string input) =>
        Clean(input, 100, "Skriv et særligt behov på 1–100 tegn.");

    internal static string Key(string name) => name.ToUpperInvariant().Normalize();

    internal static string NormalizedInputKey(string input) => Key(NormalizeInput(input));

    private static string NormalizeInput(string? input) => Spaces().Replace(input ?? string.Empty, " ").Trim().Normalize();

    private static string Clean(string input, int limit, string message)
    {
        string name = NormalizeInput(input);
        if (name.Length == 0 || new StringInfo(name).LengthInTextElements > limit)
            throw new PlanRuleException(message);
        return name;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
