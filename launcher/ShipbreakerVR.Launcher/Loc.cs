namespace ShipbreakerVR.Launcher
{
    // The launcher speaks English unless German is chosen (the flag in the header, saved as Language=de in settings.ini).
    internal static class Loc
    {
        public static bool German { get; set; }

        public static string T(string de, string en) => German ? de : en;
    }
}
