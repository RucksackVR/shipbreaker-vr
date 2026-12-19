using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ShipbreakerVR.Launcher
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Loc.German = Settings.Load().Get("Language") == "de";
            if (args.Contains("--english")) Loc.German = false;
            if (args.Contains("--german")) Loc.German = true;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // A change of language builds the window again in the other language, in the same place.
            Rectangle? bounds = null;
            while (true)
            {
                var form = new MainForm(args);
                if (bounds != null) { form.StartPosition = FormStartPosition.Manual; form.Bounds = bounds.Value; }
                Application.Run(form);
                if (!form.LanguageChanged) break;
                bounds = form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
                args = args.Where(a => a != SelfUpdater.AfterUpdateArgument && a != "--english" && a != "--german").ToArray();
            }
        }
    }
}
