using System.Globalization;

namespace ShipbreakerVR.Launcher
{
    // The launcher speaks German on a German Windows and English everywhere else.
    internal static class Loc
    {
        public static bool German { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";

        public static string T(string de, string en) => German ? de : en;
    }
}
