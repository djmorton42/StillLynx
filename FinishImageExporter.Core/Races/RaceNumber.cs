namespace FinishImageExporter.Core.Races;

/// <summary>The rules for race numbers, such as <c>34A</c>. All race number comparisons use this class.</summary>
public static class RaceNumber
{
    /// <summary>
    /// The race number without leading zeros and in upper case: <c>05a</c> is <c>5A</c>.
    /// Reason: an operator can type <c>05A</c> for the race that GCPV calls <c>5A</c>.
    /// </summary>
    public static string Normalize(string number)
    {
        var text = number.Trim().ToUpperInvariant();
        var digits = text.TakeWhile(char.IsAsciiDigit).Count();
        var zeros = text.TakeWhile(c => c == '0').Count();
        // One zero stays if the number is only zeros: 00A is 0A.
        return text[Math.Min(zeros, Math.Max(digits - 1, 0))..];
    }

    /// <summary>
    /// Race number order: the number first, then the letters (2A before 10A, 15B before 15BC before 15C).
    /// Race numbers without a number are last. <c>05A</c> and <c>5A</c> are the same.
    /// </summary>
    public static IComparer<string> Comparer { get; } = Comparer<string>.Create((a, b) =>
    {
        var (first, second) = (Normalize(a), Normalize(b));
        var byNumber = LeadingNumber(first).CompareTo(LeadingNumber(second));
        return byNumber != 0 ? byNumber : string.CompareOrdinal(first, second);
    });

    /// <summary>The number at the start of a race number: 34 for 34A. Race numbers without one are last.</summary>
    private static long LeadingNumber(string raceNumber)
    {
        var digits = raceNumber.TakeWhile(char.IsAsciiDigit).Count();
        return digits == 0 ? long.MaxValue : long.TryParse(raceNumber[..digits], out var number) ? number : long.MaxValue - 1;
    }
}
