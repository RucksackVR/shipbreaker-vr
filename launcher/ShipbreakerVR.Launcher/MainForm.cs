using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ShipbreakerVR.Launcher
{
    // The launcher's window, built in code: game folder, mod version (install, update, switch, remove), own posters,
    // and a log at the bottom.
    internal sealed class MainForm : Form
    {
        private readonly Settings settings = Settings.Load();
        private readonly LauncherConfig config;
        private readonly string[] args;
        private readonly string logFile = Path.Combine(LauncherConfig.DataFolder, "launcher.log");

        private string game;
        private List<ReleaseFile> modFiles = new List<ReleaseFile>();
        private ReleaseFile launcherUpdate;
        private ReleaseFile modUpdate;
        private InstallStatus status;
        private bool busy;

        // Controls
        private readonly HeaderBanner header = new HeaderBanner();
        private readonly NoticeBar launcherNotice = new NoticeBar("Launcher-Update");
        private readonly NoticeBar modNotice = new NoticeBar("Mod-Update");

        private readonly Label gameLabel = new Label();
        private readonly FlatButton findGameButton = new FlatButton();
        private readonly FlatButton chooseGameButton = new FlatButton();
        private readonly FlatButton startGameButton = new FlatButton { Primary = true };

        private readonly Label installedLabel = new Label();
        private readonly Label warningLabel = new Label();
        private readonly ComboBox versionBox = new ComboBox();
        private readonly CheckBox prereleaseBox = new CheckBox();
        private readonly LinkLabel notesLink = new LinkLabel();
        private readonly FlatButton installButton = new FlatButton { Primary = true };
        private readonly FlatButton uninstallButton = new FlatButton();
        private readonly FlatButton zipButton = new FlatButton();
        private readonly FlatButton reloadButton = new FlatButton { RefreshIcon = true };
        private readonly ToolTip tips = new ToolTip { InitialDelay = 300, ReshowDelay = 100, AutoPopDelay = 8000 };

        private readonly Label posterLabel = new Label();
        private readonly FlatButton posterOpenButton = new FlatButton { Primary = true };
        private readonly FlatButton posterChooseButton = new FlatButton();
        private readonly FlatButton posterShortcutButton = new FlatButton();
        private readonly FlatButton posterResetButton = new FlatButton();

        private readonly ThinProgress progress = new ThinProgress();
        private readonly TextBox logBox = new TextBox();

        public MainForm(string[] args)
        {
            this.args = args;
            config = new LauncherConfig(settings);
            BuildLayout();
        }

        // --- Layout ---

        private const int TextWidth = 860;
        private bool fitting;

        private void BuildLayout()
        {
            Text = $"ShipbreakerVR Launcher {SelfUpdater.Current}";
            Theme.Apply(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(960, 990);
            MinimumSize = new Size(860, 480);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            var outer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(0), Margin = new Padding(0), BackColor = Theme.Background };
            outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(outer);
            header.Version = SelfUpdater.Current?.ToString();
            header.Language = Loc.Current;
            header.LanguageClicked += (s, e) => ShowLanguageMenu();
            outer.Controls.Add(header);

            // The trademark notice, in small print right under the header's stripes.
            var trademark = new Label
            {
                Text = LicenseTexts.Trademark,
                AutoSize = true, MaximumSize = new Size(TextWidth + 40, 0), ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(24, 6, 24, 0),
            };
            outer.Controls.Add(trademark);

            // The rest scrolls when the window is lower than its content (laptops, large Windows scaling); on a big
            // enough window the log takes the room that is left.
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = new Padding(0), BackColor = Theme.Background };
            var root = new TableLayoutPanel { Location = Point.Empty, ColumnCount = 1, Padding = new Padding(24, 8, 24, 6), Margin = new Padding(0), BackColor = Theme.Background };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            scroll.Controls.Add(root);
            Theme.DarkScrollBars(scroll);
            outer.Controls.Add(scroll);

            // A button at the bottom, outside the scrolling part, framed in yellow so it is seen: every license of
            // launcher and mod, and the disclaimer.
            var licensesButton = new FlatButton { Outlined = true, DocumentIcon = true, Margin = new Padding(24, 0, 24, 6) };
            Setup(licensesButton, Loc.T("Lizenzen und Haftungsausschluss", "Licenses and disclaimer"), (s, e) => ShowLicenses());
            outer.Controls.Add(licensesButton);
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 220));
            outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            void FitRoot()
            {
                var width = scroll.ClientSize.Width;
                if (width <= 0) return;
                var needed = root.GetPreferredSize(new Size(width, 0)).Height;
                root.Size = new Size(width, Math.Max(needed, scroll.ClientSize.Height));
            }
            scroll.Resize += (s, e) => FitRoot();
            root.Layout += (s, e) => { if (!fitting) { fitting = true; try { FitRoot(); } finally { fitting = false; } } };

            // New versions: of the launcher, and of the mod
            Setup(launcherNotice.Action, Loc.T("Launcher aktualisieren", "Update launcher"), (s, e) => UpdateLauncher());
            launcherNotice.Notes.LinkClicked += (s, e) => { if (launcherUpdate != null) OpenUrl(launcherUpdate.Release.Page); };
            root.Controls.Add(launcherNotice);
            Setup(modNotice.Action, Loc.T("Jetzt aktualisieren", "Update now"), (s, e) => { if (modUpdate != null) InstallFile(modUpdate); });
            modNotice.Notes.LinkClicked += (s, e) => { if (modUpdate != null) OpenUrl(modUpdate.Release.Page); };
            root.Controls.Add(modNotice);

            // Game
            var gameBox = new Section(Loc.T("Spiel", "Game"));
            var gameTable = Stack();
            Style(gameLabel, Theme.Text);
            gameTable.Controls.Add(gameLabel);
            var gameRow = Row();
            Setup(startGameButton, Loc.T("Spiel starten", "Start game"), (s, e) => StartGame());
            Setup(findGameButton, Loc.T("Automatisch suchen", "Find automatically"), (s, e) => FindGame(true));
            Setup(chooseGameButton, Loc.T("Ordner wählen …", "Choose folder …"), (s, e) => ChooseGame());
            gameRow.Controls.AddRange(new Control[] { startGameButton, findGameButton, chooseGameButton });
            gameTable.Controls.Add(gameRow);
            gameBox.Controls.Add(gameTable);
            root.Controls.Add(gameBox);

            // Mod
            var modBox = new Section("ShipbreakerVR");
            var modTable = Stack();
            Style(installedLabel, Theme.Text);
            installedLabel.Font = Theme.Ui(11f, semibold: true);
            Style(warningLabel, Theme.Warning);
            warningLabel.Visible = false;
            modTable.Controls.Add(installedLabel);
            modTable.Controls.Add(warningLabel);
            var versionRow = Row();
            var versionLabel = new Label { Text = Loc.T("Version", "Version"), AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, 8, 8, 0) };
            versionBox.DropDownStyle = ComboBoxStyle.DropDownList;
            versionBox.FlatStyle = FlatStyle.Flat;
            versionBox.BackColor = Theme.Field;
            versionBox.ForeColor = Theme.Text;
            versionBox.DrawMode = DrawMode.OwnerDrawFixed;
            versionBox.ItemHeight = 26;
            versionBox.MaxDropDownItems = 16;
            versionBox.DrawItem += DrawVersionItem;
            versionBox.DropDown += (s, e) => FitVersionDropDown();
            versionBox.Width = 470;
            versionBox.Margin = new Padding(0, 2, 16, 0);
            versionBox.SelectedIndexChanged += (s, e) => UpdateButtons();
            prereleaseBox.Text = Loc.T("Testversionen zeigen", "Show test versions");
            prereleaseBox.AutoSize = true;
            prereleaseBox.ForeColor = Theme.Text;
            prereleaseBox.FlatStyle = FlatStyle.Flat;
            prereleaseBox.FlatAppearance.BorderColor = Theme.ButtonBorder;
            prereleaseBox.FlatAppearance.CheckedBackColor = Theme.Accent;
            prereleaseBox.Margin = new Padding(0, 7, 16, 0);
            prereleaseBox.Checked = settings.GetBool("ShowPrereleases");
            prereleaseBox.CheckedChanged += (s, e) => { settings.Set("ShowPrereleases", prereleaseBox.Checked ? "true" : null); FillVersions(); };
            notesLink.Text = Loc.T("Versionshinweise", "Release notes");
            notesLink.AutoSize = true;
            notesLink.LinkColor = notesLink.ActiveLinkColor = Theme.Accent;
            notesLink.VisitedLinkColor = Theme.Accent;
            notesLink.DisabledLinkColor = Theme.Muted;
            notesLink.LinkBehavior = LinkBehavior.HoverUnderline;
            notesLink.Margin = new Padding(0, 8, 0, 0);
            notesLink.LinkClicked += (s, e) => { if (SelectedFile != null) OpenUrl(SelectedFile.Release.Page); };
            versionRow.Controls.AddRange(new Control[] { versionLabel, versionBox, prereleaseBox, notesLink });
            versionRow.Margin = new Padding(0, 12, 0, 0);
            modTable.Controls.Add(versionRow);
            var modRow = Row();
            Setup(installButton, Loc.T("Installieren", "Install"), (s, e) => InstallSelected());
            Setup(uninstallButton, Loc.T("Deinstallieren …", "Uninstall …"), (s, e) => Uninstall());
            Setup(zipButton, Loc.T("ZIP-Datei installieren …", "Install ZIP file …"), (s, e) => InstallZip());
            Setup(reloadButton, Loc.T("Neu prüfen", "Refresh"), (s, e) => { RefreshStatus(); FetchReleases(); OfferToPutBack(); });
            tips.SetToolTip(reloadButton, Loc.T("Neu prüfen: Spielordner und GitHub erneut nach Versionen durchsuchen",
                "Refresh: look at the game folder and GitHub for versions again"));
            modRow.Controls.AddRange(new Control[] { installButton, uninstallButton, zipButton, reloadButton });
            modTable.Controls.Add(modRow);
            modTable.Controls.Add(Hint(Loc.T("Einstellungen, eigene Poster und Spielstände bleiben beim Aktualisieren und Deinstallieren erhalten.",
                "Settings, own posters and save games are kept when updating or uninstalling.")));
            modBox.Controls.Add(modTable);
            root.Controls.Add(modBox);

            // Posters
            var posterBox = new Section(Loc.T("Eigene Poster in der Station", "Own posters in the station"));
            var posterTable = Stack();
            Style(posterLabel, Theme.Text);
            posterTable.Controls.Add(posterLabel);
            var posterRow = Row();
            Setup(posterOpenButton, Loc.T("Ordner öffnen", "Open folder"), (s, e) => Run(() => PosterFolder.Open(game)));
            Setup(posterChooseButton, Loc.T("Anderen Ordner wählen …", "Choose another folder …"), (s, e) => ChoosePosterFolder());
            Setup(posterShortcutButton, Loc.T("Desktop-Verknüpfung anlegen", "Create desktop shortcut"), (s, e) => TogglePosterShortcut());
            Setup(posterResetButton, Loc.T("Standardordner", "Default folder"), (s, e) => ResetPosterFolder());
            posterRow.Controls.AddRange(new Control[] { posterOpenButton, posterChooseButton, posterShortcutButton, posterResetButton });
            posterTable.Controls.Add(posterRow);
            posterTable.Controls.Add(Hint(Loc.T("Bilder als PNG oder JPG hineinlegen; sie erscheinen nach dem nächsten Spielstart an den Postern der Station.",
                "Put pictures (PNG or JPG) in there; they show up on the station's posters after the next game start.")));
            posterBox.Controls.Add(posterTable);
            root.Controls.Add(posterBox);

            // Progress and log
            progress.Dock = DockStyle.Fill;
            progress.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(progress);
            var logFrame = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Field, Padding = new Padding(12, 8, 6, 8), Margin = new Padding(0), MinimumSize = new Size(0, 96) };
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.Dock = DockStyle.Fill;
            logBox.BorderStyle = BorderStyle.None;
            logBox.BackColor = Theme.Field;
            logBox.ForeColor = Theme.Muted;
            logBox.Font = new Font("Consolas", 9f);
            logFrame.Controls.Add(logBox);
            Theme.DarkScrollBars(logBox);
            root.Controls.Add(logFrame);

            for (var i = 0; i < root.Controls.Count - 1; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        }

        private static void Style(Label label, Color color)
        {
            label.AutoSize = true;
            label.MaximumSize = new Size(TextWidth, 0);
            label.ForeColor = color;
            label.Margin = new Padding(0, 0, 0, 4);
        }

        private static Label Hint(string text) => new Label
        {
            Text = text, AutoSize = true, MaximumSize = new Size(TextWidth, 0), ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 10, 0, 0),
        };

        private void DrawVersionItem(object sender, DrawItemEventArgs e)
        {
            var selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var back = new SolidBrush(selected ? Theme.ButtonHover : Theme.Field)) e.Graphics.FillRectangle(back, e.Bounds);
            if (e.Index < 0) return;
            // Three columns: the version, the release's title, and on the right the marks (latest, test, installed).
            // The title gets what is left and ends in "…" in the closed box; the open list is wide enough for the whole title.
            var item = (VersionItem)versionBox.Items[e.Index];
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            var on = versionBox.Enabled;
            var x = e.Bounds.X + 6;
            var right = e.Bounds.Right - 6;
            TextRenderer.DrawText(e.Graphics, item.Version, versionBox.Font, new Rectangle(x, e.Bounds.Y, versionColumn, e.Bounds.Height),
                on ? Theme.Accent : Theme.Muted, flags);
            x += versionColumn + 12;
            if (item.Marks.Length > 0)
            {
                var width = TextRenderer.MeasureText(e.Graphics, item.Marks, Theme.Small, Size.Empty, flags).Width;
                right -= width;
                TextRenderer.DrawText(e.Graphics, item.Marks, Theme.Small, new Rectangle(right, e.Bounds.Y, width, e.Bounds.Height),
                    Theme.Muted, flags);
                right -= 12;
            }
            if (item.Title.Length > 0 && right > x)
                TextRenderer.DrawText(e.Graphics, item.Title, versionBox.Font, new Rectangle(x, e.Bounds.Y, right - x, e.Bounds.Height),
                    on ? Theme.Text : Theme.Muted, flags | TextFormatFlags.EndEllipsis);
        }

        private int versionColumn = 40;

        // The open list grows to the widest entry (whole title), at most as wide as the screen allows.
        private void FitVersionDropDown()
        {
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            var widest = versionBox.Width;
            foreach (VersionItem item in versionBox.Items)
            {
                var width = 6 + versionColumn + 12 + TextRenderer.MeasureText(item.Title, versionBox.Font, Size.Empty, flags).Width;
                if (item.Marks.Length > 0) width += 12 + TextRenderer.MeasureText(item.Marks, Theme.Small, Size.Empty, flags).Width;
                widest = Math.Max(widest, width + 6 + SystemInformation.VerticalScrollBarWidth + 4);
            }
            var screen = Screen.FromControl(versionBox).WorkingArea;
            var left = versionBox.PointToScreen(Point.Empty).X;
            versionBox.DropDownWidth = Math.Max(versionBox.Width, Math.Min(widest, screen.Right - left - 8));
        }

        private static FlowLayoutPanel Stack() =>
            new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill, BackColor = Color.Transparent };

        private static FlowLayoutPanel Row() =>
            new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoSize = true, Margin = new Padding(0, 12, 0, 0), BackColor = Color.Transparent };

        private static void Setup(Button button, string text, EventHandler click)
        {
            button.Text = text;
            button.Click += click;
        }

        // --- Start ---

        // Smaller screens (or a large Windows scaling): the window never grows past the screen; the log gives way.
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var area = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
            if (Height > area.Height || Width > area.Width)
            {
                Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
                Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
            }
        }

        // Set when the window closes to come back in another language.
        public bool LanguageChanged { get; private set; }

        // The menu under the flag: every language with its flag and its own name.
        private void ShowLanguageMenu()
        {
            if (busy) return;
            var menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = true, ImageScalingSize = new Size(HeaderBanner.FlagWidth, HeaderBanner.FlagHeight), Font = Theme.Body };
            foreach (var info in Loc.All)
            {
                var language = info.Language;
                var item = new ToolStripMenuItem(info.Name, HeaderBanner.FlagImage(language)) { Checked = language == Loc.Current, Padding = new Padding(0, 4, 12, 4) };
                item.Click += (s, e) => SwitchLanguage(language);
                menu.Items.Add(item);
            }
            // Under the list: the translations beyond German and English are machine-made; a click opens the
            // project's issues on GitHub to report a mistake.
            menu.Items.Add(new ToolStripSeparator());
            var note = new ToolStripMenuItem(Loc.T(
                "Español, Français, Italiano und 简体中文 sind automatisch übersetzt.\nFehler gefunden? Bitte hier melden (GitHub).",
                "Español, Français, Italiano and 简体中文 are machine-translated.\nFound a mistake? Please report it here (GitHub)."))
            {
                Font = Theme.Small, Tag = DarkMenuRenderer.Note, Padding = new Padding(0, 2, 12, 4),
            };
            note.Click += (s, e) => OpenUrl($"https://github.com/{config.ModRepo}/issues");
            menu.Items.Add(note);
            menu.Closed += (s, e) => BeginInvoke((Action)menu.Dispose);
            var area = header.LanguageBounds;
            menu.Show(header, new Point(area.Right - menu.GetPreferredSize(Size.Empty).Width, area.Bottom + 2));
        }

        private void SwitchLanguage(Language language)
        {
            if (busy || language == Loc.Current) return;
            Loc.Current = language;
            settings.Set("Language", Loc.Of(language).Code);
            LanguageChanged = true;
            Close();
        }

        // The game folder is being changed right now (install, update, removal, putting an interrupted run back).
        private bool changingFiles;
        // The window is gone: what still comes back from GitHub or a download must not touch its controls any more
        // (the language switch closes this window and opens the next one in the same program).
        private bool closed;

        // While the game folder is being changed the window stays open: ending the program then would leave the change
        // half done. It takes a moment only; a download before it can be left at any time.
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (changingFiles)
            {
                e.Cancel = true;
                if (e.CloseReason == CloseReason.UserClosing)
                    MessageBox.Show(this, Loc.T("Der Launcher ändert gerade Dateien im Spielordner. Bitte einen Moment warten, bis er fertig ist.",
                        "The launcher is changing files in the game folder right now. Please wait a moment until it has finished."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            closed = true;
            base.OnFormClosed(e);
        }

        // Work on the game folder, off the window's thread; the window cannot be closed meanwhile.
        private async Task ChangeFiles(Action work)
        {
            changingFiles = true;
            try { await Task.Run(work); }
            finally { changingFiles = false; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Task.Run(() => SelfUpdater.CleanUp());
            if (args.Contains(SelfUpdater.AfterUpdateArgument))
                Log(Loc.F($"Launcher auf {SelfUpdater.Current} aktualisiert.", $"Launcher updated to {SelfUpdater.Current}."));

            var fromArgs = ArgValue("--game");
            var saved = settings.Get("GameFolder");
            var argFolder = fromArgs != null ? GameLocator.Normalize(fromArgs) : null;
            if (argFolder != null && GameLocator.IsAllowedGameFolder(argFolder)) SetGame(argFolder, false);
            else if (saved != null && GameLocator.IsGameFolder(saved) && GameLocator.IsAllowedGameFolder(saved)) SetGame(saved, false);
            else FindGame(false);
            FetchReleases();
            OfferToPutBack();
        }

        // An earlier run was cut short (the PC went off, the program was ended): the game folder is half changed. The
        // launcher puts it back before its next change in any case; here it offers to do so at once.
        private async void OfferToPutBack()
        {
            if (game == null || status?.LeftoverBackup != true || busy) return;
            if (ModInstaller.GameRunning())
            {
                Log(Loc.T("Ein früherer Vorgang wurde unterbrochen. Sobald das Spiel beendet ist, stellt der Launcher den Zustand davor wieder her (Neu prüfen).",
                    "An earlier run was interrupted. Once the game is closed, the launcher puts the game folder back as it was before (Refresh)."));
                return;
            }
            if (MessageBox.Show(this, Loc.T("Ein früherer Vorgang des Launchers wurde unterbrochen, der Spielordner ist nur halb geändert.\nSoll der Launcher jetzt den Zustand davor wiederherstellen? (Empfohlen. Sonst tut er es vor der nächsten Änderung.)",
                    "An earlier run of the launcher was interrupted, the game folder is only half changed.\nPut it back now as it was before that run? (Recommended. Otherwise the launcher does it before its next change.)"),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            await RunBusy(async () =>
            {
                progress.Style = ProgressBarStyle.Marquee;
                var installer = new ModInstaller(game);
                var undone = 0;
                await ChangeFiles(() => undone = installer.Recover());
                Log(Loc.F($"Wiederhergestellt: {undone} unterbrochene(r) Vorgang/Vorgänge zurückgenommen.", $"Put back: {undone} interrupted run(s) undone."));
            });
        }

        private string ArgValue(string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        // --- Game ---

        private void FindGame(bool userAsked)
        {
            var found = GameLocator.FindAll();
            if (found.Count == 0)
            {
                if (userAsked)
                    MessageBox.Show(this, Loc.T("Das Spiel wurde nicht gefunden. Bitte den Spielordner von Hand wählen (der Ordner mit Shipbreaker.exe).",
                        "The game was not found. Please choose the game folder by hand (the folder with Shipbreaker.exe)."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetGame(null, false);
                return;
            }
            if (found.Count > 1) Log(Loc.F($"{found.Count} Spielordner gefunden, nehme den ersten.", $"Found {found.Count} game folders, using the first."));
            SetGame(found[0].Folder, true);
        }

        private void ChooseGame()
        {
            using (var dialog = new FolderBrowserDialog
            {
                Description = Loc.T("Den Ordner von Hardspace: Shipbreaker wählen (mit Shipbreaker.exe)", "Choose the folder of Hardspace: Shipbreaker (with Shipbreaker.exe)"),
                SelectedPath = game ?? "",
                ShowNewFolderButton = false,
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var folder = GameLocator.Normalize(dialog.SelectedPath);
                if (folder == null)
                {
                    MessageBox.Show(this, GameLocator.IsProtectedStoreFolder(dialog.SelectedPath)
                            ? Loc.T("Die Xbox-/Game-Pass-Version lässt sich leider nicht modden.", "The Xbox / Game Pass version cannot be modded.")
                            : Loc.T("In diesem Ordner liegt kein Hardspace: Shipbreaker (Shipbreaker.exe fehlt).", "This folder does not hold Hardspace: Shipbreaker (Shipbreaker.exe is missing)."),
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!GameLocator.IsAllowedGameFolder(folder))
                {
                    MessageBox.Show(this, Loc.T("Dieser Ordner liegt in Windows, in einem Systemordner oder ist ein ganzes Laufwerk oder ein Benutzerordner. Dort installiert der Launcher aus Sicherheitsgründen nichts.",
                            "This folder is inside Windows, a system folder, or is a whole drive or a user folder. For safety the launcher installs nothing there."),
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SetGame(folder, true);
            }
        }

        private void SetGame(string folder, bool save)
        {
            game = folder;
            if (save) settings.Set("GameFolder", folder);
            if (folder != null) Log(Loc.F($"Spielordner: {folder}", $"Game folder: {folder}"));
            RefreshStatus();
        }

        private void StartGame()
        {
            if (game == null) return;
            Run(() =>
            {
                if (GameLocator.GuessStore(game) == GameStore.Steam) Process.Start("steam://rungameid/" + LauncherConfig.SteamAppId);
                else Process.Start(new ProcessStartInfo(Path.Combine(game, LauncherConfig.GameExe)) { WorkingDirectory = game });
            });
        }

        // --- Status ---

        private void RefreshStatus()
        {
            if (game == null)
            {
                gameLabel.Text = Loc.T("Spiel nicht gefunden – bitte den Ordner wählen.", "Game not found – please choose its folder.");
                status = null;
            }
            else
            {
                var store = GameLocator.GuessStore(game);
                gameLabel.Text = game + (store == GameStore.Manual ? "" : $"   ({store})");
                status = new ModInstaller(game).Status();
            }

            if (status == null) installedLabel.Text = "";
            else if (!status.Installed) installedLabel.Text = Loc.T("Nicht installiert", "Not installed");
            else installedLabel.Text = Loc.T("Installiert: ", "Installed: ") + (status.Version?.ToString() ?? "?")
                + (status.ByLauncher ? "" : Loc.T("  (von Hand installiert)", "  (installed by hand)"));

            var warnings = new List<string>();
            if (status?.DeveloperBuild == true)
                warnings.Add(Loc.T("In BepInEx\\scripts liegt eine Entwickler-Version (ShipbreakerVR.dll). Sie wird zusätzlich geladen; der Launcher lässt sie unberührt.",
                    "There is a developer build in BepInEx\\scripts (ShipbreakerVR.dll). It loads in addition; the launcher leaves it alone."));
            if (status?.LeftoverBackup == true)
                warnings.Add(Loc.T("Ein früherer Vorgang des Launchers wurde unterbrochen, der Spielordner ist nur halb geändert. Der Launcher stellt den Zustand davor wieder her, bevor er etwas ändert (oder gleich: „Neu prüfen“).",
                    "An earlier run of the launcher was interrupted, the game folder is only half changed. The launcher puts it back as it was before it changes anything (or right away: \"Refresh\")."));
            if (status?.ChangedFiles.Count > 0)
                warnings.Add(Loc.F($"{status.ChangedFiles.Count} Datei(en) der Mod fehlen oder wurden verändert (z. B. {status.ChangedFiles[0]}). „Neu installieren“ repariert das.",
                    $"{status.ChangedFiles.Count} file(s) of the mod are missing or changed (e.g. {status.ChangedFiles[0]}). \"Reinstall\" repairs that."));
            warningLabel.Text = string.Join("\n", warnings);
            warningLabel.Visible = warnings.Count > 0;

            if (game != null)
            {
                var folder = PosterFolder.Current(game);
                var count = PosterFolder.PictureCount(folder);
                posterLabel.Text = folder + "\n" + Loc.F($"{count} Bild(er)", $"{count} picture(s)")
                    + (PosterFolder.IsRedirected(game) ? "" : Loc.T("  ·  Standardordner im Spielordner", "  ·  default folder in the game folder"));
            }
            else posterLabel.Text = "";

            if (modFiles.Count > 0) ShowNotices();
            UpdateButtons();
        }

        private ReleaseFile SelectedFile => (versionBox.SelectedItem as VersionItem)?.File;

        private sealed class VersionItem
        {
            public ReleaseFile File;
            public string Version, Title, Marks;
            public override string ToString() => Title.Length > 0 ? Version + " · " + Title : Version;
        }

        private static bool IsTestVersion(ReleaseFile f) => f.Prerelease || f.Version.Suffix.Length > 0;

        private void FillVersions()
        {
            var previous = SelectedFile?.Version;
            versionBox.Items.Clear();
            var shown = modFiles.Where(f => prereleaseBox.Checked || !IsTestVersion(f)).ToList();
            var newest = shown.FirstOrDefault(f => !IsTestVersion(f)) ?? shown.FirstOrDefault();
            foreach (var f in shown)
            {
                var marks = new List<string>();
                if (f == newest) marks.Add(Loc.T("neueste", "latest"));
                if (IsTestVersion(f)) marks.Add(Loc.T("Test", "test"));
                if (status?.Version != null && f.Version.Same(status.Version)) marks.Add(Loc.T("installiert", "installed"));
                versionBox.Items.Add(new VersionItem { File = f, Version = f.Version.ToString(), Title = f.Title, Marks = string.Join(" · ", marks) });
            }
            versionColumn = 40;
            foreach (VersionItem item in versionBox.Items)
                versionColumn = Math.Max(versionColumn, TextRenderer.MeasureText(item.Version, versionBox.Font).Width);
            var select = versionBox.Items.Cast<VersionItem>().FirstOrDefault(i => previous != null && i.File.Version.Same(previous))
                ?? versionBox.Items.Cast<VersionItem>().FirstOrDefault(i => i.File == newest);
            if (select != null) versionBox.SelectedItem = select;
            ShowNotices();
            UpdateButtons();
        }

        // The notices at the top: a launcher newer than this one, and a mod release newer than the installed one.
        // Test versions count only when they are shown.
        private void ShowNotices()
        {
            launcherNotice.Visible = launcherUpdate != null;
            if (launcherUpdate != null)
                launcherNotice.Message.Text = Loc.F($"Launcher {launcherUpdate.Version} ist da (du hast {SelfUpdater.Current}). Er startet danach neu.",
                    $"Launcher {launcherUpdate.Version} is out (you have {SelfUpdater.Current}). It restarts afterwards.");

            var newest = modFiles.FirstOrDefault(f => prereleaseBox.Checked || !IsTestVersion(f));
            modUpdate = newest != null && status?.Installed == true && status.Version != null && newest.Version > status.Version ? newest : null;
            modNotice.Visible = modUpdate != null;
            if (modUpdate != null)
                modNotice.Message.Text = Loc.F($"ShipbreakerVR {modUpdate.Version} ist da (installiert: {status.Version}).",
                    $"ShipbreakerVR {modUpdate.Version} is out (installed: {status.Version}).");
        }

        private void UpdateButtons()
        {
            var hasGame = game != null && !busy;
            findGameButton.Enabled = chooseGameButton.Enabled = !busy;
            startGameButton.Enabled = hasGame;
            var selected = SelectedFile;
            installButton.Enabled = hasGame && selected != null;
            if (selected == null || status == null || !status.Installed) installButton.Text = Loc.T("Installieren", "Install");
            else if (selected.Version > status.Version) installButton.Text = Loc.F($"Aktualisieren auf {selected.Version}", $"Update to {selected.Version}");
            else if (selected.Version.Same(status.Version)) installButton.Text = Loc.T("Neu installieren", "Reinstall");
            else installButton.Text = Loc.F($"Zurück auf {selected.Version}", $"Go back to {selected.Version}");
            uninstallButton.Enabled = hasGame && status?.Installed == true;
            zipButton.Enabled = hasGame;
            reloadButton.Enabled = !busy;
            versionBox.Enabled = !busy;
            notesLink.Enabled = selected != null;
            posterOpenButton.Enabled = posterChooseButton.Enabled = posterShortcutButton.Enabled = hasGame;
            posterResetButton.Enabled = hasGame && PosterFolder.IsRedirected(game);
            posterShortcutButton.Text = PosterFolder.ShortcutExists
                ? Loc.T("Desktop-Verknüpfung löschen", "Delete desktop shortcut")
                : Loc.T("Desktop-Verknüpfung anlegen", "Create desktop shortcut");
            launcherNotice.Action.Enabled = modNotice.Action.Enabled = !busy;
            if (header.LanguageEnabled != !busy) { header.LanguageEnabled = !busy; header.Invalidate(); }
            modNotice.Action.Enabled &= hasGame;
        }

        // --- Releases ---

        private async void FetchReleases()
        {
            Log(Loc.F($"Suche Versionen auf GitHub ({config.ModRepo}) …", $"Looking for versions on GitHub ({config.ModRepo}) …"));
            try
            {
                var mod = await GitHubReleases.List(config.ModRepo, CancellationToken.None);
                // The window may be gone by now (closed, or built anew in the other language): nothing of it is touched.
                if (closed) return;
                modFiles = GitHubReleases.ModFiles(mod);
                Log(Loc.F($"{modFiles.Count} Versionen gefunden.", $"Found {modFiles.Count} versions."));
                var launcher = config.LauncherRepo == config.ModRepo ? mod : await GitHubReleases.List(config.LauncherRepo, CancellationToken.None);
                if (closed) return;
                var newest = GitHubReleases.LauncherFiles(launcher).FirstOrDefault(f => !f.Prerelease || prereleaseBox.Checked);
                launcherUpdate = newest != null && newest.Version > SelfUpdater.Current ? newest : null;
                // A release whose exe still calls itself older after it was installed is not offered again: it would be
                // downloaded on every start for nothing.
                if (launcherUpdate != null && args.Contains(SelfUpdater.AfterUpdateArgument) && settings.Get("LauncherUpdateTried") == launcherUpdate.Version.ToString())
                    settings.Set("LauncherUpdateMismatch", SelfUpdater.Mismatch(launcherUpdate.Version));
                if (launcherUpdate != null && settings.Get("LauncherUpdateMismatch") == SelfUpdater.Mismatch(launcherUpdate.Version))
                {
                    Log(Loc.F($"Die Launcher-Release {launcherUpdate.Version} enthält ein Programm, das sich {SelfUpdater.Current} nennt; sie wird nicht erneut angeboten.",
                        $"The launcher release {launcherUpdate.Version} holds a program that calls itself {SelfUpdater.Current}; it is not offered again."));
                    launcherUpdate = null;
                }
                if (launcherUpdate != null) Log(Loc.F($"Neue Launcher-Version: {launcherUpdate.Version}", $"New launcher version: {launcherUpdate.Version}"));
            }
            catch (LauncherException ex) { Log(ex.Message); }
            catch (Exception ex) { Log(Loc.T("GitHub nicht erreichbar: ", "GitHub not reachable: ") + ex.GetBaseException().Message); }
            if (closed) return;
            FillVersions();
        }

        // --- Actions ---

        private bool ConfirmDeveloperBuild()
        {
            if (status?.DeveloperBuild != true) return true;
            return MessageBox.Show(this, Loc.T("In BepInEx\\scripts liegt eine Entwickler-Version der Mod. Beide zusammen laden die Mod doppelt. Trotzdem installieren?",
                    "There is a developer build of the mod in BepInEx\\scripts. Both together load the mod twice. Install anyway?"),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private void ShowLicenses()
        {
            using (var dialog = new LicensesForm(game)) dialog.ShowDialog(this);
        }

        // Before the first installation (and once more after the disclaimer has changed) it is shown to be agreed to.
        private bool ConfirmDisclaimer()
        {
            var stamp = LicenseTexts.DisclaimerStamp;
            if (settings.Get("DisclaimerAccepted") == stamp) return true;
            using (var dialog = new DisclaimerDialog())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return false;
            }
            settings.Set("DisclaimerAccepted", stamp);
            Log(Loc.T("Haftungsausschluss bestätigt.", "Disclaimer agreed to."));
            return true;
        }

        private void InstallSelected() => InstallFile(SelectedFile);

        private async void InstallFile(ReleaseFile file)
        {
            if (file == null || game == null || !ConfirmDeveloperBuild() || !ConfirmDisclaimer()) return;
            await RunBusy(async () =>
            {
                var zip = Path.Combine(LauncherConfig.DownloadFolder, file.Asset.Name);
                if (File.Exists(zip) && !string.IsNullOrEmpty(file.Asset.Digest) && GitHubReleases.DigestMatches(zip, file.Asset.Digest))
                    Log(Loc.T("Download liegt schon vor.", "Download already there."));
                else
                {
                    Log(Loc.F($"Lade {file.Asset.Name} herunter …", $"Downloading {file.Asset.Name} …"));
                    await GitHubReleases.Download(file.Asset, zip, new Progress<double>(p => progress.Value = (int)(p * 100)), CancellationToken.None);
                }
                progress.Style = ProgressBarStyle.Marquee;
                var installer = new ModInstaller(game);
                var log = new Progress<string>(Log);
                await ChangeFiles(() => installer.Install(zip, file.Version.ToString(), file.Release.Page, log));
            });
            MakePosterFolder();
        }

        // The posters' default folder in the game folder (BepInEx\ShipbreakerVR-Poster), there from the first install
        // on, so that everything of the mod is together; another folder can be chosen below.
        private void MakePosterFolder()
        {
            if (closed || game == null || status?.Installed != true) return;
            try { Directory.CreateDirectory(PosterFolder.Current(game)); }
            catch (Exception ex) { Log(ex.Message); }
            RefreshStatus();
        }

        private async void InstallZip()
        {
            if (game == null || !ConfirmDeveloperBuild() || !ConfirmDisclaimer()) return;
            string zip;
            using (var dialog = new OpenFileDialog { Filter = "ShipbreakerVR ZIP|*.zip", Title = Loc.T("Release-ZIP wählen", "Choose release ZIP") })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                zip = dialog.FileName;
            }
            await RunBusy(async () =>
            {
                progress.Style = ProgressBarStyle.Marquee;
                var installer = new ModInstaller(game);
                var log = new Progress<string>(Log);
                await ChangeFiles(() => installer.Install(zip, ModVersion.Find(Path.GetFileName(zip))?.ToString(), zip, log));
            });
            MakePosterFolder();
        }

        private async void Uninstall()
        {
            if (game == null) return;
            bool removeSettings;
            using (var dialog = new UninstallDialog())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                removeSettings = dialog.RemoveSettings;
            }
            await RunBusy(async () =>
            {
                progress.Style = ProgressBarStyle.Marquee;
                var installer = new ModInstaller(game);
                var log = new Progress<string>(Log);
                await ChangeFiles(() => installer.Uninstall(removeSettings, log));
            });
        }

        private async void UpdateLauncher()
        {
            if (launcherUpdate == null) return;
            var ok = false;
            await RunBusy(async () =>
            {
                Log(Loc.F($"Lade Launcher {launcherUpdate.Version} herunter …", $"Downloading launcher {launcherUpdate.Version} …"));
                // Remembered before the new program starts and reads it (it only counts together with --after-update).
                settings.Set("LauncherUpdateTried", launcherUpdate.Version.ToString());
                await SelfUpdater.Update(launcherUpdate, new Progress<double>(p => progress.Value = (int)(p * 100)), CancellationToken.None);
                ok = true;
            });
            if (ok) Close();
        }

        private void ChoosePosterFolder()
        {
            if (game == null) return;
            using (var dialog = new FolderBrowserDialog
            {
                Description = Loc.T("Ordner für die eigenen Poster wählen (oder neu anlegen)", "Choose a folder for your own posters (or create one)"),
                SelectedPath = PosterFolder.IsRedirected(game) ? PosterFolder.Current(game) : PosterFolder.Suggested,
                ShowNewFolderButton = true,
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                Run(() =>
                {
                    var report = PosterFolder.Redirect(game, dialog.SelectedPath);
                    Log(Loc.F($"Poster-Ordner: {dialog.SelectedPath}", $"Poster folder: {dialog.SelectedPath}"));
                    if (report.Length > 0) Log(report);
                    PosterFolder.UpdateShortcut(game);
                    new ModInstaller(game).RefreshRecordText();
                });
                RefreshStatus();
            }
        }

        private void ResetPosterFolder()
        {
            if (game == null) return;
            var old = PosterFolder.Current(game);
            if (MessageBox.Show(this, Loc.F($"Wieder den Standardordner im Spielordner nehmen?\nDie Bilder bleiben in\n{old}",
                    $"Use the default folder in the game folder again?\nThe pictures stay in\n{old}"), Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            Run(() =>
            {
                PosterFolder.Reset(game);
                PosterFolder.UpdateShortcut(game);
                new ModInstaller(game).RefreshRecordText();
            });
            RefreshStatus();
        }

        // Creates the desktop shortcut to the poster folder, or deletes it when it is there.
        private void TogglePosterShortcut()
        {
            if (game == null) return;
            Run(() =>
            {
                if (PosterFolder.ShortcutExists)
                {
                    PosterFolder.DeleteShortcut();
                    Log(Loc.T("Desktop-Verknüpfung gelöscht.", "Desktop shortcut deleted."));
                }
                else
                {
                    var lnk = PosterFolder.DesktopShortcut(game);
                    Log(Loc.F($"Desktop-Verknüpfung angelegt: {lnk}", $"Desktop shortcut created: {lnk}"));
                }
            });
            UpdateButtons();
        }

        // --- Helpers ---

        private async Task RunBusy(Func<Task> action)
        {
            busy = true;
            UpdateButtons();
            progress.Style = ProgressBarStyle.Continuous;
            progress.Value = 0;
            try
            {
                await action();
                progress.Style = ProgressBarStyle.Continuous;
                progress.Value = 100;
            }
            catch (Exception ex)
            {
                progress.Style = ProgressBarStyle.Continuous;
                progress.Value = 0;
                ShowError(ex);
            }
            finally
            {
                busy = false;
                if (!closed)
                {
                    RefreshStatus();
                    FillVersions();
                }
            }
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception ex) { ShowError(ex); }
        }

        private void ShowError(Exception ex)
        {
            string message;
            if (ex is LauncherException) message = ex.Message;
            else if (ex is UnauthorizedAccessException)
                message = Loc.T("Kein Schreibzugriff auf den Spielordner. Bitte den Launcher mit Rechtsklick → „Als Administrator ausführen“ starten.",
                    "No write access to the game folder. Please start the launcher with right-click → \"Run as administrator\".");
            else message = ex.GetBaseException().Message;
            Log(Loc.T("Fehler: ", "Error: ") + message);
            File.AppendAllText(logFile, ex + Environment.NewLine);
            if (closed) return;
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void Log(string line)
        {
            if (!closed && !IsDisposed && InvokeRequired) { BeginInvoke(new Action<string>(Log), line); return; }
            var stamped = DateTime.Now.ToString("HH:mm:ss") + "  " + line;
            if (!closed && !logBox.IsDisposed) logBox.AppendText(stamped + Environment.NewLine);
            try { File.AppendAllText(logFile, DateTime.Now.ToString("yyyy-MM-dd ") + stamped + Environment.NewLine); }
            catch (Exception) { }
        }

        private void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
            Run(() => Process.Start(url));
        }
    }

    // Asks before removing the mod, with the choice to remove its settings too.
    internal sealed class UninstallDialog : Form
    {
        private readonly CheckBox settingsBox = new CheckBox();

        public bool RemoveSettings => settingsBox.Checked;

        public UninstallDialog()
        {
            Text = Loc.T("ShipbreakerVR deinstallieren", "Uninstall ShipbreakerVR");
            Theme.Apply(this);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(12);

            var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
            stack.Controls.Add(new Label
            {
                Text = Loc.T("Die Mod wird aus dem Spielordner entfernt; das Spiel startet danach wieder ohne VR.\nEigene Poster und Spielstände bleiben erhalten.",
                    "The mod is removed from the game folder; the game then starts without VR again.\nOwn posters and save games are kept."),
                AutoSize = true, MaximumSize = new Size(440, 0), Margin = new Padding(3, 3, 3, 10),
            });
            settingsBox.Text = Loc.T("Auch die Einstellungen der Mod löschen", "Also delete the mod's settings");
            settingsBox.AutoSize = true;
            settingsBox.ForeColor = Theme.Text;
            settingsBox.FlatStyle = FlatStyle.Flat;
            settingsBox.FlatAppearance.CheckedBackColor = Theme.Accent;
            stack.Controls.Add(settingsBox);
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
            var cancel = new FlatButton { Text = Loc.T("Abbrechen", "Cancel"), DialogResult = DialogResult.Cancel };
            var ok = new FlatButton { Text = Loc.T("Deinstallieren", "Uninstall"), DialogResult = DialogResult.OK, Primary = true };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            stack.Controls.Add(buttons);
            Controls.Add(stack);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}
