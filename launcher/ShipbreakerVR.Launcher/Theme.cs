using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ShipbreakerVR.Launcher
{
    // The launcher's look: dark panels with the yellow of the mod's title card ("VR MOD") and its typeface, Rajdhani
    // (Indian Type Foundry, SIL Open Font License 1.1, Fonts\Rajdhani-OFL.txt), built into the exe.
    internal static class Theme
    {
        public static readonly Color Background = Color.FromArgb(15, 17, 20);
        public static readonly Color Panel = Color.FromArgb(24, 27, 32);
        public static readonly Color PanelBorder = Color.FromArgb(42, 47, 55);
        public static readonly Color Field = Color.FromArgb(11, 13, 16);
        public static readonly Color Text = Color.FromArgb(230, 232, 235);
        public static readonly Color Muted = Color.FromArgb(138, 146, 156);
        public static readonly Color Accent = Color.FromArgb(245, 184, 0);
        public static readonly Color AccentHover = Color.FromArgb(255, 204, 51);
        public static readonly Color AccentText = Color.FromArgb(20, 18, 10);
        public static readonly Color Button = Color.FromArgb(35, 40, 48);
        public static readonly Color ButtonHover = Color.FromArgb(46, 52, 62);
        public static readonly Color ButtonBorder = Color.FromArgb(62, 69, 80);
        public static readonly Color Warning = Color.FromArgb(255, 150, 70);

        public static Font Body => Ui(9.5f);
        public static Font BodyBold => Ui(10f, semibold: true);
        public static Font Small => Ui(8.5f);

        // The window's typeface: Segoe UI, for Chinese Microsoft YaHei UI (Segoe UI would take the characters from
        // several fonts, some of them Japanese). One font per size and language, kept for the life of the program.
        private static readonly Dictionary<(Language, float, bool), Font> uiFonts = new Dictionary<(Language, float, bool), Font>();

        public static Font Ui(float size, bool semibold = false)
        {
            var key = (Loc.Current, size, semibold);
            if (!uiFonts.TryGetValue(key, out var font))
            {
                var chinese = Loc.Current == Language.Chinese;
                var family = chinese ? "Microsoft YaHei UI" : semibold ? "Segoe UI Semibold" : "Segoe UI";
                uiFonts[key] = font = new Font(family, size, chinese && semibold ? FontStyle.Bold : FontStyle.Regular);
            }
            return font;
        }

        private static readonly PrivateFontCollection fonts = new PrivateFontCollection();
        private static FontFamily bold, semiBold;

        public static FontFamily DisplayBold => Load().bold;
        public static FontFamily DisplaySemiBold => Load().semiBold;

        public static Font Display(float size, bool heavy = false)
        {
            var family = heavy ? DisplayBold : DisplaySemiBold;
            // A family loaded from a single file offers only that file's style.
            var style = family.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
            if (heavy && family.IsStyleAvailable(FontStyle.Bold)) style = FontStyle.Bold;
            return new Font(family, size, style, GraphicsUnit.Point);
        }

        private static (FontFamily bold, FontFamily semiBold) Load()
        {
            if (bold != null) return (bold, semiBold);
            try
            {
                AddFont("Rajdhani-Bold.ttf");
                AddFont("Rajdhani-SemiBold.ttf");
                // "Rajdhani" holds the bold file, "Rajdhani SemiBold" the semi-bold one.
                foreach (var family in fonts.Families)
                {
                    if (family.Name.IndexOf("SemiBold", StringComparison.OrdinalIgnoreCase) >= 0) semiBold = family;
                    else if (family.Name.StartsWith("Rajdhani", StringComparison.OrdinalIgnoreCase)) bold = family;
                }
            }
            catch (Exception) { }
            bold = bold ?? semiBold ?? new FontFamily("Segoe UI");
            semiBold = semiBold ?? bold;
            return (bold, semiBold);
        }

        private static void AddFont(string name)
        {
            using (var stream = typeof(Theme).Assembly.GetManifestResourceStream("Fonts/" + name))
            {
                if (stream == null) return;
                var data = new byte[stream.Length];
                stream.Read(data, 0, data.Length);
                // The collection keeps a pointer to the memory: it stays allocated for the life of the program.
                var memory = Marshal.AllocCoTaskMem(data.Length);
                Marshal.Copy(data, 0, memory, data.Length);
                fonts.AddMemoryFont(memory, data.Length);
            }
        }

        // Text with wide letter spacing, like the title card. The title card's typeface has no Chinese characters: those
        // come from Microsoft YaHei, a little smaller and on the same baseline.
        public static void DrawSpaced(Graphics g, string text, Font font, Color color, float x, float y, float spacing)
        {
            using (var brush = new SolidBrush(color))
            using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                foreach (var c in text)
                {
                    var s = c.ToString();
                    var (f, dy) = FontFor(g, c, font);
                    g.DrawString(s, f, brush, x, y + dy, format);
                    x += g.MeasureString(s, f, PointF.Empty, format).Width + spacing;
                }
            }
        }

        public static float MeasureSpaced(Graphics g, string text, Font font, float spacing)
        {
            using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                float width = 0;
                foreach (var c in text) width += g.MeasureString(c.ToString(), FontFor(g, c, font).font, PointF.Empty, format).Width + spacing;
                return Math.Max(0, width - spacing);
            }
        }

        internal static bool IsWide(char c) => c >= '\u2E80' && !(c >= '\uFF61' && c <= '\uFFDC');

        private static readonly Dictionary<(float, FontStyle), Font> wideFonts = new Dictionary<(float, FontStyle), Font>();

        private static (Font font, float dy) FontFor(Graphics g, char c, Font font)
        {
            if (!IsWide(c)) return (font, 0);
            var key = (font.SizeInPoints, font.Style);
            if (!wideFonts.TryGetValue(key, out var wide))
                wideFonts[key] = wide = new Font("Microsoft YaHei UI", font.SizeInPoints * 0.82f, FontStyle.Bold, GraphicsUnit.Point);
            return (wide, Ascent(g, font) - Ascent(g, wide));
        }

        private static float Ascent(Graphics g, Font font)
        {
            var family = font.FontFamily;
            var style = family.IsStyleAvailable(font.Style) ? font.Style : family.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
            return font.GetHeight(g) * family.GetCellAscent(style) / family.GetLineSpacing(style);
        }

        // Dark scroll bars on a control (Windows 10 1809 and later; ignored elsewhere).
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        public static void DarkScrollBars(Control control)
        {
            void Set() { try { SetWindowTheme(control.Handle, "DarkMode_Explorer", null); } catch (Exception) { } }
            if (control.IsHandleCreated) Set();
            else control.HandleCreated += (s, e) => Set();
        }

        // A dark title bar (Windows 10 20H1 and later) in the panel colour (Windows 11).
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static void DarkTitleBar(Form form)
        {
            try
            {
                var on = 1;
                DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int));
                var caption = ColorTranslator.ToWin32(Background);
                DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
            }
            catch (Exception) { }
        }

        // The RucksackVR backpack in the title bar of every window (the exe's own icon is set in the project file).
        private static Icon appIcon;
        public static Icon AppIcon
        {
            get
            {
                if (appIcon != null) return appIcon;
                try
                {
                    using (var stream = typeof(Theme).Assembly.GetManifestResourceStream("RucksackVR.ico"))
                        if (stream != null) appIcon = new Icon(stream);
                }
                catch (Exception) { }
                return appIcon;
            }
        }

        public static void Apply(Form form)
        {
            if (AppIcon != null) form.Icon = AppIcon;
            form.BackColor = Background;
            form.ForeColor = Text;
            form.Font = Body;
            form.HandleCreated += (s, e) => DarkTitleBar(form);
        }
    }
}
