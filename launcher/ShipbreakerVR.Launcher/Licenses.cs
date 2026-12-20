using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace ShipbreakerVR.Launcher
{
    // Every license that matters for the launcher and the mod, built into the exe from the repository (LICENSE,
    // DISCLAIMER.md, THIRD-PARTY-NOTICES.md, licenses\*, the font's OFL), so the exe handed on alone carries them all.
    internal static class LicenseTexts
    {
        internal sealed class Entry
        {
            public string Title;
            public string Text;
            public bool IsHeader;
            // Running text (the Markdown files and the notice): shown in the normal typeface, not in Consolas.
            public bool Prose;
            public override string ToString() => Title;
        }

        public const string LicensesResource = "Licenses/";
        private const string LicenseFile = "LICENSE";
        private const string DisclaimerFile = "DISCLAIMER.md";
        private const string NoticesFile = "THIRD-PARTY-NOTICES.md";

        public static string Trademark => Loc.T(
            "Hardspace: Shipbreaker ist eine Marke von Blackbird Interactive. ShipbreakerVR ist eine inoffizielle Fan-Mod und steht in keiner Verbindung zu Blackbird Interactive; sie wird von Blackbird Interactive weder unterstützt noch geprüft.",
            "Hardspace: Shipbreaker is a trademark of Blackbird Interactive. ShipbreakerVR is an unofficial fan mod and is not affiliated with, endorsed or reviewed by Blackbird Interactive.");

        public static string Disclaimer => Prose(Read(LicensesResource + DisclaimerFile));

        // A short fingerprint of the disclaimer: when its text changes, the launcher asks once more.
        public static string DisclaimerStamp
        {
            get
            {
                using (var sha = SHA256.Create())
                    return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(Disclaimer ?? "")).Take(6).Select(b => b.ToString("x2")));
            }
        }

        public static List<Entry> All()
        {
            var list = new List<Entry>();
            void Header(string de, string en) => list.Add(new Entry { Title = Loc.T(de, en), IsHeader = true });
            void Add(string title, string text, bool prose = false) { if (!string.IsNullOrEmpty(text)) list.Add(new Entry { Title = title, Text = text, Prose = prose }); }

            Header("ShipbreakerVR (Mod und Launcher)", "ShipbreakerVR (mod and launcher)");
            Add(Loc.T("Lizenz (MIT)", "License (MIT)"), Read(LicensesResource + LicenseFile));
            Add(Loc.T("Haftungsausschluss", "Disclaimer"), Disclaimer, true);
            Add(Loc.T("Markenhinweis", "Trademark notice"), Trademark, true);

            Header("Im Launcher enthalten", "Built into the launcher");
            Add(Loc.T("Schrift Rajdhani (SIL OFL 1.1)", "Rajdhani typeface (SIL OFL 1.1)"), Read("Fonts/Rajdhani-OFL.txt"));

            Header("Mit der Mod installiert", "Installed with the mod");
            Add(Loc.T("Übersicht der Fremdkomponenten", "Third-party components overview"), Prose(Read(LicensesResource + NoticesFile)), true);
            var own = new[] { LicenseFile, DisclaimerFile, NoticesFile };
            foreach (var name in typeof(LicenseTexts).Assembly.GetManifestResourceNames()
                         .Where(n => n.StartsWith(LicensesResource, StringComparison.Ordinal))
                         .Select(n => n.Substring(LicensesResource.Length))
                         .Where(n => !own.Contains(n, StringComparer.OrdinalIgnoreCase))
                         .OrderBy(TitleOf, StringComparer.OrdinalIgnoreCase))
            {
                var body = Read(LicensesResource + name);
                var md = name.EndsWith(".md", StringComparison.OrdinalIgnoreCase);
                Add(TitleOf(name), md ? Prose(body) : body, md);
            }
            return list;
        }

        // "BepInEx-MIT.txt" → "BepInEx (MIT)"; a few names get the components they cover.
        internal static string TitleOf(string file)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (name.Equals("Unity-Companion-License", StringComparison.OrdinalIgnoreCase))
                return "Unity OpenXR, XR Management, Input System (Unity Companion License)";
            if (name.StartsWith("OpenXR-SDK", StringComparison.OrdinalIgnoreCase))
                return "Khronos OpenXR Loader (" + name.Substring("OpenXR-SDK".Length).TrimStart('-') + ")";
            if (name.StartsWith("ShipbreakerVr-Raicuparta", StringComparison.OrdinalIgnoreCase))
                return Loc.T("ShipbreakerVR von Raicuparta", "ShipbreakerVR by Raicuparta") + " (" + name.Substring("ShipbreakerVr-Raicuparta".Length).TrimStart('-') + ")";
            foreach (var kind in new[] { "-MIT", "-LGPL", "-GPL", "-Apache", "-BSD", "-OFL" })
            {
                var at = name.IndexOf(kind, StringComparison.OrdinalIgnoreCase);
                if (at > 0) return name.Substring(0, at) + " (" + name.Substring(at + 1) + ")";
            }
            return name;
        }

        internal static string Read(string resource)
        {
            using (var stream = typeof(LicenseTexts).Assembly.GetManifestResourceStream(resource))
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    return reader.ReadToEnd().Replace("\r\n", "\n").Replace("\n", "\r\n");
            }
        }

        // Markdown as plain running text: the lines of a paragraph joined (the files wrap at a fixed width, the window
        // wraps by its own), heading, bold and code marks dropped, a table's rows as blocks of "column: value" lines.
        internal static string Prose(string markdown)
        {
            if (markdown == null) return null;
            var result = new StringBuilder();
            var paragraph = new StringBuilder();
            void Flush()
            {
                if (paragraph.Length == 0) return;
                result.Append(paragraph).Append("\r\n");
                paragraph.Clear();
            }
            string[] columns = null;
            foreach (var raw in markdown.Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.TrimEnd().Replace("**", "").Replace("`", "");
                var trimmed = line.TrimStart();
                if (trimmed.StartsWith("|"))
                {
                    Flush();
                    var cells = trimmed.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
                    if (cells.All(c => c.Length > 0 && c.All(ch => ch == '-' || ch == ':'))) continue; // the line under the heads
                    if (columns == null) { columns = cells; continue; }
                    result.Append("• ").Append(cells[0]).Append("\r\n");
                    for (var i = 1; i < cells.Length; i++)
                        result.Append("    ").Append(i < columns.Length ? columns[i] + ": " : "").Append(cells[i]).Append("\r\n");
                    result.Append("\r\n");
                    continue;
                }
                columns = null;
                var block = trimmed.Length == 0 || trimmed.StartsWith("#") || trimmed.StartsWith("|") || trimmed.StartsWith("---")
                    || trimmed.StartsWith("- ") || trimmed.StartsWith("* ") || trimmed.StartsWith(">")
                    || (trimmed.Length > 2 && char.IsDigit(trimmed[0]) && (trimmed.IndexOf(". ", StringComparison.Ordinal) is int dot && dot > 0 && dot < 4));
                if (trimmed.StartsWith("#")) line = trimmed.TrimStart('#').Trim();
                if (block)
                {
                    Flush();
                    if (trimmed.Length == 0) { result.Append("\r\n"); continue; }
                    if (trimmed.StartsWith("---")) continue;
                    paragraph.Append(line);
                    // A list item can go on in the next line: it is joined to it like a paragraph.
                    if (trimmed.StartsWith("#")) Flush();
                    continue;
                }
                if (paragraph.Length > 0) paragraph.Append(' ');
                paragraph.Append(trimmed);
            }
            Flush();
            return result.ToString().TrimEnd() + "\r\n";
        }

        // The licenses the mod installed into the game folder (BepInEx\plugins\ShipbreakerVR\licenses).
        public static string InstalledFolder(string game) =>
            game == null ? null : Path.Combine(game, GamePaths.PluginFolder, "licenses");
    }

    // The window behind the "Licenses" link: the list on the left, the text on the right.
    internal sealed class LicensesForm : Form
    {
        private readonly ListBox list = new ListBox();
        private readonly TextBox text = new TextBox();

        public LicensesForm(string game)
        {
            Text = Loc.T("Lizenzen und Haftungsausschluss", "Licenses and disclaimer");
            Theme.Apply(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(980, 640);
            MinimumSize = new Size(640, 400);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(16), BackColor = Theme.Background };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            list.Dock = DockStyle.Fill;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Theme.Panel;
            list.ForeColor = Theme.Text;
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = 28;
            list.IntegralHeight = false;
            list.Margin = new Padding(0, 0, 12, 0);
            list.DrawItem += DrawEntry;
            list.SelectedIndexChanged += (s, e) => ShowSelected();
            foreach (var entry in LicenseTexts.All()) list.Items.Add(entry);
            Theme.DarkScrollBars(list);
            layout.Controls.Add(list, 0, 0);

            var frame = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Field, Padding = new Padding(12, 10, 4, 10), Margin = new Padding(0) };
            text.Multiline = true;
            text.ReadOnly = true;
            text.WordWrap = true;
            text.ScrollBars = ScrollBars.Vertical;
            text.Dock = DockStyle.Fill;
            text.BorderStyle = BorderStyle.None;
            text.BackColor = Theme.Field;
            text.ForeColor = Theme.Text;
            text.Font = new Font("Consolas", 9.5f);
            frame.Controls.Add(text);
            Theme.DarkScrollBars(text);
            layout.Controls.Add(frame, 1, 0);

            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 14, 0, 0), BackColor = Color.Transparent };
            var close = new FlatButton { Text = Loc.T("Schließen", "Close"), DialogResult = DialogResult.Cancel, Primary = true };
            buttons.Controls.Add(close);
            var folder = LicenseTexts.InstalledFolder(game);
            if (folder != null && Directory.Exists(folder))
            {
                var open = new FlatButton { Text = Loc.T("Lizenzordner im Spielordner öffnen", "Open the license folder in the game folder") };
                open.Click += (s, e) =>
                {
                    try
                    {
                        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                        Process.Start(new ProcessStartInfo(explorer, "\"" + folder + "\"") { UseShellExecute = false });
                    }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
                };
                buttons.Controls.Add(open);
            }
            layout.Controls.Add(buttons, 0, 1);
            layout.SetColumnSpan(buttons, 2);
            Controls.Add(layout);
            CancelButton = close;

            var first = list.Items.Cast<LicenseTexts.Entry>().ToList().FindIndex(e => !e.IsHeader);
            if (first >= 0) list.SelectedIndex = first;
        }

        private int lastIndex = -1;
        private readonly Font mono = new Font("Consolas", 9.5f);
        private readonly Font prose = new Font("Segoe UI", 10f);

        private void ShowSelected()
        {
            if (!(list.SelectedItem is LicenseTexts.Entry entry)) return;
            if (entry.IsHeader)
            {
                // A heading is not a text of its own: go on to the next entry in the direction of travel.
                var step = list.SelectedIndex < lastIndex ? -1 : 1;
                var next = list.SelectedIndex + step;
                while (next >= 0 && next < list.Items.Count && ((LicenseTexts.Entry)list.Items[next]).IsHeader) next += step;
                list.SelectedIndex = next >= 0 && next < list.Items.Count ? next : lastIndex;
                return;
            }
            lastIndex = list.SelectedIndex;
            text.Font = entry.Prose ? prose : mono;
            text.Text = entry.Text;
            text.SelectionStart = 0;
            text.ScrollToCaret();
        }

        private void DrawEntry(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var entry = (LicenseTexts.Entry)list.Items[e.Index];
            var selected = !entry.IsHeader && (e.State & DrawItemState.Selected) != 0;
            using (var back = new SolidBrush(selected ? Theme.ButtonHover : Theme.Panel)) e.Graphics.FillRectangle(back, e.Bounds);
            if (selected) using (var bar = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 4, 3, e.Bounds.Height - 8);
            var font = entry.IsHeader ? Theme.Small : Theme.Body;
            var color = entry.IsHeader ? Theme.Accent : selected ? Theme.Text : Theme.Muted;
            var indent = entry.IsHeader ? 10 : 18;
            var title = entry.IsHeader ? entry.Title.ToUpperInvariant() : entry.Title;
            TextRenderer.DrawText(e.Graphics, title, font, new Rectangle(e.Bounds.X + indent, e.Bounds.Y, e.Bounds.Width - indent - 4, e.Bounds.Height),
                color, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    // Shown once before the first installation (and again when the disclaimer's text has changed).
    internal sealed class DisclaimerDialog : Form
    {
        public DisclaimerDialog()
        {
            Text = Loc.T("Haftungsausschluss", "Disclaimer");
            Theme.Apply(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(820, 600);
            MinimumSize = new Size(560, 380);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = MaximizeBox = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(16), BackColor = Theme.Background };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(new Label
            {
                Text = Loc.T("Bitte vor der ersten Installation lesen. Die Mod ist ein inoffizielles, kostenloses Hobbyprojekt; die Nutzung geschieht auf eigenes Risiko.",
                    "Please read before the first installation. The mod is an unofficial, free hobby project; you use it at your own risk."),
                AutoSize = true, MaximumSize = new Size(780, 0), ForeColor = Theme.Text, Margin = new Padding(0, 0, 0, 10),
            });

            var frame = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Field, Padding = new Padding(12, 10, 4, 10), Margin = new Padding(0) };
            var text = new TextBox
            {
                Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None, BackColor = Theme.Field, ForeColor = Theme.Text, Font = new Font("Segoe UI", 10f),
                Text = LicenseTexts.Disclaimer ?? "",
            };
            frame.Controls.Add(text);
            Theme.DarkScrollBars(text);
            layout.Controls.Add(frame);

            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 14, 0, 0), BackColor = Color.Transparent };
            var cancel = new FlatButton { Text = Loc.T("Abbrechen", "Cancel"), DialogResult = DialogResult.Cancel };
            var ok = new FlatButton { Text = Loc.T("Gelesen und einverstanden", "Read and agreed"), DialogResult = DialogResult.OK, Primary = true };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            layout.Controls.Add(buttons);
            Controls.Add(layout);
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += (s, e) => { text.SelectionStart = 0; text.SelectionLength = 0; ok.Focus(); };
        }
    }
}
