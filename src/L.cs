using System.Globalization;

namespace DesktopProfiler;

/// <summary>Sprog: dansk hvis Windows' visningssprog er dansk, ellers engelsk. Kan tvinges med --lang da|en.</summary>
public static class L
{
    public static bool Da { get; private set; } = Detect();

    static bool Detect()
    {
        var forced = Environment.GetEnvironmentVariable("DP_LANG");
        if (!string.IsNullOrEmpty(forced)) return forced.StartsWith("da", StringComparison.OrdinalIgnoreCase);
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("da", StringComparison.OrdinalIgnoreCase);
    }

    public static void Force(string lang) => Da = lang.StartsWith("da", StringComparison.OrdinalIgnoreCase);

    public static string T(string da, string en) => Da ? da : en;
}
