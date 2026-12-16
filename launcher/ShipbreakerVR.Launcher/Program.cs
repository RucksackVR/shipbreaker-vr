using System;
using System.Linq;
using System.Windows.Forms;

namespace ShipbreakerVR.Launcher
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Contains("--english")) Loc.German = false;
            if (args.Contains("--german")) Loc.German = true;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(args));
        }
    }
}
